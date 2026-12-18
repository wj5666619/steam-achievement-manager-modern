// 让单元测试能摸到 internal 的账本类型（BatchState / BatchRecord）。
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("SAM.Tests")]
