/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 8.9.0 补齐的规则用例：更新源排序 / 包校验 / localconfig 解析 / 语言包键集 / 动态并发。
 * 全部是纯逻辑或纯本地文件，不连 Steam、不联网。
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using SAM.Batch;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class UpdateSourceTests
    {
        private static UpdateInfo Info(params string[] downloads)
        {
            return new UpdateInfo
            {
                Version = new Version(9, 0, 0),
                Downloads = downloads,
                Sha256 = null,
                Bytes = 0,
            };
        }

        [Fact]
        public void OverseasPutsOfficialFirst()
        {
            var info = Info(
                "https://gh-proxy.org/https://github.com/wj5666619/x/releases/download/v9/SAM.zip",
                "https://github.com/wj5666619/x/releases/download/v9/SAM.zip");

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: false);

            Assert.StartsWith("https://github.com/", ordered[0]);
            Assert.Equal(2, ordered.Length);
        }

        [Fact]
        public void DomesticPutsMirrorFirst()
        {
            var info = Info(
                "https://github.com/wj5666619/x/releases/download/v9/SAM.zip",
                "https://ghproxy.net/https://github.com/wj5666619/x/releases/download/v9/SAM.zip");

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: true);

            Assert.Contains("ghproxy.net", ordered[0]);
            Assert.Equal(2, ordered.Length);
        }

        [Fact]
        public void DuplicatesAreCollapsed()
        {
            const string url = "https://github.com/wj5666619/x/releases/download/v9/SAM.zip";
            var info = Info(url, url, url);

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: false);

            Assert.Single(ordered);
        }

        [Fact]
        public void EmptyListFallsBackToReleasesPage()
        {
            string[] ordered = UpdateService.PickDownloads(Info(), preferMirror: false);

            Assert.Single(ordered);
            Assert.Equal(UpdateService.ReleasesPage, ordered[0]);
        }

        [Fact]
        public void NullInfoFallsBackToReleasesPage()
        {
            Assert.Equal(UpdateService.ReleasesPage, UpdateService.PickDownload(null, false));
        }

        [Fact]
        public void RememberedHostMovesToFront()
        {
            var info = Info(
                "https://gh-proxy.org/https://github.com/wj5666619/x/releases/download/v9/SAM.zip",
                "https://gh.nxnow.top/https://github.com/wj5666619/x/releases/download/v9/SAM.zip",
                "https://github.com/wj5666619/x/releases/download/v9/SAM.zip");

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: false, preferredHost: "gh.nxnow.top");

            Assert.Contains("gh.nxnow.top", ordered[0]);
            Assert.Equal(3, ordered.Length);
        }

        [Fact]
        public void UnknownRememberedHostKeepsOrder()
        {
            var info = Info(
                "https://github.com/wj5666619/x/releases/download/v9/SAM.zip",
                "https://ghproxy.net/https://github.com/wj5666619/x/releases/download/v9/SAM.zip");

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: true, preferredHost: "not-a-mirror.example");

            Assert.Contains("ghproxy.net", ordered[0]);
        }

        private static UpdateInfo LiteInfo(string[] full, string[] lite, string liteHash)
        {
            return new UpdateInfo
            {
                Version = new Version(9, 1, 0),
                Downloads = full,
                Sha256 = new string('0', 64),
                Bytes = 100,
                DownloadsLite = lite,
                Sha256Lite = liteHash,
                BytesLite = 42,
            };
        }

        [Fact]
        public void LiteInstallGetsLiteAsset()
        {
            var info = LiteInfo(
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86.zip" },
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86-fd.zip" },
                new string('a', 64));

            Assert.True(info.HasLite);

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: false, preferredHost: null, lite: true);
            Assert.Single(ordered);
            Assert.EndsWith("-win-x86-fd.zip", ordered[0]);
        }

        [Fact]
        public void FullInstallKeepsFullAsset()
        {
            var info = LiteInfo(
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86.zip" },
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86-fd.zip" },
                new string('a', 64));

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: false, preferredHost: null, lite: false);
            Assert.Single(ordered);
            Assert.EndsWith("-win-x86.zip", ordered[0]);
        }

        [Fact]
        public void LiteWithoutHashFallsBackToFullAsset()
        {
            // 清单只有地址、没有轻量包哈希：不能拿完整包的哈希去校验轻量包，直接退回完整包
            var info = LiteInfo(
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86.zip" },
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86-fd.zip" },
                null);

            Assert.False(info.HasLite);

            string[] ordered = UpdateService.PickDownloads(info, preferMirror: false, preferredHost: null, lite: true);
            Assert.EndsWith("-win-x86.zip", ordered[0]);
        }

        [Fact]
        public void LiteMirrorOrderFollowsPreference()
        {
            var info = LiteInfo(
                new[] { "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86.zip" },
                new[]
                {
                    "https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86-fd.zip",
                    "https://ghproxy.net/https://github.com/wj5666619/x/releases/download/v9.1/SAM-Modern-9.1.0-win-x86-fd.zip",
                },
                new string('a', 64));

            string[] domestic = UpdateService.PickDownloads(info, preferMirror: true, preferredHost: null, lite: true);
            Assert.Contains("ghproxy.net", domestic[0]);
            Assert.Equal(2, domestic.Length);
        }
    }

    public class InstallShapeTests
    {
        [Fact]
        public void MissingExeIsNotLite()
        {
            Assert.False(UpdateService.IsLiteInstall(Path.Combine(Path.GetTempPath(), "definitely-missing-sam.exe")));
        }

        [Fact]
        public void SmallExeCountsAsLite()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-lite-" + Guid.NewGuid().ToString("N") + ".exe");
            File.WriteAllBytes(path, new byte[2 * 1024 * 1024]);
            try
            {
                Assert.True(UpdateService.IsLiteInstall(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void BigExeIsNotLite()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-full-" + Guid.NewGuid().ToString("N") + ".exe");
            try
            {
                using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write))
                {
                    stream.SetLength(20L * 1024 * 1024); // 稀疏文件，不真写 20 MB
                }

                Assert.False(UpdateService.IsLiteInstall(path));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }

    public class PackageHashTests
    {
        private static string WriteTemp(byte[] bytes)
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-hash-" + Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllBytes(path, bytes);
            return path;
        }

        [Fact]
        public void CorrectHashPasses()
        {
            string path = WriteTemp(Encoding.UTF8.GetBytes("sam"));
            try
            {
                string actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
                Assert.True(UpdateService.Verify(path, actual));
                Assert.True(UpdateService.Verify(path, actual.ToLowerInvariant()));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void WrongHashFails()
        {
            string path = WriteTemp(new byte[] { 1, 2, 3, 4, 5 });
            try
            {
                Assert.False(UpdateService.Verify(path, new string('0', 64)));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingManifestHashIsTolerated()
        {
            string path = WriteTemp(new byte[] { 9 });
            try
            {
                Assert.True(UpdateService.Verify(path, null));
                Assert.True(UpdateService.Verify(path, "   "));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingFileNeverPassesWhenHashGiven()
        {
            Assert.False(UpdateService.Verify(Path.Combine(Path.GetTempPath(), "sam-none-" + Guid.NewGuid().ToString("N")), new string('a', 64)));
        }
    }

    public class LocalConfigTests
    {
        [Fact]
        public void AppsSectionIsParsed()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-localconfig-" + Guid.NewGuid().ToString("N") + ".vdf");
            File.WriteAllText(path, @"""UserLocalConfigStore""
{
	""Software""
	{
		""Valve""
		{
			""Steam""
			{
				""apps""
				{
					""440""
					{
						""LastPlayed""		""1700000000""
					}
					""570""
					{
						""LastPlayed""		""1700000001""
					}
				}
			}
		}
	}
}
");
            try
            {
                List<uint> apps = SteamLibrary.ParseLocalConfigApps(path);

                Assert.Equal(2, apps.Count);
                Assert.Contains(440u, apps);
                Assert.Contains(570u, apps);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void NestedKeysInsideAppsAreNotCounted()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-localconfig-" + Guid.NewGuid().ToString("N") + ".vdf");
            File.WriteAllText(path, "\"apps\"\n{\n\t\"620\"\n\t{\n\t\t\"123\"\t\t\"1\"\n\t}\n}\n");
            try
            {
                List<uint> apps = SteamLibrary.ParseLocalConfigApps(path);

                Assert.Single(apps);
                Assert.Equal(620u, apps[0]);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingAppsSectionIsEmpty()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-localconfig-" + Guid.NewGuid().ToString("N") + ".vdf");
            File.WriteAllText(path, "\"UserLocalConfigStore\"\n{\n}\n");
            try
            {
                Assert.Empty(SteamLibrary.ParseLocalConfigApps(path));
            }
            finally
            {
                File.Delete(path);
            }
        }
    }

    public class LanguagePackTests
    {
        private static string LangDirectory()
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                string candidate = Path.Combine(directory.FullName, "SAM.UI", "Lang");
                if (Directory.Exists(candidate) == true)
                {
                    return candidate;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException("找不到 SAM.UI\\Lang");
        }

        private static Dictionary<string, string> Load(string path)
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path));
        }

        [Fact]
        public void AllFiveLanguagesExist()
        {
            string[] expected = { "zh-Hans.json", "en.json", "fr.json", "ru.json", "es.json" };
            foreach (string name in expected)
            {
                Assert.True(File.Exists(Path.Combine(LangDirectory(), name)), name + " 缺失");
            }
        }

        [Fact]
        public void KeySetsAreIdentical()
        {
            string root = LangDirectory();
            Dictionary<string, string> baseline = Load(Path.Combine(root, "zh-Hans.json"));
            var baselineKeys = baseline.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();

            foreach (string name in new[] { "en.json", "fr.json", "ru.json", "es.json" })
            {
                Dictionary<string, string> other = Load(Path.Combine(root, name));
                var keys = other.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();

                var missing = baselineKeys.Except(keys).ToArray();
                var extra = keys.Except(baselineKeys).ToArray();

                Assert.True(missing.Length == 0, name + " 缺少：" + string.Join(", ", missing));
                Assert.True(extra.Length == 0, name + " 多出：" + string.Join(", ", extra));
            }
        }

        [Fact]
        public void NoEmptyTranslations()
        {
            string root = LangDirectory();
            foreach (string name in new[] { "zh-Hans.json", "en.json", "fr.json", "ru.json", "es.json" })
            {
                foreach (var pair in Load(Path.Combine(root, name)))
                {
                    Assert.False(string.IsNullOrWhiteSpace(pair.Value), name + " 的 " + pair.Key + " 为空");
                }
            }
        }
    }

    public class WorkerCountTests
    {
        [Fact]
        public void NeverExceedsWorkItems()
        {
            Assert.Equal(1, BatchThrottle.Resolve(1));
            Assert.True(BatchThrottle.Resolve(3) <= 3);
        }

        [Fact]
        public void StaysWithinSaneBounds()
        {
            int workers = BatchThrottle.Resolve(5000);

            Assert.InRange(workers, 1, 16);
        }

        [Fact]
        public void EnvOverrideWins()
        {
            string previous = Environment.GetEnvironmentVariable("SAM_BATCH_WORKERS");
            try
            {
                Environment.SetEnvironmentVariable("SAM_BATCH_WORKERS", "3");
                Assert.Equal(3, BatchThrottle.Resolve(100));

                Environment.SetEnvironmentVariable("SAM_BATCH_WORKERS", "999");
                Assert.True(BatchThrottle.Resolve(100) <= 16);
            }
            finally
            {
                Environment.SetEnvironmentVariable("SAM_BATCH_WORKERS", previous);
            }
        }
    }
}
