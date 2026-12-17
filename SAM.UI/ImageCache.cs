/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 游戏封面与成就图标的统一取图入口。
 *
 * 三级缓存：内存（调用方自己的字典/ImageList）→ 磁盘（%APPDATA%\SAM-Modern\cache）
 *          → 网络（Steam CDN）。
 *
 * 网络取图走「原始 socket + Connection: close」：
 *   1) 本机 schannel 做证书吊销检查时连不上吊销服务器，https 握手会一直卡住；
 *   2) 进程内再包一层 HttpWebRequest 时，长连接复用会被中间设备静默丢掉；
 *   3) 直接自己拼请求、每次新建连接，实测最稳也最快。
 */

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace SAM.UI
{
    public static class ImageCache
    {
        /// <summary>同时在飞的下载数上限。</summary>
        public const int MaxParallel = 10;

        /// <summary>缓存根目录：%APPDATA%\SAM-Modern\cache。</summary>
        public static string Root { get; } = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SAM-Modern",
            "cache");

        public static string IconDirectory => Path.Combine(Root, "icons");

        public static string CoverDirectory => Path.Combine(Root, "covers");

        private static readonly object TraceLock = new object();
        private static readonly bool TraceEnabled = Environment.GetEnvironmentVariable("SAM_IMGTEST") == "1";

        /// <summary>诊断日志：仅在设置环境变量 SAM_IMGTEST=1 时写 %TEMP%\sam-images.log。</summary>
        public static void Trace(string message)
        {
            if (TraceEnabled == false)
            {
                return;
            }

            try
            {
                lock (TraceLock)
                {
                    using var stream = new FileStream(Path.Combine(Path.GetTempPath(), "sam-images.log"), FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
                    using var writer = new StreamWriter(stream);
                    writer.WriteLine(DateTime.Now.ToString("HH:mm:ss.fff") + " " + message);
                }
            }
            catch (Exception)
            {
            }
        }

        public static string IconPath(uint appId, string iconName)
        {
            string safe = Path.GetFileName(iconName);
            return Path.Combine(IconDirectory, appId.ToString(), safe);
        }

        public static string CoverPath(uint appId)
        {
            return Path.Combine(CoverDirectory, appId + ".jpg");
        }

        /// <summary>成就图标：64×64，优先本地缓存。同步阻塞，请在专用线程上调用。</summary>
        public static Image GetIcon(uint appId, string iconName, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(iconName) == true)
            {
                return null;
            }

            string url = $"https://cdn.steamstatic.com/steamcommunity/public/images/apps/{appId}/{iconName}";
            var bytes = ReadOrDownload(url, IconPath(appId, iconName), ct);
            return bytes == null ? null : DecodeIcon(bytes);
        }

        /// <summary>游戏封面：本地库素材 → 磁盘缓存 → 网络候选地址，第一个成功即返回。</summary>
        public static Image GetCover(uint appId, string localPath, string[] urls, CancellationToken ct)
        {
            string cachePath = CoverPath(appId);
            var bytes = ReadFile(cachePath);

            if (bytes == null && string.IsNullOrEmpty(localPath) == false)
            {
                bytes = ReadFile(localPath);
                if (bytes != null)
                {
                    Trace("local " + localPath);
                    return DecodeCover(bytes);
                }
            }
            if (bytes != null)
            {
                Trace("hit " + appId);
                return DecodeCover(bytes);
            }

            if (urls == null)
            {
                return null;
            }

            foreach (string url in urls)
            {
                if (string.IsNullOrWhiteSpace(url) == true)
                {
                    continue;
                }

                bytes = ReadOrDownload(url, cachePath, ct);
                if (bytes != null)
                {
                    return DecodeCover(bytes);
                }
            }

            return null;
        }

        private static byte[] ReadFile(string path)
        {
            try
            {
                if (File.Exists(path) == false)
                {
                    return null;
                }

                var bytes = File.ReadAllBytes(path);
                if (bytes.Length > 64)
                {
                    return bytes;
                }
            }
            catch (Exception)
            {
                // 缓存文件坏了就当没有，下一步会重新下载并覆盖
            }

            return null;
        }

        private static byte[] ReadOrDownload(string url, string cachePath, CancellationToken ct)
        {
            var cached = ReadFile(cachePath);
            if (cached != null)
            {
                return cached;
            }

            if (string.IsNullOrWhiteSpace(url) == true)
            {
                return null;
            }

            var bytes = Download(url, ct);
            if (bytes == null || bytes.Length <= 64)
            {
                return null;
            }

            Save(cachePath, bytes);
            Trace("ok " + bytes.Length + " " + url);
            return bytes;
        }

        private static byte[] Download(string url, CancellationToken ct)
        {
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) == false)
            {
                return null;
            }

            // 首选 curl 子进程：本进程里 schannel 握手会卡死（吊销检查连不出去），
            // 换成独立进程 + 跳过吊销检查就稳定了。
            var bytes = FetchViaCurl(url, ct);
            if (bytes != null && bytes.Length > 64)
            {
                return bytes;
            }

            // 兜底：http 直连（无 TLS 参与）
            if (uri.Scheme == Uri.UriSchemeHttps)
            {
                uri = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttp, Port = 80 }.Uri;
            }

            return FetchSocket(uri, ct);
        }

        private static string _curlPath;

        /// <summary>用系统自带 curl.exe 取图：独立进程，绕开本进程的 TLS 问题。</summary>
        private static byte[] FetchViaCurl(string url, CancellationToken ct)
        {
            try
            {
                if (_curlPath == null)
                {
                    string system = Path.Combine(Environment.SystemDirectory, "curl.exe");
                    _curlPath = File.Exists(system) ? system : "curl.exe";
                }

                string temp = Path.Combine(Path.GetTempPath(), "sam-img-" + Guid.NewGuid().ToString("N") + ".tmp");

                var startInfo = new System.Diagnostics.ProcessStartInfo(_curlPath)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                };

                startInfo.ArgumentList.Add("-sS");
                startInfo.ArgumentList.Add("-L");
                startInfo.ArgumentList.Add("--ssl-no-revoke");
                startInfo.ArgumentList.Add("--max-time");
                startInfo.ArgumentList.Add("20");
                startInfo.ArgumentList.Add("-A");
                startInfo.ArgumentList.Add("SAM-Modern/8.3");
                startInfo.ArgumentList.Add("-o");
                startInfo.ArgumentList.Add(temp);
                startInfo.ArgumentList.Add(url);

                Trace("curl start");
                using var process = System.Diagnostics.Process.Start(startInfo);
                if (process == null)
                {
                    return null;
                }

                // 读掉输出，避免管道写满把子进程堵住
                var errorTask = process.StandardError.ReadToEndAsync();
                process.StandardOutput.ReadToEnd();

                bool exited = process.WaitForExit(25000);
                Trace("curl exit " + exited + " code " + (exited ? process.ExitCode : -1));
                if (exited == false)
                {
                    try
                    {
                        process.Kill(true);
                    }
                    catch (Exception)
                    {
                    }

                    Trace("curl timeout " + url);
                }

                var bytes = ReadFile(temp);
                try
                {
                    File.Delete(temp);
                }
                catch (Exception)
                {
                }

                if (bytes == null)
                {
                    Trace("curl fail " + url + " " + (errorTask.IsCompleted ? errorTask.Result.Trim() : ""));
                }

                return bytes;
            }
            catch (Exception exception)
            {
                Trace("curl ex " + exception.GetType().Name + " " + exception.Message);
                return null;
            }
        }

        /// <summary>自己拼 HTTP/1.1 请求、Connection: close、接受 identity 编码，读满即返回。</summary>
        private static byte[] FetchSocket(Uri uri, CancellationToken ct)
        {
            Trace("fetch " + uri.Host + uri.PathAndQuery);

            IPAddress[] addrs;
            try
            {
                addrs = Dns.GetHostAddresses(uri.Host);
            }
            catch (Exception exception)
            {
                Trace("dns fail " + uri.Host + " " + exception.Message);
                return null;
            }

            // IPv4 优先：本机 IPv6 能建连接，但取数据会卡住
            var ordered = new List<IPAddress>(addrs.Length);
            foreach (var addr in addrs)
            {
                if (addr.AddressFamily == AddressFamily.InterNetwork)
                {
                    ordered.Add(addr);
                }
            }

            foreach (var addr in addrs)
            {
                if (addr.AddressFamily != AddressFamily.InterNetwork)
                {
                    ordered.Add(addr);
                }
            }

            foreach (var addr in ordered)
            {
                if (ct.IsCancellationRequested == true)
                {
                    return null;
                }

                try
                {
                    using var client = new TcpClient(addr.AddressFamily);
                    var connect = client.ConnectAsync(addr, uri.Port);
                    if (connect.Wait(6000) == false || connect.IsFaulted == true)
                    {
                        Trace("connect fail " + addr);
                        continue;
                    }

                    if (uri.Scheme != Uri.UriSchemeHttp)
                    {
                        Trace("skip non-http " + addr);
                        continue;
                    }

                    using var stream = client.GetStream();
                    stream.ReadTimeout = 12000;
                    stream.WriteTimeout = 12000;

                    string request = "GET " + uri.PathAndQuery + " HTTP/1.1\r\n" +
                                     "Host: " + uri.Host + "\r\n" +
                                     "User-Agent: SAM-Modern/8.3\r\n" +
                                     "Accept: image/*,*/*\r\n" +
                                     "Accept-Encoding: identity\r\n" +
                                     "Connection: close\r\n\r\n";
                    var payload = Encoding.ASCII.GetBytes(request);
                    stream.Write(payload, 0, payload.Length);
                    stream.Flush();

                    using var buffer = new MemoryStream();
                    var chunk = new byte[16384];

                    while (true)
                    {
                        int read;
                        try
                        {
                            read = stream.Read(chunk, 0, chunk.Length);
                        }
                        catch (IOException)
                        {
                            // 读超时 / 对端直接断开：已经收到的内容照用
                            break;
                        }

                        if (read <= 0)
                        {
                            break;
                        }

                        buffer.Write(chunk, 0, read);
                        if (buffer.Length > 16 * 1024 * 1024)
                        {
                            break;
                        }
                    }

                    var body = ParseResponse(buffer.ToArray());
                    if (body != null && body.Length > 64)
                    {
                        return body;
                    }

                    Trace("empty " + addr + " " + uri.Host);
                }
                catch (Exception exception)
                {
                    Trace("fetch fail " + addr + " " + exception.GetType().Name + " " + exception.Message);
                }
            }

            return null;
        }

        /// <summary>解析响应，返回正文字节；非 200 返回 null。</summary>
        private static byte[] ParseResponse(byte[] raw)
        {
            int headerEnd = -1;
            for (int i = 0; i + 3 < raw.Length; i++)
            {
                if (raw[i] == 13 && raw[i + 1] == 10 && raw[i + 2] == 13 && raw[i + 3] == 10)
                {
                    headerEnd = i + 4;
                    break;
                }
            }

            if (headerEnd <= 0)
            {
                return null;
            }

            string head = Encoding.ASCII.GetString(raw, 0, headerEnd);
            string[] lines = head.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0)
            {
                return null;
            }

            // HTTP/1.1 200 OK
            string[] status = lines[0].Split(' ');
            if (status.Length < 2 || status[1] != "200")
            {
                return null;
            }

            bool chunked = false;
            int contentLength = -1;

            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                int colon = line.IndexOf(':');
                if (colon <= 0)
                {
                    continue;
                }

                string name = line.Substring(0, colon).Trim().ToLowerInvariant();
                string value = line.Substring(colon + 1).Trim();

                if (name == "transfer-encoding" && value.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    chunked = true;
                }
                else if (name == "content-length" && int.TryParse(value, out int length) == true)
                {
                    contentLength = length;
                }
            }

            int bodyLength = raw.Length - headerEnd;
            if (bodyLength <= 0)
            {
                return null;
            }

            if (chunked == true)
            {
                return DecodeChunked(raw, headerEnd);
            }

            if (contentLength > 0 && contentLength <= bodyLength)
            {
                var exact = new byte[contentLength];
                Buffer.BlockCopy(raw, headerEnd, exact, 0, contentLength);
                return exact;
            }

            var rest = new byte[bodyLength];
            Buffer.BlockCopy(raw, headerEnd, rest, 0, bodyLength);
            return rest;
        }

        private static byte[] DecodeChunked(byte[] raw, int offset)
        {
            using var output = new MemoryStream();
            int position = offset;

            while (position < raw.Length)
            {
                // 读一行的十六进制块长度
                int lineEnd = -1;
                for (int i = position; i + 1 < raw.Length; i++)
                {
                    if (raw[i] == 13 && raw[i + 1] == 10)
                    {
                        lineEnd = i;
                        break;
                    }
                }

                if (lineEnd < 0)
                {
                    break;
                }

                string sizeText = Encoding.ASCII.GetString(raw, position, lineEnd - position).Split(';')[0].Trim();
                if (int.TryParse(sizeText, System.Globalization.NumberStyles.HexNumber, null, out int size) == false)
                {
                    break;
                }

                position = lineEnd + 2;
                if (size == 0)
                {
                    break;
                }

                if (position + size > raw.Length)
                {
                    size = raw.Length - position;
                }

                output.Write(raw, position, size);
                position += size + 2; // 跳过块尾的 CRLF
            }

            return output.ToArray();
        }

        private static void Save(string cachePath, byte[] bytes)
        {
            try
            {
                string directory = Path.GetDirectoryName(cachePath);
                if (string.IsNullOrEmpty(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }

                // 先写临时文件再改名，避免半截文件被当成有效缓存
                string temp = cachePath + ".tmp";
                File.WriteAllBytes(temp, bytes);
                File.Move(temp, cachePath, true);
            }
            catch (Exception)
            {
                // 磁盘只读 / 路径被占：不影响本次显示
            }
        }

        public static Image DecodeIcon(byte[] bytes)
        {
            return Decode(bytes, 64, 64, false);
        }

        public static Image DecodeCover(byte[] bytes)
        {
            // 选择器的磁贴是 184×69，封面统一按“填满 + 居中裁切”输出，避免拉伸变形
            return Decode(bytes, 184, 69, true);
        }

        private static Image Decode(byte[] bytes, int width, int height, bool crop)
        {
            try
            {
                using var stream = new MemoryStream(bytes, false);
                using var source = new Bitmap(stream);

                if (source.Width == width && source.Height == height)
                {
                    return new Bitmap(source);
                }

                var target = new Bitmap(width, height, PixelFormat.Format32bppArgb);
                using (var graphics = Graphics.FromImage(target))
                {
                    graphics.SmoothingMode = SmoothingMode.HighQuality;
                    graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    graphics.CompositingQuality = CompositingQuality.HighQuality;
                    graphics.Clear(Color.Transparent);

                    if (crop == false)
                    {
                        graphics.DrawImage(source, new Rectangle(0, 0, width, height));
                    }
                    else
                    {
                        float scale = Math.Max((float)width / source.Width, (float)height / source.Height);
                        int w = (int)Math.Ceiling(source.Width * scale);
                        int h = (int)Math.Ceiling(source.Height * scale);
                        graphics.DrawImage(source, new Rectangle((width - w) / 2, (height - h) / 2, w, h));
                    }
                }

                return target;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
