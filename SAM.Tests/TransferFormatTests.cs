// Steam Achievement Manager — 传输格式解析单测：不连 Steam、不联网、不建窗口。

using System.Collections.Generic;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class TransferFormatTests
    {
        [Fact]
        public void ParsesFileAndMapsTargetStates()
        {
            const string json = @"{
              ""AppId"": 440,
              ""GameName"": ""Team Fortress 2"",
              ""Achievements"": [
                { ""Id"": ""ACH_1"", ""Name"": ""One"", ""Unlocked"": true },
                { ""Id"": ""ACH_2"", ""Name"": ""Two"", ""Unlocked"": false },
                { ""Id"": """", ""Name"": ""Skip"", ""Unlocked"": true }
              ],
              ""Stats"": [ { ""Id"": ""STAT_1"", ""Kind"": ""int"", ""Value"": ""5"" } ]
            }";

            Assert.True(TransferFile.TryParse(json, out TransferFile file));
            Assert.Equal(440u, (uint)file.AppId);

            Dictionary<string, bool> states = file.TargetStates();
            Assert.Equal(2, states.Count);
            Assert.True(states["ACH_1"]);
            Assert.False(states["ACH_2"]);
            Assert.Single(file.Stats);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("{ not json")]
        public void RejectsBadJson(string input)
        {
            Assert.False(TransferFile.TryParse(input, out TransferFile file));
            Assert.Null(file);
        }

        [Fact]
        public void RoundTripJsonKeepsStates()
        {
            var file = new TransferFile
            {
                AppId = 123,
                GameName = "Game",
                ExportedAt = TransferFile.NowStamp(),
            };
            file.Achievements.Add(new TransferAchievement { Id = "A", Unlocked = true });

            string json = file.ToJson();
            Assert.True(TransferFile.TryParse(json, out TransferFile back));
            Assert.True(back.TargetStates()["A"]);
        }
    }
}
