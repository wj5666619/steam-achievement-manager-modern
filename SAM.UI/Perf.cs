/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 极轻量的耗时打点：只有设置了环境变量 SAM_TIMING=1 时才写文件，
 * 平时零开销、不产生任何文件。用于测量“列表多久出来 / 图标多久加载完”。
 */

using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace SAM.UI
{
    public static class Perf
    {
        public static readonly bool Enabled =
            string.Equals(Environment.GetEnvironmentVariable("SAM_TIMING"), "1", StringComparison.Ordinal);

        private static readonly DateTime Start = DateTime.UtcNow;
        private static readonly object Sync = new();

        public static void Mark(string stage)
        {
            if (Enabled == false)
            {
                return;
            }

            double elapsed = (DateTime.UtcNow - Start).TotalMilliseconds;

            lock (Sync)
            {
                try
                {
                    string path = Path.Combine(Path.GetTempPath(), "sam-timing.log");
                    File.AppendAllText(
                        path,
                        elapsed.ToString("0", CultureInfo.InvariantCulture).PadLeft(7) + " ms  " + stage + Environment.NewLine,
                        Encoding.UTF8);
                }
                catch (Exception)
                {
                    // 打点失败不影响任何功能
                }
            }
        }
    }
}
