/* 测试可见性：成绩单（IdleStats）与命令行判定这类纯逻辑要给 SAM.Tests 直接调用，
 * 不想为了测试把它们改成 public 污染对外 API，因此只对测试程序集开放。 */

using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("SAM.Tests")]
