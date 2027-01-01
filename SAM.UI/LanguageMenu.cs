/* Steam Achievement Manager — 现代化界面层（本文件为新增代码） */

using System;
using System.Drawing;
using System.Windows.Forms;

namespace SAM.UI
{
    /// <summary>
    /// 语言切换入口：工具条上的地球下拉 + 独立的右键菜单，四个窗口共用同一套构建逻辑。
    /// 切换后 Lang.Set 会写设置并触发 Changed，各窗口自己重刷文案。
    /// </summary>
    public static class LanguageMenu
    {
        /// <summary>工具条用的下拉按钮（后接在 ToolStrip.Items 里即可）。</summary>
        public static ToolStripDropDownButton CreateToolStripButton(bool accent = false)
        {
            var button = new ToolStripDropDownButton
            {
                AutoSize = false,
                DisplayStyle = ToolStripItemDisplayStyle.ImageAndText,
                Image = Glyphs.Create(Glyphs.Globe, 16, accent == true ? Theme.Accent : Theme.TextDim),
                ImageTransparentColor = Color.Magenta,
                ImageScaling = ToolStripItemImageScaling.None,
                Margin = new Padding(2, 11, 2, 11),
                Padding = new Padding(10, 0, 12, 0),
                Size = new Size(122, 34),
                TextAlign = ContentAlignment.MiddleCenter,
                TextImageRelation = TextImageRelation.ImageBeforeText,
                ShowDropDownArrow = true,
            };

            Refresh(button);
            button.DropDownOpening += (sender, e) =>
            {
                Fill(button);
                Refresh(button);
            };

            return button;
        }

        /// <summary>普通按钮/标签点开后弹出的语言菜单。</summary>
        public static ContextMenuStrip CreateContextMenu()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new DarkToolStripRenderer(),
            };
            Fill(menu);
            menu.Opening += (sender, e) => Fill(menu);
            return menu;
        }

        /// <summary>语言变了以后刷新按钮上的文字。</summary>
        public static void Refresh(ToolStripDropDownButton button)
        {
            if (button == null)
            {
                return;
            }

            button.Text = Lang.NativeName(Lang.Current);
            button.ToolTipText = Lang.T("launcher.language");
        }

        private static void Fill(ToolStripDropDownButton button)
        {
            button.DropDownItems.Clear();
            foreach (var item in BuildItems())
            {
                button.DropDownItems.Add(item);
            }
        }

        private static void Fill(ContextMenuStrip menu)
        {
            menu.Items.Clear();
            foreach (var item in BuildItems())
            {
                menu.Items.Add(item);
            }
        }

        private static ToolStripItem[] BuildItems()
        {
            var items = new ToolStripMenuItem[Lang.Supported.Length];
            for (int i = 0; i < Lang.Supported.Length; i++)
            {
                var language = Lang.Supported[i];
                var item = new ToolStripMenuItem(language.NativeName)
                {
                    Checked = string.Equals(language.Code, Lang.Current, StringComparison.OrdinalIgnoreCase) == true,
                    Tag = language.Code,
                };

                item.Click += (sender, e) =>
                {
                    if (sender is ToolStripMenuItem clicked && clicked.Tag is string code)
                    {
                        Lang.Set(code);
                    }
                };

                items[i] = item;
            }

            return items;
        }
    }
}
