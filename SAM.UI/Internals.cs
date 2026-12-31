// 让单元测试能直接验日志分段（Rotate），不用真往用户的日志目录里灌 2 MB 垃圾。
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("SAM.Tests")]
[assembly: InternalsVisibleTo("SAM.Preview")]
