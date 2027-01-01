/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 8.9.2 补的清单链路用例：以前 Parse() 是 private，只能靠手搭 file:// 清单做端到端；
 * 现在把它开成 UpdateService.ParseManifest，直接用真实形状的 JSON 钉住解析规则，
 * 并顺手守住"A 档那条"——仓库里只能有一份清单，且版本号必须等于程序版本。
 */

using System;
using System.IO;
using System.Text.Json;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    [Collection("AppPathsSerial")]
    public class ManifestTests
    {
        private const string FullAndLite = @"
        {
          ""version"": ""9.9.9"",
          ""tag"": ""v9.9.9"",
          ""page"": ""https://github.com/wj5666619/steam-achievement-manager-modern/releases/tag/v9.9.9"",
          ""sha256"": ""781f486e2c8bacd687b810cc2b79ce4bba17aa539cae8e9609e7004d92647b99"",
          ""bytes"": 41240091,
          ""sha256Lite"": ""b450ef728638cddf831953dcdf0f8a37bceffab20f41030660072557bf35e5e0"",
          ""bytesLite"": 673085,
          ""downloads"": [""https://github.com/wj5666619/x/releases/download/v9.9.9/SAM-Modern-9.9.9-win-x86.zip""],
          ""downloadsLite"": [""https://github.com/wj5666619/x/releases/download/v9.9.9/SAM-Modern-9.9.9-win-x86-fd.zip""]
        }";

        [Fact]
        public void FullManifestCarriesBothShapes()
        {
            UpdateInfo info = UpdateService.ParseManifest(FullAndLite);

            Assert.NotNull(info);
            Assert.Equal(new Version(9, 9, 9), info.Version);
            Assert.Equal(41240091, info.Bytes);
            Assert.Equal(673085, info.BytesLite);
            Assert.True(info.HasLite);
            Assert.Single(info.Downloads);
            Assert.Single(info.DownloadsLite);
            Assert.EndsWith("-win-x86.zip", info.Downloads[0]);
            Assert.EndsWith("-win-x86-fd.zip", info.DownloadsLite[0]);
        }

        [Fact]
        public void GitHubApiTagOnlyBackfillsOfficialAndMirrors()
        {
            UpdateInfo info = UpdateService.ParseManifest(@"{ ""tag_name"": ""v9.9.9"" }");

            Assert.NotNull(info);
            Assert.Equal(new Version(9, 9, 9), info.Version);
            Assert.Equal("v9.9.9", info.Tag);
            // 官方直链 1 条 + 内置反代 5 条
            Assert.Equal(6, info.Downloads.Length);
            Assert.StartsWith("https://github.com/", info.Downloads[0]);
            Assert.EndsWith("-9.9.9-win-x86.zip", info.Downloads[0]);
            Assert.False(string.IsNullOrEmpty(info.PageUrl));
            Assert.False(info.HasLite);
        }

        [Fact]
        public void LiteHashWithoutUrlsBackfillsLiteAssets()
        {
            UpdateInfo info = UpdateService.ParseManifest(@"
            {
              ""version"": ""9.9.9"",
              ""tag"": ""v9.9.9"",
              ""sha256Lite"": ""b450ef728638cddf831953dcdf0f8a37bceffab20f41030660072557bf35e5e0"",
              ""bytesLite"": 673085
            }");

            Assert.NotNull(info);
            Assert.True(info.HasLite);
            Assert.Equal(6, info.DownloadsLite.Length);
            Assert.EndsWith("-9.9.9-win-x86-fd.zip", info.DownloadsLite[0]);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not a json at all")]
        [InlineData("{}")]
        [InlineData(@"{ ""version"": ""not-a-version"" }")]
        [InlineData(@"{ ""tag_name"": ""latest"" }")]
        public void BrokenManifestIsRejected(string text)
        {
            Assert.Null(UpdateService.ParseManifest(text));
        }

        [Fact]
        public void RepositoryHasExactlyOneManifestAtProgramVersion()
        {
            string root = FindRepositoryRoot();
            Assert.NotNull(root);

            // 仓库根放过的那份旧清单是"镜像源读到旧版本"的根因，8.9.2 起不许再出现
            Assert.False(File.Exists(Path.Combine(root, "version.json")));

            string manifestPath = Path.Combine(root, "site", "version.json");
            Assert.True(File.Exists(manifestPath));

            using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            string version = document.RootElement.GetProperty("version").GetString();

            // 程序版本以 Directory.Build.props 为准（Theme.FullVersion 读的是执行程序集，测试宿主里是别人的版本号）
            string props = File.ReadAllText(Path.Combine(root, "Directory.Build.props"));
            string expected = System.Text.RegularExpressions.Regex
                .Match(props, "<Version>\\s*([0-9][^<]*)\\s*</Version>")
                .Groups[1].Value.Trim();

            Assert.False(string.IsNullOrEmpty(expected));
            Assert.Equal(expected, version);
            Assert.Equal(
                "SAM-Modern-" + version + "-win-x86-fd.zip",
                Path.GetFileName(document.RootElement.GetProperty("downloadsLite")[0].GetString()));
        }

        [Fact]
        public void DiagnosticsGoToLocalAppData()
        {
            // 隔离到独立临时目录，避免写全局 LocalAppData 或与并行用例争 AppPaths 静态缓存
            string previousData = Environment.GetEnvironmentVariable("SAM_DATA");
            string tempRoot = Path.Combine(Path.GetTempPath(), "sam-log-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            Environment.SetEnvironmentVariable("SAM_DATA", tempRoot);
            AppPaths.Reset();
            try
            {
                Log.Write("test", "日志落盘检查");

                string file = Log.CurrentFile;
                Assert.StartsWith(Path.Combine(AppPaths.DataDirectory, "logs"), file);
                Assert.True(File.Exists(file));
                Assert.Contains("日志落盘检查", File.ReadAllText(file));
            }
            finally
            {
                Environment.SetEnvironmentVariable("SAM_DATA", previousData);
                AppPaths.Reset();
                try { if (Directory.Exists(tempRoot)) { Directory.Delete(tempRoot, true); } } catch (Exception) { }
            }
        }

        [Fact]
        public void ManifestCacheRoundTripsAndExpires()
        {
            // 隔离到独立临时目录：不碰全局 LocalAppData，也避免和并行用例争 AppPaths 静态缓存
            string previousData = Environment.GetEnvironmentVariable("SAM_DATA");
            string tempRoot = Path.Combine(Path.GetTempPath(), "sam-manifest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempRoot);
            Environment.SetEnvironmentVariable("SAM_DATA", tempRoot);
            AppPaths.Reset();

            string path = UpdateService.ManifestCachePath;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));

                UpdateInfo info = UpdateService.ParseManifest(@"{
                  ""version"": ""9.9.9"",
                  ""tag"": ""v9.9.9"",
                  ""sha256"": ""aa11"",
                  ""bytes"": 123,
                  ""sha256Lite"": ""bb22"",
                  ""bytesLite"": 45
                }");
                UpdateService.SaveManifestCache(info);

                UpdateInfo cached = UpdateService.LoadManifestCache();
                Assert.NotNull(cached);
                Assert.Equal(new Version(9, 9, 9), cached.Version);
                Assert.Equal(45, cached.BytesLite);
                Assert.Equal(6, cached.Downloads.Length);

                // 把时间戳改到 8 天前，缓存应视为过期
                string text = File.ReadAllText(path);
                long old = DateTimeOffset.UtcNow.AddDays(-8).ToUnixTimeSeconds();
                text = System.Text.RegularExpressions.Regex.Replace(text, "\"savedAt\":\\s*-?\\d+", "\"savedAt\":" + old);
                File.WriteAllText(path, text);

                Assert.Null(UpdateService.LoadManifestCache());
            }
            finally
            {
                Environment.SetEnvironmentVariable("SAM_DATA", previousData);
                AppPaths.Reset();
                try { if (Directory.Exists(tempRoot)) { Directory.Delete(tempRoot, true); } } catch (Exception) { }
            }
        }

        /// <summary>从测试输出目录往上找 SAM.sln，找到就是仓库根。</summary>
        private static string FindRepositoryRoot()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "SAM.sln")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            return null;
        }
    }
}
