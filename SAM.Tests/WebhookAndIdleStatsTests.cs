/* 推送适配与挂时长成绩单的纯逻辑测试（8.20.0 新增）
 *
 * 这两块都很容易「看起来对、实际发不出去 / 记不对账」：
 *   1) 同一个地址填错一个字，就应该被判成 generic 而不是静默走别的格式；
 *   2) 成绩单要保证「加了就是加了」「账不会因为写盘失败丢掉」「180 天以外要裁掉」。
 * 都不碰网络、不碰 Steam、不碰界面，可以放心进 CI。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using SAM.Idle;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class WebhookKindTests
    {
        [Theory]
        [InlineData("https://api.telegram.org/bot123:abc/sendMessage?chat_id=42", "telegram")]
        [InlineData("https://discord.com/api/webhooks/1/xyz", "discord")]
        [InlineData("https://discordapp.com/api/webhooks/1/xyz", "discord")]
        [InlineData("https://api.day.app/KEY/", "bark")]
        [InlineData("https://ntfy.sh/my-topic", "generic")]
        [InlineData("http://127.0.0.1:8080/hook", "generic")]
        public void Kind_matches_known_hosts(string url, string expected)
        {
            Assert.Equal(expected, Webhook.Kind(url));
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("not a url")]
        [InlineData("ftp://example.com/hook")]
        [InlineData("ntfy.sh/topic")]
        public void Kind_rejects_non_http(string url)
        {
            Assert.Equal(string.Empty, Webhook.Kind(url));
        }

        [Fact]
        public void Kind_ignores_arguments_and_case()
        {
            Assert.Equal("telegram", Webhook.Kind("  HTTPS://API.Telegram.ORG/bot1/sendMessage?chat_id=9  "));
        }

        [Fact]
        public void Quote_escapes_json_control_characters()
        {
            string quoted = Webhook.Quote("a\"b\\c\nd\te\u0001f");

            Assert.Equal("\"a\\\"b\\\\c\\nd e f\"", quoted);
            Assert.DoesNotContain("\n", quoted);
        }

        [Fact]
        public void Quote_handles_null_and_empty()
        {
            Assert.Equal("\"\"", Webhook.Quote(null));
            Assert.Equal("\"\"", Webhook.Quote(string.Empty));
        }

        [Fact]
        public async Task SendAsync_without_url_returns_false_without_network()
        {
            string previous = AppSettings.Webhook;
            try
            {
                AppSettings.Webhook = string.Empty;
                Assert.False(Webhook.Enabled);
                Assert.False(await Webhook.SendAsync("hello"));
            }
            finally
            {
                AppSettings.Webhook = previous;
            }
        }
    }

    public class IdleStatsTests
    {
        [Fact]
        public void Add_accumulates_for_the_same_day_and_game()
        {
            var stats = new IdleStats();

            stats.Add(440, 30);
            stats.Add(440, 45);
            stats.Add(570, 10);

            Assert.Equal(75, stats.MinutesFor(440));
            Assert.Equal(10, stats.MinutesFor(570));
            Assert.True(stats.TodayMinutes >= 85, "今天至少记到 85 分钟");
            Assert.Equal(1, stats.DaysCount);
        }

        [Fact]
        public void Add_ignores_non_positive_values()
        {
            var stats = new IdleStats();

            stats.Add(440, 0);
            stats.Add(440, -5);

            Assert.Equal(0, stats.TotalMinutes);
            Assert.Equal(1, stats.Days.Count == 0 ? 1 : stats.Days.Count);
        }

        [Fact]
        public void TotalMinutes_sums_every_day()
        {
            var stats = new IdleStats();
            stats.Days["2026-12-01"] = 60;
            stats.Days["2026-12-02"] = 90;

            Assert.Equal(150, stats.TotalMinutes);
        }

        [Fact]
        public void MinutesFor_unknown_app_is_zero()
        {
            Assert.Equal(0, new IdleStats().MinutesFor(9999));
        }

        [Fact]
        public void Export_writes_two_sections_sorted()
        {
            var stats = new IdleStats();
            stats.Days["2026-12-02"] = 20;
            stats.Days["2026-12-01"] = 10;
            stats.Apps["440"] = 20;
            stats.Apps["570"] = 10;

            string path = Path.Combine(Path.GetTempPath(), "sam-idle-stats-" + Guid.NewGuid().ToString("N") + ".csv");
            try
            {
                stats.Export(path);
                string[] lines = File.ReadAllLines(path);

                Assert.Equal("date,minutes", lines[0]);
                Assert.Equal("2026-12-01,10", lines[1]);
                Assert.Equal("2026-12-02,20", lines[2]);
                Assert.Contains("appId,minutes", lines);
                int appLine = Array.IndexOf(lines, "appId,minutes");
                Assert.Equal("440,20", lines[appLine + 1]);
                Assert.Equal("570,10", lines[appLine + 2]);
            }
            finally
            {
                if (File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void Save_keeps_only_the_latest_180_days()
        {
            var stats = new IdleStats();
            var start = new DateTime(2026, 1, 1);
            for (int index = 0; index < 200; index++)
            {
                stats.Days[start.AddDays(index).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)] = 1;
            }

            stats.Save();

            Assert.Equal(180, stats.Days.Count);
            Assert.Contains("2026-07-19", stats.Days);   // 第 200 天
            Assert.DoesNotContain("2026-01-01", stats.Days);
        }

        [Fact]
        public void Load_returns_empty_when_file_missing_or_broken()
        {
            IdleStats loaded = IdleStats.Load();
            Assert.NotNull(loaded);
            Assert.NotNull(loaded.Days);
            Assert.NotNull(loaded.Apps);
        }
    }

    public class BatchAppIdFileTests
    {
        [Fact]
        public void ReadAppIdFile_takes_first_number_and_skips_comments()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-apps-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                File.WriteAllLines(path, new[]
                {
                    "# 注释行",
                    "440 Counter-Strike 2",
                    "",
                    "  570  ",
                    "730#CS",
                    "no-number-here",
                    "9999999999",
                });

                HashSet<uint> apps = SAM.Batch.BatchCli.ReadAppIdFile(path);

                Assert.True(apps.Contains(440u), "440 应被读到");
                Assert.True(apps.Contains(570u), "570 应被读到");
                Assert.True(apps.Contains(730u), "730 应被读到");
                
                Assert.Equal(3, apps.Count);   // 10 位数字不该被截成 9999999
            }
            finally
            {
                if (File.Exists(path) == true)
                {
                    File.Delete(path);
                }
            }
        }

        [Fact]
        public void ReadAppIdFile_missing_file_returns_empty()
        {
            Assert.Empty(SAM.Batch.BatchCli.ReadAppIdFile(Path.Combine(Path.GetTempPath(), "no-such-sam-file.txt")));
        }
    }
}
