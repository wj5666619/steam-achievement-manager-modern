/* Steam Achievement Manager — 现代化界面层（本文件为新增代码）
 *
 * 读取 UserGameStatsSchema_<appId>.bin 的公共逻辑。
 *
 * 拆出来的原因：交互窗口（Manager）和批量子进程（AutoRunner）都要解析同一份 schema。
 * 以前只有 Manager 会解析，批量跑几千款时每条流水线都得把整个窗口建出来才拿到成就列表。
 * 现在两边共用这一份代码，AutoRunner 可以在完全无窗口的情况下跑完。
 */

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SAM.API;
using SAM.API.Types;
using SAM.Game.Stats;

namespace SAM.Game
{
    internal static class GameSchema
    {
        /// <summary>
        /// 解析成就 / 统计定义。stats 可以传 null（批量模式不关心统计数据）。
        /// 返回 false 表示本机没有这份 schema，或者 schema 结构不对。
        /// </summary>
        public static bool Load(API.Client client, long gameId, List<AchievementDefinition> achievements, List<StatDefinition> stats)
        {
            string path;
            try
            {
                string fileName = string.Format(CultureInfo.InvariantCulture, "UserGameStatsSchema_{0}.bin", gameId);
                path = Path.Combine(API.Steam.GetInstallPath(), "appcache", "stats", fileName);
                if (File.Exists(path) == false)
                {
                    return false;
                }
            }
            catch (Exception)
            {
                return false;
            }

            KeyValue kv = KeyValue.LoadAsBinary(path);
            if (kv == null)
            {
                return false;
            }

            string currentLanguage;
            try
            {
                currentLanguage = client.SteamApps008.GetCurrentGameLanguage();
            }
            catch (Exception)
            {
                currentLanguage = "english";
            }

            KeyValue root = kv[gameId.ToString(CultureInfo.InvariantCulture)]["stats"];
            if (root.Valid == false || root.Children == null)
            {
                return false;
            }

            foreach (KeyValue stat in root.Children)
            {
                if (stat.Valid == false)
                {
                    continue;
                }

                UserStatType type;

                // 新版 schema 里类型是字符串（"Achievement" / "Integer" / "Float" …）
                KeyValue typeNode = stat["type"];
                if (typeNode.Valid == true && typeNode.Type == KeyValueType.String)
                {
                    if (Enum.TryParse((string)typeNode.Value, true, out type) == false)
                    {
                        type = UserStatType.Invalid;
                    }
                }
                else
                {
                    type = UserStatType.Invalid;
                }

                // 老版 schema 里是数字（type_int，缺了就看 type 本身）
                if (type == UserStatType.Invalid)
                {
                    KeyValue typeIntNode = stat["type_int"];
                    int rawType = typeIntNode.Valid == true
                        ? typeIntNode.AsInteger(0)
                        : typeNode.AsInteger(0);
                    type = (UserStatType)rawType;
                }

                switch (type)
                {
                    case UserStatType.Invalid:
                    {
                        break;
                    }

                    case UserStatType.Integer:
                    {
                        if (stats == null)
                        {
                            break;
                        }

                        string id = stat["name"].AsString("");
                        stats.Add(new IntegerStatDefinition
                        {
                            Id = id,
                            DisplayName = GetLocalizedString(stat["display"]["name"], currentLanguage, id),
                            MinValue = stat["min"].AsInteger(int.MinValue),
                            MaxValue = stat["max"].AsInteger(int.MaxValue),
                            MaxChange = stat["maxchange"].AsInteger(0),
                            IncrementOnly = stat["incrementonly"].AsBoolean(false),
                            SetByTrustedGameServer = stat["bSetByTrustedGS"].AsBoolean(false),
                            DefaultValue = stat["default"].AsInteger(0),
                            Permission = stat["permission"].AsInteger(0),
                        });
                        break;
                    }

                    case UserStatType.Float:
                    case UserStatType.AverageRate:
                    {
                        if (stats == null)
                        {
                            break;
                        }

                        string id = stat["name"].AsString("");
                        stats.Add(new FloatStatDefinition
                        {
                            Id = id,
                            DisplayName = GetLocalizedString(stat["display"]["name"], currentLanguage, id),
                            MinValue = stat["min"].AsFloat(float.MinValue),
                            MaxValue = stat["max"].AsFloat(float.MaxValue),
                            MaxChange = stat["maxchange"].AsFloat(0.0f),
                            IncrementOnly = stat["incrementonly"].AsBoolean(false),
                            DefaultValue = stat["default"].AsFloat(0.0f),
                            Permission = stat["permission"].AsInteger(0),
                        });
                        break;
                    }

                    case UserStatType.Achievements:
                    case UserStatType.GroupAchievements:
                    {
                        if (stat.Children == null)
                        {
                            break;
                        }

                        foreach (KeyValue bits in stat.Children.Where(
                                     b => string.Compare(b.Name, "bits", StringComparison.InvariantCultureIgnoreCase) == 0))
                        {
                            if (bits.Valid == false || bits.Children == null)
                            {
                                continue;
                            }

                            foreach (KeyValue bit in bits.Children)
                            {
                                string id = bit["name"].AsString("");
                                achievements.Add(new AchievementDefinition
                                {
                                    Id = id,
                                    Name = GetLocalizedString(bit["display"]["name"], currentLanguage, id),
                                    Description = GetLocalizedString(bit["display"]["desc"], currentLanguage, ""),
                                    IconNormal = bit["display"]["icon"].AsString(""),
                                    IconLocked = bit["display"]["icon_gray"].AsString(""),
                                    IsHidden = bit["display"]["hidden"].AsBoolean(false),
                                    Permission = bit["permission"].AsInteger(0),
                                });
                            }
                        }

                        break;
                    }

                    default:
                    {
                        throw new InvalidOperationException("invalid stat type");
                    }
                }
            }

            return true;
        }

        /// <summary>按当前游戏语言取本地化字符串，退到 english、再退到原值。</summary>
        public static string GetLocalizedString(KeyValue kv, string language, string defaultValue)
        {
            string name = kv[language].AsString("");
            if (string.IsNullOrEmpty(name) == false)
            {
                return name;
            }

            if (language != "english")
            {
                name = kv["english"].AsString("");
                if (string.IsNullOrEmpty(name) == false)
                {
                    return name;
                }
            }

            name = kv.AsString("");
            if (string.IsNullOrEmpty(name) == false)
            {
                return name;
            }

            return defaultValue;
        }
    }
}
