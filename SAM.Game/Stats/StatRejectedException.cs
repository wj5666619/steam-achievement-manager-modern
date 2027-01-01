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
 *    claim that you wrote the original software.
 *
 * 2. Altered source versions must be plainly marked as such, and must not
 *    be misrepresented as being the original software.
 *
 * 3. This notice may not be removed or altered from any source
 *    distribution.
 */

namespace SAM.Game.Stats
{
    /// <summary>统计值被规则拒绝的原因（非受保护项；受保护走 <see cref="StatIsProtectedException"/>）。</summary>
    internal enum StatRejectReason
    {
        /// <summary>新值超出 schema 声明的 [min, max] 范围。</summary>
        OutOfRange,

        /// <summary>增量型统计（increment-only）被要求调小。</summary>
        DecreaseNotAllowed,
    }

    /// <summary>统计值未通过范围 / 增量规则校验，提交前就在编辑层拦下。</summary>
    internal sealed class StatRejectedException : System.Exception
    {
        public StatRejectReason Reason { get; }

        public StatRejectedException(StatRejectReason reason)
        {
            this.Reason = reason;
        }

        public StatRejectedException(StatRejectReason reason, string message)
            : base(message)
        {
            this.Reason = reason;
        }
    }
}
