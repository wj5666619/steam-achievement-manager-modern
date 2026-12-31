/* Copyright (c) 2024 Rick (rick 'at' gibbed 'dot' us)
 *
 * This software is provided 'as-is', without any express or implied
 * warranty. In no event will the authors be held liable for any damages
 * arising from the use of this software.
 *
 * Permission is granted to anyone to use this software for any purpose,
 * including commercial applications, and to alter it and redistribute it
 * freely, subject to the following restrictions:
 *
 * 1. The origin of this software must not be misrepresented; you must not
 *    claim that you wrote the original software. If you use this software
 *    in a product, an acknowledgment in the product documentation would
 *    be appreciated but is not required.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

using System;
using System.Windows.Forms;

namespace SAM.Game.Stats
{
    internal class AchievementInfo
    {
        public string Id;
        public bool IsAchieved;
        public DateTime? UnlockTime;
        public int Permission;
        public string IconNormal;
        public string IconLocked;
        public string Name;
        public string Description;

        /// <summary>全站解锁百分比（0–100），拉不到就是 null —— 只影响显示，不参与任何判断。</summary>
        public double? Rarity;

        /// <summary>提交后回读仍未解锁：Steam 静默拒绝了这条（受保护 / 不允许写）。仅备查标记。</summary>
        public bool RejectedAfterStore;

        /// <summary>8.23.0：该成就是否为隐藏成就（schema 的 hidden 标志）。</summary>
        public bool IsHidden;

        public ListViewItem Item;

        #region public int ImageIndex;
        public int ImageIndex
        {
            get => this.Item.ImageIndex;
            set => this.Item.ImageIndex = value;
        }
        #endregion
    }
}
