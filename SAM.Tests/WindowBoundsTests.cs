// Steam Achievement Manager — 窗口边界持久化解析单测（不建窗体、不碰消息循环）。

using System.Drawing;
using SAM.UI;
using Xunit;

namespace SAM.Tests
{
    public class WindowBoundsTests
    {
        [Theory]
        [InlineData("12,34,800,600", 12, 34, 800, 600)]
        [InlineData("0,0,1024,768", 0, 0, 1024, 768)]
        public void ParsesValidBounds(string saved, int x, int y, int w, int h)
        {
            Assert.True(WindowBounds.TryParse(saved, out Rectangle bounds));
            Assert.Equal(new Rectangle(x, y, w, h), bounds);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("12,34,800")]
        [InlineData("12,34,800,600,1")]
        [InlineData("a,34,800,600")]
        [InlineData("12,b,800,600")]
        public void RejectsInvalidBounds(string saved)
        {
            Assert.False(WindowBounds.TryParse(saved, out Rectangle bounds));
            Assert.Equal(Rectangle.Empty, bounds);
        }
    }
}
