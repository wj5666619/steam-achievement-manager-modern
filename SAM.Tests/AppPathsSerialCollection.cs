/* 碰 AppPaths 全局数据目录 / SAM_DATA 环境变量 / AppSettings 静态状态的用例归到同一 collection。
 *
 * 这些状态是进程级全局的：环境变量改了会影响所有并行用例，AppPaths/AppSettings 的静态缓存
 * 一旦被 Reset，另一个并行用例下一次访问就会重解析到别的目录，出现「写进 A 目录、从 B 目录读」
 * 的偶发失败。归到同一 collection 后 xUnit 保证组内串行，组外仍可并行。
 */

using Xunit;

namespace SAM.Tests
{
    [CollectionDefinition("AppPathsSerial")]
    public sealed class AppPathsSerialCollection
    {
    }
}
