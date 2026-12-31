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
using System.Globalization;
using System.Windows.Forms;

namespace SAM.Picker
{
    internal class GameInfo
    {
        private string _Name;

        public uint Id;
        public string Type;
        public int ImageIndex;

        /// <summary>8.17.0：家人共享来的游戏（照样能开、能解锁，只是标出来）。</summary>
        public bool Shared;

        /// <summary>8.18.0：已知的成就进度（来自批量扫描的本地快照）；Total=0 表示未知。</summary>
        public int Unlocked;

        public int Total;

        /// <summary>8.18.0：本机有成就定义（否则「待解锁」这类筛选不该把它算进来）。</summary>
        public bool HasStats;

        /// <summary>8.18.0：累计游玩分钟数与最近启动时间（localconfig.vdf），0 表示没记录。</summary>
        public int PlayMinutes;

        public long LastPlayed;

        /// <summary>还差几项就 100%；进度未知时返回 int.MaxValue，排序自然沉到底。</summary>
        public int Remaining => this.Total <= 0 ? int.MaxValue : Math.Max(0, this.Total - this.Unlocked);

        /// <summary>8.23.0：用户星标收藏，排序置顶。</summary>
        public bool Favorite;

        /// <summary>完成度百分比；进度未知时 -1。</summary>
        public double Completion => this.Total <= 0 ? -1 : (100.0 * this.Unlocked) / this.Total;

        public string Name
        {
            get => this._Name;
            set => this._Name = value ?? "App " + this.Id.ToString(CultureInfo.InvariantCulture);
        }

        public string ImageUrl;

        public ListViewItem Item;

        public GameInfo(uint id, string type)
        {
            this.Id = id;
            this.Type = type;
            this.Name = null;
            this.ImageIndex = 0;
            this.ImageUrl = null;
        }
    }
}
