/* Steam Achievement Manager — 跑完推送（本文件为新增代码）
 *
 * 8.20.0：整库跑一小时，人不在电脑前就不知道结果。这里把一行结论推到一个 URL 上，
 * 用户自己填地址，不引入任何账号体系、不上传任何游戏数据（只有统计数字）。
 *
 * 按主机自动适配四种常见写法：
 *   api.telegram.org   → sendMessage（地址里要带 chat_id 查询参数）
 *   discord.com        → webhook {"content": …}
 *   api.day.app (Bark) → GET <url>/<文本>
 *   其它（ntfy.sh、自建） → POST 纯文本，标题放 Title 头
 *
 * 绝不缓存、绝不重试打爆对方；失败就写一行日志，用户能在 logs 里看到。
 */

using System;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace SAM.UI
{
    public static class Webhook
    {
        private static readonly HttpClient Http = new()
        {
            Timeout = TimeSpan.FromSeconds(12),
        };

        /// <summary>有没有配地址（界面据此显示「已开启」）。</summary>
        public static bool Enabled => string.IsNullOrWhiteSpace(AppSettings.Webhook) == false;

        /// <summary>按主机归类：telegram / discord / bark / generic；地址不合法返回空串。</summary>
        public static string Kind(string url)
        {
            if (string.IsNullOrWhiteSpace(url) == true)
            {
                return string.Empty;
            }

            if (Uri.TryCreate(url.Trim(), UriKind.Absolute, out Uri uri) == false)
            {
                return string.Empty;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return string.Empty;
            }

            string host = uri.Host.ToLowerInvariant();
            if (host == "api.telegram.org")
            {
                return "telegram";
            }

            if (host.EndsWith("discord.com", StringComparison.Ordinal) == true ||
                host.EndsWith("discordapp.com", StringComparison.Ordinal) == true)
            {
                return "discord";
            }

            if (host.EndsWith("api.day.app", StringComparison.Ordinal) == true ||
                host.EndsWith("day.app", StringComparison.Ordinal) == true)
            {
                return "bark";
            }

            return "generic";
        }

        /// <summary>发一条；失败返回 false 并记日志，绝不抛出去影响主流程。</summary>
        public static async Task<bool> SendAsync(string text, string title = null)
        {
            string url = AppSettings.Webhook;
            if (string.IsNullOrWhiteSpace(url) == true)
            {
                return false;
            }

            url = url.Trim();
            title ??= "Steam Achievement Manager";

            try
            {
                Uri uri = new Uri(url);
                string kind = Kind(url);

                if (kind == "telegram")
                {
                    if (url.IndexOf("chat_id=", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        Log.Write("webhook", "Telegram 地址里缺 chat_id，跳过推送");
                        return false;
                    }

                    using var content = new FormUrlEncodedContent(new[]
                    {
                        new System.Collections.Generic.KeyValuePair<string, string>("text", title + "\n" + text),
                    });
                    using var response = await Http.PostAsync(uri, content).ConfigureAwait(false);
                    return response.IsSuccessStatusCode;
                }

                if (kind == "discord")
                {
                    string payload = "{\"content\":" + Quote(title + "\n" + text) + "}";
                    using var content = new StringContent(payload, Encoding.UTF8, "application/json");
                    using var response = await Http.PostAsync(uri, content).ConfigureAwait(false);
                    return response.IsSuccessStatusCode;
                }

                if (kind == "bark")
                {
                    string target = url.TrimEnd('/') + "/" +
                                    Uri.EscapeDataString(title) + "/" + Uri.EscapeDataString(text) +
                                    "?group=sam";
                    using var response = await Http.GetAsync(target).ConfigureAwait(false);
                    return response.IsSuccessStatusCode;
                }

                // 通用：ntfy.sh / 自建机器人 / 自己的接口，正文就是纯文本
                using (var request = new HttpRequestMessage(HttpMethod.Post, uri))
                {
                    request.Content = new StringContent(text, Encoding.UTF8, "text/plain; charset=utf-8");
                    request.Headers.TryAddWithoutValidation("Title", title);
                    request.Headers.TryAddWithoutValidation("Tags", "video_game");
                    using var response = await Http.SendAsync(request).ConfigureAwait(false);
                    return response.IsSuccessStatusCode;
                }
            }
            catch (Exception e)
            {
                Log.Write("webhook", "推送失败", e);
                return false;
            }
        }

        /// <summary>JSON 字符串转义（给 Discord 这类要 application/json 的目标用）。</summary>
        public static string Quote(string value)
        {
            var builder = new StringBuilder("\"");
            foreach (char c in value ?? string.Empty)
            {
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\r':
                        break;
                    case '\t':
                        builder.Append(' ');
                        break;
                    default:
                        builder.Append(c < ' ' ? ' ' : c);
                        break;
                }
            }

            return builder.Append('"').ToString();
        }
    }
}
