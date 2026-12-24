/* Steam Achievement Manager — 数据目录解析（8.21.0 新增）
 *
 * 以前每个模块各写一遍 %LOCALAPPDATA%\SAM-Modern 与 %APPDATA%\SAM-Modern；
 * 8.21.0 加了便携模式，必须只有一个地方决定「数据放哪儿」。优先级：
 *
 *   1. 环境变量 SAM_DATA=/path      —— 脚本、绿色解压、多套配置并存都用它；
 *   2. exe 同目录有 portable.flag   —— 双击即便携，数据落在 <exe>\data；
 *   3. 默认：缓存/日志/快照在 %LOCALAPPDATA%\SAM-Modern，设置与图片缓存在 %APPDATA%\SAM-Modern。
 *
 * 便携模式下两者合并成同一个目录，卸载/换机器直接整目录拷走。
 */

using System;
using System.IO;

namespace SAM.UI
{
    public static class AppPaths
    {
        private static string _data;
        private static string _config;
        private static string _source;

        /// <summary>便携模式（SAM_DATA 或 exe 旁的 portable.flag）时为 true。</summary>
        public static bool Portable => Resolve() != "default";

        /// <summary>数据根：缓存、日志、快照、账本都在这下面。</summary>
        public static string DataDirectory => _data ??= Compute().Data;

        /// <summary>配置根：settings.json 与图片缓存在这下面（便携模式下与 Data 相同）。</summary>
        public static string ConfigDirectory => _config ??= Compute().Config;

        /// <summary>当前生效的来源：env / flag / default，诊断页直接显示。</summary>
        public static string Source => _source ??= Resolve();

        /// <summary>数据目录下的某个文件/子目录。</summary>
        public static string Data(string name) => Path.Combine(DataDirectory, name);

        /// <summary>配置目录下的某个文件/子目录。</summary>
        public static string Config(string name) => Path.Combine(ConfigDirectory, name);

        /// <summary>确保目录存在（尽力而为，失败不抛）。</summary>
        public static void Ensure(string directory)
        {
            try
            {
                if (string.IsNullOrEmpty(directory) == false && Directory.Exists(directory) == false)
                {
                    Directory.CreateDirectory(directory);
                }
            }
            catch (Exception)
            {
            }
        }

        private static string Resolve()
        {
            string custom = Environment.GetEnvironmentVariable("SAM_DATA");
            if (string.IsNullOrWhiteSpace(custom) == false)
            {
                return "env";
            }

            try
            {
                if (File.Exists(Path.Combine(Self.Directory, "portable.flag")) == true)
                {
                    return "flag";
                }
            }
            catch (Exception)
            {
            }

            return "default";
        }

        private static (string Data, string Config) Compute()
        {
            string source = Resolve();

            if (source == "env")
            {
                string root = Environment.GetEnvironmentVariable("SAM_DATA").Trim().TrimEnd('\\');
                return (root, root);
            }

            if (source == "flag")
            {
                string root = Path.Combine(Self.Directory, "data");
                return (root, root);
            }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return (Path.Combine(local, "SAM-Modern"), Path.Combine(roaming, "SAM-Modern"));
        }

        /// <summary>测试用：清掉缓存，换了 SAM_DATA 之后重新解析。</summary>
        public static void Reset()
        {
            _data = null;
            _config = null;
            _source = null;
        }
    }
}
