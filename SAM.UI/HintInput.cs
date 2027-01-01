/* Steam Achievement Manager — 输入框占位提示（本文件为新增代码）
 *
 * 深色主题下系统 `PlaceholderText` 是系统灰、几乎看不清；这里沿用「空框里放提示字」的
 * 老办法：未输入时显示 TextDim 提示，聚焦清空并切回正文色，失焦为空再还原提示。
 * 提示文本与输入内容用 `ConditionalWeakTable` 绑定，窗体回收后自动释放，不留静态引用。
 */

using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>深色可见的输入框占位提示助手。</summary>
    public static class HintInput
    {
        private static readonly ConditionalWeakTable<TextBox, string> Hints = new();

        /// <summary>
        /// 绑定占位提示。<paramref name="initialValue"/> 为空时先显示提示字，否则保留既有值。
        /// </summary>
        /// <param name="box">输入框。</param>
        /// <param name="hint">占位提示文本（不可与真实输入相同）。</param>
        /// <param name="initialValue">初始真实值；传 null 或空串表示空框。</param>
        public static void Attach(TextBox box, string hint, string initialValue = null)
        {
            Hints.AddOrUpdate(box, hint ?? string.Empty);

            string value = initialValue ?? string.Empty;
            if (value.Length == 0)
            {
                box.Text = hint ?? string.Empty;
                box.ForeColor = Theme.TextDim;
            }
            else
            {
                box.Text = value;
                box.ForeColor = Theme.Text;
            }

            box.GotFocus -= OnGotFocus;
            box.LostFocus -= OnLostFocus;
            box.GotFocus += OnGotFocus;
            box.LostFocus += OnLostFocus;
        }

        /// <summary>清空后手动还原占位提示（聚焦态下失焦事件不会触发时使用）。</summary>
        public static void Restore(TextBox box)
        {
            if (Hints.TryGetValue(box, out string hint) && box.Text.Length == 0)
            {
                box.Text = hint;
                box.ForeColor = Theme.TextDim;
            }
        }

        /// <summary>读取去除占位提示后的真实文本（空框返回空串）。</summary>
        public static string Text(TextBox box)
        {
            if (Hints.TryGetValue(box, out string hint) && box.Text == hint)
            {
                return string.Empty;
            }

            return (box.Text ?? string.Empty).Trim();
        }

        private static void OnGotFocus(object sender, System.EventArgs e)
        {
            var box = (TextBox)sender;
            if (Hints.TryGetValue(box, out string hint) && box.Text == hint)
            {
                box.Text = string.Empty;
                box.ForeColor = Theme.Text;
            }
        }

        private static void OnLostFocus(object sender, System.EventArgs e)
        {
            var box = (TextBox)sender;
            if (Hints.TryGetValue(box, out string hint) && box.Text.Length == 0)
            {
                box.Text = hint;
                box.ForeColor = Theme.TextDim;
            }
        }
    }
}
