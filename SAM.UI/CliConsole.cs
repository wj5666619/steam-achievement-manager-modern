using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace SAM.UI
{
    /// <summary>
    /// 命令行输出引导。本程序是 WinExe，从 cmd / PowerShell 启动时没有自己的控制台，
    /// Console.WriteLine 会被直接丢掉；输出重定向到文件时句柄本来可用，这时不能去抢控制台，
    /// 否则反而绕过重定向。两种命令行（batch / update）共用这一份实现。
    /// </summary>
    public static class CliConsole
    {
        private static bool _enabled;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int processId);

        /// <summary>接管父进程控制台并切成 UTF-8；重复调用无副作用。</summary>
        public static void Enable()
        {
            if (_enabled == true)
            {
                return;
            }

            try
            {
                if (Console.IsOutputRedirected == false && AttachConsole(-1) == true)
                {
                    var stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false))
                    {
                        AutoFlush = true,
                    };
                    Console.SetOut(stdout);

                    var stderr = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false))
                    {
                        AutoFlush = true,
                    };
                    Console.SetError(stderr);
                }

                Console.OutputEncoding = Encoding.UTF8;
                _enabled = true;
            }
            catch (Exception)
            {
                // 接不上控制台（比如双击运行）就算了，结果照样写报告/返回值
            }
        }
    }
}
