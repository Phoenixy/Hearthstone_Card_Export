// A Hearthstone Hungary alkalmazás saját olvasói a Firestone könyvtára mellé (az external\unityspy forrása változatlan marad,
// a tools\update-unityspy.ps1 frissítése ezt a fájlt nem érinti). Ugyanabba a szerelvénybe fordul, így eléri a könyvtár belső osztályait.
namespace HearthstoneHungary.Memory
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using HackF5.UnitySpy;
    using HackF5.UnitySpy.HearthstoneLib;
    using HackF5.UnitySpy.HearthstoneLib.Detail;
    using HackF5.UnitySpy.HearthstoneLib.Detail.Match;

    /// <summary>Egy formátum rangja a játék memóriájából (NetCacheMedalInfo).</summary>
    public sealed class MedalData
    {
        /// <summary>A játék FormatType értéke: 1 = Wild, 2 = Standard, 3 = Classic, 4 = Twist.</summary>
        public int Format;

        /// <summary>1 = Bronz 10 … 50 = Gyémánt 1, 51 = Legenda; 0, ha nem állapítható meg.</summary>
        public int Rank;

        /// <summary>Legenda helyezés (0, ha nincs).</summary>
        public int Legend;

        /// <summary>A szezon legjobb rangja ugyanezen a skálán (0, ha nem ismert).</summary>
        public int BestRank;

        public int SeasonId;
    }

    /// <summary>A Battlegrounds rating a játék memóriájából (a játék a Battlegrounds előcsarnokába lépve frissíti); -1, ha nem olvasható.</summary>
    public sealed class BaconRating
    {
        public int Rating = -1;
        public int DuosRating = -1;
    }

    public static class HshuMemory
    {
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;

        // A MindVision a kiolvasott folyamat képét privát mezőben tartja; a saját olvasóinkhoz ezt kérjük el.
        private static readonly FieldInfo ImageField = typeof(MindVision).GetField("image", Hidden);

        // A liga és a csillagszint → rang (pl. "gold5") fordítása a könyvtár saját, privát függvényével.
        private static readonly MethodInfo LeagueRankMethod = typeof(MatchInfoReader).GetMethod("GetLeagueRank", Hidden);

        private static HearthstoneImage Image(MindVision mindVision) => ImageField?.GetValue(mindVision) as HearthstoneImage;

        public static BaconRating ReadBaconRating(MindVision mindVision)
        {
            var result = new BaconRating();
            var image = Image(mindVision);
            if (image == null)
                return result;
            var info = image.GetNetCacheService("NetCacheBaconRatingInfo") as IManagedObjectInstance;
            if (info == null)
                return result;
            result.Rating = Int(info, -1, "<Rating>k__BackingField", "Rating");
            result.DuosRating = Int(info, -1, "<DuosRating>k__BackingField", "DuosRating");
            return result;
        }

        /// <summary>A rangok formátumonként, a meccseken kívül is. null, ha most nem olvasható; ilyenkor a <paramref name="diagnostics"/> megmondja, hol akadt el.</summary>
        public static List<MedalData> ReadMedals(MindVision mindVision, out string diagnostics)
        {
            diagnostics = null;
            var image = Image(mindVision);
            if (image == null)
            {
                diagnostics = "a MindVision képe nem érhető el";
                return null;
            }
            var info = image.GetNetCacheService("NetCacheMedalInfo") as IManagedObjectInstance;
            if (info == null)
            {
                diagnostics = "nincs NetCacheMedalInfo (a játék még nem töltötte be)";
                return null;
            }
            var map = Obj(info, "<MedalData>k__BackingField", "MedalData", "m_medalData");
            if (map == null)
            {
                diagnostics = "NetCacheMedalInfo mezői: " + FieldNames(info);
                return null;
            }
            var values = MapValues(map, out var keys);
            if (values == null)
            {
                diagnostics = "MedalData (" + map.TypeDefinition?.Name + ") mezői: " + FieldNames(map);
                return null;
            }

            var result = new List<MedalData>();
            string unreadable = null;
            for (var i = 0; i < values.Count; i++)
            {
                var medal = values[i];
                if (medal == null)
                    continue;
                var starLevel = Int(medal, int.MinValue, "_StarLevel", "<StarLevel>k__BackingField", "starLevel");
                if (starLevel == int.MinValue)
                {
                    unreadable = "MedalInfoData (" + medal.TypeDefinition?.Name + ") mezői: " + FieldNames(medal);
                    continue;
                }
                var format = Int(medal, 0, "_FormatType", "<FormatType>k__BackingField", "format");
                if (format == 0 && keys != null && i < keys.Count)
                    format = keys[i];
                var league = Int(medal, -1, "_LeagueId", "<LeagueId>k__BackingField", "leagueId");
                var legend = Math.Max(0, Int(medal, 0, "_LegendRank", "<LegendRank>k__BackingField", "legendIndex"));
                var bestStarLevel = Int(medal, 0, "_BestStarLevel", "<BestStarLevel>k__BackingField", "bestStarLevel");
                var data = new MedalData
                {
                    Format = format,
                    Legend = legend,
                    SeasonId = Int(medal, 0, "_SeasonId", "<SeasonId>k__BackingField", "seasonId"),
                    Rank = legend > 0 ? 51 : Rank(image, league, starLevel),
                };
                data.BestRank = legend > 0 ? 51 : bestStarLevel > 0 ? Rank(image, league, bestStarLevel) : 0;
                if (data.Rank == 0)
                    data.Legend = 0;
                result.Add(data);
            }
            if (result.Count == 0)
                diagnostics = unreadable ?? "a MedalData üres";
            return result.Count > 0 ? result : null;
        }

        /// <summary>A liga + csillagszint a közös skálán (1 = Bronz 10 … 50 = Gyémánt 1, 51 = Legenda); 0, ha nem állapítható meg (pl. a kezdők ligája).</summary>
        private static int Rank(HearthstoneImage image, int league, int starLevel)
        {
            if (starLevel <= 0)
                return 0;
            if (LeagueRankMethod != null)
            {
                try
                {
                    var info = LeagueRankMethod.Invoke(null, new object[] { image, league, starLevel });
                    if (info != null)
                    {
                        var type = info.GetType();
                        var leagueId = Convert.ToInt32(type.GetProperty("LeagueId")?.GetValue(info) ?? -1);
                        var rank = Convert.ToInt32(type.GetProperty("Rank")?.GetValue(info) ?? -1);
                        // a könyvtár ligái: 5 = bronz … 1 = gyémánt, ligánként 10-től 1-ig
                        if (leagueId >= 1 && leagueId <= 5 && rank >= 1 && rank <= 10)
                            return (5 - leagueId) * 10 + (11 - rank);
                    }
                    // a rendes ligában az 50 fölötti csillagszint a Legenda (a helyezés ilyenkor még nem ismert)
                    return 0;
                }
                catch (Exception)
                {
                    // a könyvtár függvénye megváltozott: marad a csillagszint
                }
            }
            return starLevel <= 50 ? starLevel : 0;
        }

        /// <summary>Szótár (a játék Map-je vagy a .NET Dictionary-je) értékei objektumként; a kulcsok számként, ha kiolvashatók.</summary>
        private static List<IManagedObjectInstance> MapValues(IManagedObjectInstance map, out List<int> keys)
        {
            keys = null;
            try
            {
                var count = Int(map, -1, "count", "_count");
                if (map.GetValue<object>("valueSlots", false) is Array valueSlots)
                {
                    var keySlots = map.GetValue<object>("keySlots", false) as Array;
                    var n = count >= 0 ? Math.Min(count, valueSlots.Length) : valueSlots.Length;
                    var values = new List<IManagedObjectInstance>();
                    keys = new List<int>();
                    for (var i = 0; i < n; i++)
                    {
                        values.Add(valueSlots.GetValue(i) as IManagedObjectInstance);
                        keys.Add(keySlots != null && i < keySlots.Length ? ToInt(keySlots.GetValue(i), 0) : 0);
                    }
                    return values;
                }
                if (map.GetValue<object>("_entries", false) is Array entries)
                {
                    var n = count >= 0 ? Math.Min(count, entries.Length) : entries.Length;
                    var values = new List<IManagedObjectInstance>();
                    keys = new List<int>();
                    for (var i = 0; i < n; i++)
                    {
                        var entry = entries.GetValue(i) as IManagedObjectInstance;
                        values.Add(entry?.GetValue<object>("value", false) as IManagedObjectInstance);
                        keys.Add(entry != null ? ToInt(entry.GetValue<object>("key", false), 0) : 0);
                    }
                    return values;
                }
            }
            catch (Exception)
            {
                // nem szótár, vagy közben megváltozott
            }
            return null;
        }

        private static IManagedObjectInstance Obj(IManagedObjectInstance instance, params string[] names)
        {
            foreach (var name in names)
            {
                try
                {
                    if (instance.GetValue<object>(name, false) is IManagedObjectInstance value)
                        return value;
                }
                catch (Exception)
                {
                    // a következő névvel próbáljuk
                }
            }
            return null;
        }

        /// <summary>Egész szám mező az első létező néven; ha egyik sincs meg, a <paramref name="missing"/> érték.</summary>
        private static int Int(IManagedObjectInstance instance, int missing, params string[] names)
        {
            foreach (var name in names)
            {
                try
                {
                    var value = instance.GetValue<object>(name, false);
                    if (value != null)
                        return ToInt(value, missing);
                }
                catch (Exception)
                {
                    // a következő névvel próbáljuk
                }
            }
            return missing;
        }

        private static int ToInt(object value, int fallback)
        {
            try
            {
                return value == null ? fallback : Convert.ToInt32(value);
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static string FieldNames(IManagedObjectInstance instance)
        {
            try
            {
                return string.Join(", ", instance.TypeDefinition.Fields.Select(f => f.Name).Take(60));
            }
            catch (Exception ex)
            {
                return "(nem olvasható: " + ex.Message + ")";
            }
        }
    }
}
