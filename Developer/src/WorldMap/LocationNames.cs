using System;
using System.Collections.Generic;
using System.Linq;
using StardewValley;

namespace FishCatchCount
{
    internal static class LocationNames
    {
        private static readonly Dictionary<string, string> Chinese = new(StringComparer.Ordinal)
        {
            ["Farm"] = "农场",
            ["FarmHouse"] = "农舍",
            ["Cabin"] = "小屋",
            ["FarmCave"] = "农场洞穴",
            ["Greenhouse"] = "温室",
            ["Coop"] = "鸡舍",
            ["Barn"] = "畜棚",
            ["Shed"] = "棚屋",
            ["SlimeHutch"] = "史莱姆屋",
            ["Cellar"] = "地窖",
            ["BeachNightMarket"] = "夜市海滩",
            ["BoatTunnel"] = "威利的船坞",
            ["BugLand"] = "变种虫穴",
            ["Caldera"] = "火山口",
            ["CaptainRoom"] = "船长室",
            ["Club"] = "赌场",
            ["DesertFestival"] = "沙漠节会场",
            ["HarveyRoom"] = "哈维的房间",
            ["IslandEast"] = "姜岛东部",
            ["IslandFarmCave"] = "姜岛农场洞穴",
            ["IslandFarmHouse"] = "姜岛农舍",
            ["IslandFieldOffice"] = "姜岛办事处",
            ["IslandHut"] = "雷欧的小屋",
            ["IslandNorth"] = "姜岛北部",
            ["IslandNorthCave1"] = "姜岛北部洞穴",
            ["IslandShrine"] = "姜岛神龛",
            ["IslandSouth"] = "姜岛码头",
            ["IslandSouthEast"] = "姜岛东南海滩",
            ["IslandSouthEastCave"] = "海盗湾",
            ["IslandWest"] = "姜岛西部",
            ["IslandWestCave1"] = "姜岛西部洞穴",
            ["JojaMart"] = "乔家超市",
            ["AbandonedJojaMart"] = "废弃乔家超市",
            ["LeoTreeHouse"] = "雷欧的树屋",
            ["LewisBasement"] = "刘易斯的地下室",
            ["MasteryCave"] = "精通洞穴",
            ["MermaidHouse"] = "美人鱼小屋",
            ["Mountain"] = "山区",
            ["QiNutRoom"] = "齐先生的核桃房",
            ["SandyHouse"] = "绿洲商店",
            ["SebastianRoom"] = "塞巴斯蒂安的房间",
            ["SkullCave"] = "骷髅洞穴入口",
            ["Submarine"] = "潜水艇",
            ["Summit"] = "山顶",
            ["Sunroom"] = "日光室",
            ["WitchHut"] = "女巫小屋",
            ["WitchSwamp"] = "女巫沼泽",
            ["WitchWarpCave"] = "女巫传送洞穴",
            ["BathHouse_Entry"] = "温泉入口",
            ["BathHouse_MensLocker"] = "温泉男更衣室",
            ["BathHouse_WomensLocker"] = "温泉女更衣室",
            ["BathHouse_Pool"] = "温泉池",
            ["Trailer_Big"] = "潘姆和潘妮的新家",
            ["WizardHouseBasement"] = "法师塔地下室",
            ["Beach"] = "海滩"
        };

        internal static string Get(GameLocation location)
        {
            string id = location.Name ?? "";
            bool zh = LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.zh;
            if (id == "Farm")
                return zh ? "农场" : "Farm";
            if (zh && Chinese.TryGetValue(id, out var translated))
                return translated;
            if (zh && id.StartsWith("Cellar", StringComparison.Ordinal) && int.TryParse(id.AsSpan(6), out int number))
                return $"地窖 {number}";

            string native = location.DisplayName;
            if (!string.IsNullOrWhiteSpace(native) && !native.StartsWith("Strings\\", StringComparison.Ordinal)
                && (!zh || native.Any(character => character is >= '\u3400' and <= '\u9fff') && native != Game1.getFarm()?.DisplayName))
                return native;
            return zh ? "扩展地点" : id;
        }
    }
}
