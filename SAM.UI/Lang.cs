/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace SAM.UI
{
    /// <summary>
    /// 多语言（世界五大工作语言：简体中文 / English / Français / Русский / Español）。
    /// 语言包是内嵌 JSON，键名见 Lang/*.json；找不到的键回落到英文，再回落到键名本身。
    /// 选择结果写进 %APPDATA%\SAM-Modern\settings.json，四个 exe 共享。
    /// </summary>
    public static class Lang
    {
        public sealed class Language
        {
            public string Code { get; init; }
            public string NativeName { get; init; }
        }

        /// <summary>支持的语言，顺序即界面里下拉的顺序。</summary>
        public static readonly Language[] Supported =
        {
            new() { Code = "zh-Hans", NativeName = "简体中文" },
            new() { Code = "en", NativeName = "English" },
            new() { Code = "fr", NativeName = "Français" },
            new() { Code = "ru", NativeName = "Русский" },
            new() { Code = "es", NativeName = "Español" },
        };

        private const string ResourcePrefix = "SAM.UI.Lang.";

        private static readonly Dictionary<string, Dictionary<string, string>> Tables =
            new(StringComparer.OrdinalIgnoreCase);

        private static bool _Loaded;

        /// <summary>当前语言代码（一定是 Supported 里的某一项）。</summary>
        public static string Current { get; private set; } = "en";

        /// <summary>语言变化后触发，界面自行重刷文案。</summary>
        public static event EventHandler Changed;

        public static string NativeName(string code)
        {
            foreach (var language in Supported)
            {
                if (string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return language.NativeName;
                }
            }

            return code;
        }

        /// <summary>从设置里读语言，读不到就按系统界面语言猜；进程启动时调一次即可。</summary>
        public static void Initialize()
        {
            if (_Loaded == true)
            {
                return;
            }

            LoadTables();

            string saved = AppSettings.Language;
            Current = IsSupported(saved) == true ? Normalize(saved) : DetectFromSystem();
            _Loaded = true;
        }

        /// <summary>切换语言：先落盘再通知界面，返回是否真的变了。</summary>
        public static bool Set(string code)
        {
            if (IsSupported(code) == false)
            {
                return false;
            }

            string target = Normalize(code);
            if (string.Equals(target, Current, StringComparison.OrdinalIgnoreCase) == true)
            {
                return false;
            }

            Current = target;
            AppSettings.Language = target;
            AppSettings.Save();
            Changed?.Invoke(null, EventArgs.Empty);
            return true;
        }

        /// <summary>取文案并格式化；args 为空时不做 string.Format。</summary>
        public static string T(string key, params object[] args)
        {
            if (_Loaded == false)
            {
                Initialize();
            }

            string text = Lookup(Current, key) ?? Lookup("en", key) ?? key;

            if (args == null || args.Length == 0)
            {
                return text;
            }

            try
            {
                return string.Format(CultureInfo.CurrentCulture, text, args);
            }
            catch (FormatException)
            {
                return text;
            }
        }

        private static string Lookup(string code, string key)
        {
            if (Tables.TryGetValue(code, out var table) == true &&
                table.TryGetValue(key, out string text) == true)
            {
                return text;
            }

            return null;
        }

        private static bool IsSupported(string code)
        {
            if (string.IsNullOrWhiteSpace(code) == true)
            {
                return false;
            }

            foreach (var language in Supported)
            {
                if (string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return true;
                }
            }

            return false;
        }

        private static string Normalize(string code)
        {
            foreach (var language in Supported)
            {
                if (string.Equals(language.Code, code, StringComparison.OrdinalIgnoreCase) == true)
                {
                    return language.Code;
                }
            }

            return "en";
        }

        private static string DetectFromSystem()
        {
            string name = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;

            return name switch
            {
                "zh" => "zh-Hans",
                "fr" => "fr",
                "ru" => "ru",
                "es" => "es",
                _ => "en",
            };
        }

        private static void LoadTables()
        {
            if (Tables.Count > 0)
            {
                return;
            }

            Assembly assembly = typeof(Lang).Assembly;
            foreach (string resource in assembly.GetManifestResourceNames())
            {
                if (resource.StartsWith(ResourcePrefix, StringComparison.Ordinal) == false ||
                    resource.EndsWith(".json", StringComparison.OrdinalIgnoreCase) == false)
                {
                    continue;
                }

                string code = resource.Substring(
                    ResourcePrefix.Length,
                    resource.Length - ResourcePrefix.Length - ".json".Length);

                try
                {
                    using Stream stream = assembly.GetManifestResourceStream(resource);
                    using StreamReader reader = new(stream, Encoding.UTF8);

                    var table = new Dictionary<string, string>(StringComparer.Ordinal);
                    using JsonDocument document = JsonDocument.Parse(reader.ReadToEnd());
                    foreach (var property in document.RootElement.EnumerateObject())
                    {
                        table[property.Name] = property.Value.GetString();
                    }

                    Tables[code] = table;
                }
                catch (Exception)
                {
                    // 语言包坏了就当没这个语言，界面回落到英文，不要连累启动。
                }
            }
        }
    }
}
