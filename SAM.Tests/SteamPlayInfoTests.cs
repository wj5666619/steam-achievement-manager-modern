using System.Collections.Generic;
using System.IO;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// 选择器的「游玩 N 小时 / 最近 yyyy-MM-dd」全靠 localconfig.vdf 的 apps 段。
    /// 这里把三种真实形态钉住：普通块、块里还有嵌套块（BadgeData）、只有 LastPlayed 没 Playtime。
    /// </summary>
    public class SteamPlayInfoTests
    {
        private static string Write(string text)
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-playinfo-" + System.Guid.NewGuid().ToString("n") + ".vdf");
            File.WriteAllText(path, text);
            return path;
        }

        private const string Sample = "\"UserLocalConfigStore\"\n{\n\t\"Software\"\n\t{\n\t\t\"Valve\"\n\t\t{\n" +
            "\t\t\t\"Steam\"\n\t\t\t{\n\t\t\t\t\"apps\"\n\t\t\t\t{\n" +
            "\t\t\t\t\t\"440\"\n\t\t\t\t\t{\n" +
            "\t\t\t\t\t\t\"LastPlayed\"\t\t\"1797848052\"\n" +
            "\t\t\t\t\t\t\"Playtime\"\t\t\"155\"\n" +
            "\t\t\t\t\t\t\"BadgeData\"\n\t\t\t\t\t\t{\n" +
            "\t\t\t\t\t\t\t\"Playtime\"\t\t\"1\"\n" +
            "\t\t\t\t\t\t}\n" +
            "\t\t\t\t\t}\n" +
            "\t\t\t\t\t\"480\"\n\t\t\t\t\t{\n" +
            "\t\t\t\t\t\t\"LastPlayed\"\t\t\"1700000000\"\n" +
            "\t\t\t\t\t}\n" +
            "\t\t\t\t\t\"570\"\n\t\t\t\t\t{\n" +
            "\t\t\t\t\t\t\"Playtime\"\t\t\"0\"\n" +
            "\t\t\t\t\t}\n" +
            "\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n";

        [Fact]
        public void ParsesPlaytimeAndLastPlayed()
        {
            string path = Write(Sample);
            try
            {
                Dictionary<uint, PlayRecord> map = SteamPlayInfo.Parse(path);

                Assert.Equal(2, map.Count);
                Assert.Equal(155, map[440].Minutes);
                Assert.Equal(1797848052L, map[440].LastPlayed);
                Assert.Equal(155 / 60.0, map[440].Hours, 3);

                // 只有最近游玩、没时长的也算一条记录
                Assert.Equal(0, map[480].Minutes);
                Assert.Equal(1700000000L, map[480].LastPlayed);

                // 全 0 的块直接丢，不让它污染排序
                Assert.False(map.ContainsKey(570));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingAppsSectionYieldsEmptyMap()
        {
            string path = Write("\"UserLocalConfigStore\"\n{\n\t\"friends\"\t\t\"1\"\n}\n");
            try
            {
                Assert.Empty(SteamPlayInfo.Parse(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingSteamPathYieldsEmptyMap()
        {
            Assert.Empty(SteamPlayInfo.Load(null));
            Assert.Empty(SteamPlayInfo.Load(Path.Combine(Path.GetTempPath(), "sam-no-such-steam-" + System.Guid.NewGuid().ToString("n"))));
        }
    }
}
