// Steam Achievement Manager — 现代化界面层（本文件为新增代码）
//
// 纯逻辑单元测试：不连 Steam、不联网、不建窗口。
// 覆盖三件「改坏了很难在真机上发现」的规则：
//   1. 增量跳过只在 empty / not-owned 且 30 天内生效；
//   2. 失败清单只收 failed；
//   3. 更新包必须真的是 zip（镜像常返回 HTML 错误页）。

using System;
using System.Collections.Generic;
using System.IO;
using SAM.Batch;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class BatchStateTests
    {
        [Fact]
        public void EmptyWithinMonthIsSkipped()
        {
            var state = new BatchState();
            state.Record(440, "empty", 0);

            Assert.True(state.ShouldSkip(440));
        }

        [Fact]
        public void NotOwnedWithinMonthIsSkipped()
        {
            var state = new BatchState();
            state.Record(999999, "not-owned", 0);

            Assert.True(state.ShouldSkip(999999));
        }

        [Theory]
        [InlineData("ok")]
        [InlineData("protected")]
        [InlineData("failed")]
        [InlineData("restored")]
        public void SuccessOrFailureIsAlwaysRetried(string result)
        {
            var state = new BatchState();
            state.Record(440, result, 3);

            // ok 可能因为游戏更新加了成就而过时；failed 需要重试；都不该被跳过。
            Assert.False(state.ShouldSkip(440));
        }

        [Fact]
        public void OldStampIsNotSkipped()
        {
            var state = new BatchState();
            state.Games["440"] = new BatchRecord
            {
                Result = "empty",
                At = DateTime.UtcNow.AddDays(-45).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
            };

            Assert.False(state.ShouldSkip(440));
        }

        [Fact]
        public void FailedIdsOnlyContainFailures()
        {
            var state = new BatchState();
            state.Record(1, "ok", 5);
            state.Record(2, "failed", 0);
            state.Record(3, "empty", 0);
            state.Record(4, "failed", 0);

            HashSet<uint> failed = state.FailedAppIds();

            Assert.Equal(2, failed.Count);
            Assert.Contains(2u, failed);
            Assert.Contains(4u, failed);
        }
    }

    public class UpdatePackageTests
    {
        [Fact]
        public void HtmlErrorPageIsNotAZip()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-test-" + Guid.NewGuid().ToString("N") + ".bin");
            File.WriteAllText(path, "<!doctype html><html><body>404 Not Found</body></html>");

            try
            {
                Assert.False(UpdateService.IsZip(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void RealZipHeaderIsAccepted()
        {
            string path = Path.Combine(Path.GetTempPath(), "sam-test-" + Guid.NewGuid().ToString("N") + ".zip");
            var bytes = new byte[4096];
            bytes[0] = 0x50; // P
            bytes[1] = 0x4B; // K
            bytes[2] = 0x03;
            bytes[3] = 0x04;
            File.WriteAllBytes(path, bytes);

            try
            {
                Assert.True(UpdateService.IsZip(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void MissingFileIsNotAZip()
        {
            Assert.False(UpdateService.IsZip(Path.Combine(Path.GetTempPath(), "sam-nope-" + Guid.NewGuid().ToString("N") + ".zip")));
        }
    }
}
