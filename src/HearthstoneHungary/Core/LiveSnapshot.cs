using System;
using System.Collections.Generic;
using System.Linq;

namespace HearthstoneHungary.Core
{
    /// <summary>Egy formátum rangja: 1 = Bronz 10 … 50 = Gyémánt 1, 51 = Legenda.</summary>
    internal sealed class RankValue
    {
        public int Rank;

        /// <summary>Legenda helyezés (0, ha nincs).</summary>
        public int Legend;

        /// <summary>A szezon legjobb rangja (0, ha nem ismert).</summary>
        public int Best;

        /// <summary>A játék szezonazonosítója (0, ha nem ismert).</summary>
        public int Season;
    }

    /// <summary>A rangok és a Battlegrounds rating egy pillanatban, a játék memóriájából (lásd GameReader.ReadLive).</summary>
    internal sealed class LiveSnapshot
    {
        public DateTime TakenUtc;

        /// <summary>Formátumonként ("standard", "wild", "classic", "twist").</summary>
        public readonly Dictionary<string, RankValue> Ranks = new Dictionary<string, RankValue>();

        public int? BgRating;

        public int? BgDuosRating;

        /// <summary>A rangok a meccseken kívül is olvasható helyről jöttek-e (különben csak a meccs eleji állapot ismert, a meccs utáni nem).</summary>
        public bool RanksAreLive;

        public bool IsEmpty => Ranks.Count == 0 && BgRating == null && BgDuosRating == null;

        /// <summary>A tartalom egy sorban: ebből látszik, változott-e a legutóbbi feltöltés óta.</summary>
        public string Key => string.Join("|", Ranks.OrderBy(r => r.Key, StringComparer.Ordinal)
            .Select(r => $"{r.Key}:{r.Value.Rank}:{r.Value.Legend}:{r.Value.Best}:{r.Value.Season}")) + $"|bg:{BgRating}|duo:{BgDuosRating}";
    }
}
