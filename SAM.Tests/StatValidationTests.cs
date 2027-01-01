/* 统计值校验规则的纯逻辑测试：范围夹取之外的拒绝、增量型下调、受保护项。
 *
 * 不连 Steam、不建窗口；只直接调 Info 的 Value setter，校验抛的异常类型与原因。
 */

using SAM.Game.Stats;
using Xunit;

namespace SAM.Tests
{
    public class StatValidationTests
    {
        private static IntStatInfo MakeInt(int current, int min, int max, bool incrementOnly = false, int permission = 0)
        {
            return new IntStatInfo
            {
                Id = "kills",
                DisplayName = "Kills",
                IntValue = current,
                OriginalValue = current,
                MinValue = min,
                MaxValue = max,
                IsIncrementOnly = incrementOnly,
                Permission = permission,
            };
        }

        [Fact]
        public void Int_value_within_range_is_accepted()
        {
            var stat = MakeInt(10, 0, 100);
            stat.Value = "50";
            Assert.Equal(50, stat.IntValue);
        }

        [Theory]
        [InlineData("101")]
        [InlineData("-1")]
        public void Int_out_of_range_is_rejected(string raw)
        {
            var stat = MakeInt(10, 0, 100);
            var ex = Assert.Throws<StatRejectedException>(() => stat.Value = raw);
            Assert.Equal(StatRejectReason.OutOfRange, ex.Reason);
            Assert.Equal(10, stat.IntValue);
        }

        [Fact]
        public void Increment_only_int_cannot_decrease_but_can_rise()
        {
            var stat = MakeInt(10, 0, 100, incrementOnly: true);

            var down = Assert.Throws<StatRejectedException>(() => stat.Value = "5");
            Assert.Equal(StatRejectReason.DecreaseNotAllowed, down.Reason);

            stat.Value = "20";
            Assert.Equal(20, stat.IntValue);
        }

        [Fact]
        public void Protected_int_rejects_change_but_keeps_same_value()
        {
            var stat = MakeInt(10, 0, 100, permission: 2);

            Assert.Throws<StatIsProtectedException>(() => stat.Value = "40");
            Assert.Equal(10, stat.IntValue);

            // 写成与当前相同的值不算改动，不应拒绝。
            stat.Value = "10";
            Assert.Equal(10, stat.IntValue);
        }

        [Fact]
        public void Non_numeric_int_is_invalid()
        {
            var stat = MakeInt(10, 0, 100);
            Assert.Throws<System.FormatException>(() => stat.Value = "abc");
        }

        private static FloatStatInfo MakeFloat(float current, float min, float max, bool incrementOnly = false, int permission = 0)
        {
            return new FloatStatInfo
            {
                Id = "ratio",
                DisplayName = "Ratio",
                FloatValue = current,
                OriginalValue = current,
                MinValue = min,
                MaxValue = max,
                IsIncrementOnly = incrementOnly,
                Permission = permission,
            };
        }

        [Fact]
        public void Float_value_within_range_is_accepted()
        {
            var stat = MakeFloat(0.5f, 0f, 1f);
            stat.Value = "0.8";
            Assert.Equal(0.8f, stat.FloatValue, 3);
        }

        [Fact]
        public void Float_out_of_range_is_rejected()
        {
            var stat = MakeFloat(0.5f, 0f, 1f);
            var ex = Assert.Throws<StatRejectedException>(() => stat.Value = "1.2");
            Assert.Equal(StatRejectReason.OutOfRange, ex.Reason);
        }

        [Fact]
        public void Increment_only_float_cannot_decrease()
        {
            var stat = MakeFloat(0.5f, 0f, 1f, incrementOnly: true);
            var ex = Assert.Throws<StatRejectedException>(() => stat.Value = "0.2");
            Assert.Equal(StatRejectReason.DecreaseNotAllowed, ex.Reason);
        }
    }
}
