/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>主操作按钮（蓝青实心胶囊）。继承 ToolStripButton，原有逻辑里的类型转换依然成立。</summary>
    public class AccentToolStripButton : ToolStripButton
    {
        public AccentToolStripButton()
        {
            this.AutoSize = false;
            this.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
            this.ImageAlign = ContentAlignment.MiddleLeft;
            this.TextAlign = ContentAlignment.MiddleCenter;
            this.TextImageRelation = TextImageRelation.ImageBeforeText;
            this.Padding = new Padding(10, 0, 12, 0);
            this.Margin = new Padding(4, 9, 4, 9);
        }

        public override Size GetPreferredSize(Size constrainingSize)
        {
            var size = base.GetPreferredSize(constrainingSize);
            if (this.Height < 34)
            {
                size.Height = 34;
            }
            return size;
        }
    }

    /// <summary>开关型芯片按钮（“仅显示已解锁 / 未解锁”）。</summary>
    public class ChipToolStripButton : ToolStripButton
    {
        public ChipToolStripButton()
        {
            this.AutoSize = false;
            this.DisplayStyle = ToolStripItemDisplayStyle.Text;
            this.CheckOnClick = true;
            this.TextAlign = ContentAlignment.MiddleCenter;
            this.Margin = new Padding(2, 9, 2, 9);
            this.Height = 32;
        }
    }

    /// <summary>深色扁平工具栏。</summary>
    public class ThemedToolStrip : ToolStrip
    {
        public ThemedToolStrip()
        {
            this.AutoSize = false;
            this.GripStyle = ToolStripGripStyle.Hidden;
            this.BackColor = Theme.Surface;
            this.ForeColor = Theme.TextDim;
            this.Font = Theme.FontBase;
            this.Padding = new Padding(12, 0, 12, 0);
            this.ImageScalingSize = new Size(16, 16);
            this.Renderer = new DarkToolStripRenderer();
        }
    }

    /// <summary>深色状态栏。</summary>
    public class ThemedStatusStrip : StatusStrip
    {
        public ThemedStatusStrip()
        {
            this.SizingGrip = false;
            this.BackColor = Theme.Window;
            this.ForeColor = Theme.TextMuted;
            this.Font = Theme.FontSmall;
            this.Padding = new Padding(10, 0, 12, 0);
            this.Renderer = new DarkToolStripRenderer();
        }
    }
}
