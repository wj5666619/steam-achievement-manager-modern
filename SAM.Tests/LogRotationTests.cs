using System;
using System.IO;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    /// <summary>
    /// 挂时长常驻之后进程一跑就是几天，「一天一个文件」根本挡不住：原来只在进程第一次写日志时
    /// 清一次老文件，而且单文件没有上限。这里把「满 2 MB 分段 + 只留 3 段」钉住。
    /// </summary>
    public class LogRotationTests
    {
        [Fact]
        public void SegmentFileNameKeepsDirectoryAndDay()
        {
            string file = Path.Combine("C:", "logs", "app-20261223.log");
            Assert.Equal(Path.Combine("C:", "logs", "app-20261223.1.log"), Log.SegmentFile(file, 1));
            Assert.Equal(Path.Combine("C:", "logs", "app-20261223.3.log"), Log.SegmentFile(file, 3));
        }

        [Fact]
        public void RotateMovesFullFileToOneAndKeepsThreeSegments()
        {
            string directory = Path.Combine(Path.GetTempPath(), "sam-log-" + Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, "app-20261223.log");

            try
            {
                long big = (2L * 1024 * 1024) + 1;

                // 第一次：当天文件写到 2 MB 零 1 字节 → 该文件挪成 .1，留下空的新文件路径
                File.WriteAllText(file, new string('a', (int)big));
                Log.Rotate(file, 10);
                Assert.True(File.Exists(Log.SegmentFile(file, 1)));
                Assert.False(File.Exists(file));

                // 再来三轮：.1 → .2 → .3，第四轮把 .3 顶掉，永远不会出现 .4
                for (int round = 0; round < 3; round++)
                {
                    File.WriteAllText(file, new string('b', (int)big));
                    Log.Rotate(file, 10);
                }

                Assert.True(File.Exists(Log.SegmentFile(file, 1)));
                Assert.True(File.Exists(Log.SegmentFile(file, 2)));
                Assert.True(File.Exists(Log.SegmentFile(file, 3)));
                Assert.False(File.Exists(Log.SegmentFile(file, 4)));
                Assert.False(File.Exists(file));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        [Fact]
        public void SmallFileIsNotRotated()
        {
            string directory = Path.Combine(Path.GetTempPath(), "sam-log-" + Guid.NewGuid().ToString("n"));
            Directory.CreateDirectory(directory);
            string file = Path.Combine(directory, "app-20261223.log");

            try
            {
                File.WriteAllText(file, "hello");
                Log.Rotate(file, 5);

                Assert.True(File.Exists(file));
                Assert.False(File.Exists(Log.SegmentFile(file, 1)));
                Assert.Equal("hello", File.ReadAllText(file));
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }
    }
}
