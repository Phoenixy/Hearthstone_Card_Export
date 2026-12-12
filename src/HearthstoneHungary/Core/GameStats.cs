using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace HearthstoneHungary.Core
{
    /// <summary>Egy sor a Statisztika fül tábláiban: egy pakli vagy egy ellenfél kaszt mérlege; Battlegroundsban egy hős vagy egy helyezés.</summary>
    public sealed class StatsRow
    {
        public string Name { get; set; }

        /// <summary>Második, halvány sor (pl. kaszt és formátum); üres is lehet.</summary>
        public string Sub { get; set; }

        public Visibility SubVisibility => string.IsNullOrEmpty(Sub) ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>A kaszt színe (pötty a név előtt).</summary>
        public Brush Dot { get; set; }

        public int Games { get; set; }

        public int Wins { get; set; }

        public int Losses { get; set; }

        /// <summary>A második és a harmadik szám oszlop szövege (győzelem és vereség; Battlegroundsban első helyek és átlagos helyezés).</summary>
        public string Col2 { get; set; }

        public string Col3 { get; set; }

        /// <summary>A harmadik oszlop nem vereség (nem piros).</summary>
        public bool Col3Neutral { get; set; }

        /// <summary>A kis sáv nem győzelem / vereség arány, hanem részesedés (kék, halvány háttéren).</summary>
        public bool BarNeutral { get; set; }

        /// <summary>Pl. "58%"; ha nincs eldőlt meccs, "–".</summary>
        public string RateText { get; set; }

        /// <summary>"good" (50% fölött), "bad" (50% alatt) vagy "none": ez adja a szám színét.</summary>
        public string RateKind { get; set; }

        /// <summary>A kis arány sáv két része.</summary>
        public GridLength WinStar { get; set; }

        public GridLength LossStar { get; set; }

        public Visibility BarVisibility { get; set; }
    }

    /// <summary>Egy meccs a Statisztika fül „Meccsek” listájában.</summary>
    public sealed class MatchRow
    {
        /// <summary>"GY", "V" vagy "D"; Battlegroundsban a helyezés ("3.").</summary>
        public string ResultText { get; set; }

        /// <summary>"win", "loss" vagy "tie"; Battlegroundsban "place" (a szín a <see cref="PillBrush"/>).</summary>
        public string ResultKind { get; set; }

        public Brush PillBrush { get; set; }

        /// <summary>Az ellenfél része a sorban (Battlegroundsban nincs).</summary>
        public Visibility OpponentVisibility { get; set; } = Visibility.Visible;

        public string When { get; set; }

        public string PlayerClass { get; set; }

        public Brush PlayerDot { get; set; }

        public string OpponentClass { get; set; }

        public Brush OpponentDot { get; set; }

        /// <summary>Pakli, mód, a meccs hossza.</summary>
        public string Detail { get; set; }
    }

    /// <summary>Kis címke az összesítés alatt, pl. „Kezdőként 58%”.</summary>
    public sealed class StatChip
    {
        public string Label { get; set; }

        public string Value { get; set; }

        /// <summary>"good", "bad" vagy "none".</summary>
        public string Kind { get; set; }

        /// <summary>Bővebb magyarázat (az egér alatt jelenik meg).</summary>
        public string Tip { get; set; }
    }

    /// <summary>A Statisztika fül minden adata a kiválasztott meccsekből.</summary>
    internal sealed class StatsSummary
    {
        /// <summary>Battlegrounds nézet: a csempék és a táblázatok mást mutatnak (helyezések, hősök).</summary>
        public bool Battlegrounds;

        /// <summary>A csempék és a táblázat feliratai.</summary>
        public string WinsLabel = "GYŐZELEM";
        public string LossesLabel = "VERESÉG";
        public string RateLabel = "NYERÉSI ARÁNY";
        public string FirstTab = "Paklik";
        public string SecondTab = "Ellenfelek";
        public string FirstHeader = "PAKLI";
        public string SecondHeader = "ELLENFÉL";
        public string Col2Header = "GY";
        public string Col3Header = "V";
        public string RateHeader = "ARÁNY";

        /// <summary>A második tábla fejlécében a 2. és 3. oszlop (a helyezések táblájában üres).</summary>
        public string SecondCol2Header = "GY";
        public string SecondCol3Header = "V";
        public string SecondRateHeader = "ARÁNY";

        /// <summary>A 2. és 3. csempe szövege (győzelmek és vereségek száma; Battlegroundsban első helyek és átlagos helyezés).</summary>
        public string WinsText;
        public string LossesText;

        public int Games;
        public int Wins;
        public int Losses;
        public string RateText;
        public string RateKind;
        public List<StatChip> Chips = new List<StatChip>();
        public List<StatsRow> Decks = new List<StatsRow>();
        public List<StatsRow> Opponents = new List<StatsRow>();
        public List<MatchRow> Matches = new List<MatchRow>();
    }

    /// <summary>A rögzített meccsek összesítése a Statisztika fülhöz: szűrés (mód, időszak), paklik, ellenfelek, legutóbbi meccsek.</summary>
    internal static class GameStats
    {
        /// <summary>A szűrő első eleme: minden Ranked, Casual és aréna meccs együtt (a Battlegrounds külön nézet).</summary>
        public const string AllModes = "Hearthstone és Aréna";

        /// <summary>A helyezések színei a zöldtől (1.) a pirosig (8.), mint a weboldal Battlegrounds statisztikájában.</summary>
        private static readonly Brush[] PlaceBrushes =
        {
            Frozen("#2E9E4F"), Frozen("#55AE5B"), Frozen("#84BC5E"), Frozen("#B3C55C"), Frozen("#E2B450"), Frozen("#E3954B"), Frozen("#DB6C47"), Frozen("#D0473E"),
        };

        public static readonly string[] Periods = { "Teljes időszak", "Ma", "Utolsó 7 nap", "Ez a hónap", "Előző hónap" };

        private const int MaxMatches = 100;

        // A hearthstonehungary.hu kaszt színei (default.php, class_colors).
        private static readonly Dictionary<string, Brush> ClassBrushes = new Dictionary<string, Brush>
        {
            ["Death Knight"] = Frozen("#C41F3B"), ["Demon Hunter"] = Frozen("#A330C9"), ["Druid"] = Frozen("#FF7D0A"),
            ["Hunter"] = Frozen("#ABD473"), ["Mage"] = Frozen("#69CCF0"), ["Paladin"] = Frozen("#F58CBA"),
            ["Priest"] = Frozen("#C0C0C0"), ["Rogue"] = Frozen("#CABF24"), ["Shaman"] = Frozen("#2459FF"),
            ["Warlock"] = Frozen("#9482CA"), ["Warrior"] = Frozen("#C79C6E"),
        };

        private static readonly Brush UnknownBrush = Frozen("#808696");

        /// <summary>
        /// A módok a szűrőhöz: elöl a „Hearthstone és Aréna” (ha van nem Battlegrounds meccs), utána a játszott módok (a legtöbbet játszott elöl).
        /// A Battlegrounds külön nézet (ott helyezés van, nem győzelem és vereség), ezért az összesítésben nincs benne.
        /// </summary>
        public static List<string> Modes(IEnumerable<GameRecord> games)
        {
            var list = games.ToList();
            var modes = new List<string>();
            if (list.Any(g => !GameInfo.IsBattlegrounds(g.GameType)))
                modes.Add(AllModes);
            modes.AddRange(list.GroupBy(g => GameInfo.ModeName(g.GameType, g.FormatType))
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCulture).Select(g => g.Key));
            return modes;
        }

        public static bool IsBattlegroundsMode(string mode) => mode == GameInfo.BattlegroundsName || mode == GameInfo.DuosName;

        /// <summary>A meccsek szűrése módra és időszakra (a <see cref="Periods"/> sorszáma; a napok a gép helyi ideje szerint).</summary>
        public static List<GameRecord> Filter(IEnumerable<GameRecord> games, string mode, int period, DateTime nowLocal)
        {
            var today = nowLocal.Date;
            var monthStart = new DateTime(today.Year, today.Month, 1);
            DateTime from = DateTime.MinValue, to = DateTime.MaxValue;
            switch (period)
            {
                case 1: from = today; break;
                case 2: from = today.AddDays(-6); break;
                case 3: from = monthStart; break;
                case 4: from = monthStart.AddMonths(-1); to = monthStart; break;
            }
            return games.Where(g =>
            {
                if (string.IsNullOrEmpty(mode) || mode == AllModes ? GameInfo.IsBattlegrounds(g.GameType) : GameInfo.ModeName(g.GameType, g.FormatType) != mode)
                    return false;
                var local = g.StartedUtc.ToLocalTime();
                return local >= from && local < to;
            }).OrderByDescending(g => g.StartedUtc).ToList();
        }

        /// <param name="games">A szűrt meccsek, a legújabb elöl.</param>
        /// <param name="rank">Ha egy rangsorolt formátum van kiválasztva: a legutóbb kiolvasott rang (lehet null).</param>
        public static StatsSummary Compute(List<GameRecord> games, RankValue rank = null)
        {
            var summary = new StatsSummary
            {
                Games = games.Count,
                Wins = games.Count(g => g.Result == "win"),
                Losses = games.Count(g => g.Result == "loss"),
            };
            summary.WinsText = summary.Wins.ToString();
            summary.LossesText = summary.Losses.ToString();
            summary.RateText = RateText(summary.Wins, summary.Losses);
            summary.RateKind = RateKind(summary.Wins, summary.Losses);

            // Rang: a játékból most kiolvasott, annak híján a legutóbbi meccsnél rögzített (csak ha a szűrés egyetlen rangsorolt formátum).
            var ranked = games.Count > 0 && games.All(g => g.GameType == "GT_RANKED" && g.FormatType == games[0].FormatType);
            if (ranked)
            {
                var last = games.FirstOrDefault(g => g.RankAfter != null || g.RankBefore != null);
                var name = rank != null ? GameInfo.RankName(rank.Rank, rank.Legend)
                    : last == null ? ""
                    : last.RankAfter != null ? GameInfo.RankName(last.RankAfter, last.LegendAfter) : GameInfo.RankName(last.RankBefore, last.LegendBefore);
                if (name.Length > 0)
                    summary.Chips.Add(new StatChip { Label = "Rang", Value = name, Kind = "none", Tip = "A jelenlegi rangod ebben a formátumban" });
                if (rank != null && rank.Best > rank.Rank)
                    summary.Chips.Add(new StatChip { Label = "Szezon csúcs", Value = GameInfo.RankName(rank.Best, null), Kind = "none", Tip = "A legjobb rangod ebben a szezonban" });
            }

            AddOrderChip(summary.Chips, "Kezdőként", games.Where(g => g.First == true));
            AddOrderChip(summary.Chips, "Érmével", games.Where(g => g.First == false));
            var timed = games.Where(g => g.Duration > 0).ToList();
            if (timed.Count > 0)
                summary.Chips.Add(new StatChip
                {
                    Label = "Meccshossz",
                    Value = DurationText((int)Math.Round(timed.Average(g => g.Duration))),
                    Kind = "none",
                    Tip = "Egy meccs átlagos hossza (perc:másodperc)",
                });
            var streak = games.TakeWhile(g => g.Result == games[0].Result).Count();
            if (streak >= 2 && (games[0].Result == "win" || games[0].Result == "loss"))
                summary.Chips.Add(new StatChip
                {
                    Label = "Sorozat",
                    Value = streak + (games[0].Result == "win" ? " győzelem" : " vereség"),
                    Kind = games[0].Result == "win" ? "good" : "bad",
                    Tip = "A legutóbbi meccsek zsinórban",
                });

            // Paklik: a játékbeli pakli azonosítója szerint (így átnevezés és lapcsere után is egy sor marad); az aréna futamok kasztonként.
            summary.Decks = games.GroupBy(DeckKey).Select(g =>
            {
                var latest = g.First();
                var playerClass = GameInfo.HeroClass(latest.PlayerHero);
                var arena = GameInfo.IsArena(latest.GameType);
                var name = arena ? ClassName(playerClass) : string.IsNullOrEmpty(latest.DeckName) ? "Ismeretlen pakli" : latest.DeckName;
                var sub = arena ? GameInfo.ModeName(latest.GameType, latest.FormatType) : ClassName(playerClass) + FormatSuffix(latest.FormatType);
                return Row(name, sub, playerClass, g);
            }).OrderByDescending(r => r.Games).ThenBy(r => r.Name, StringComparer.CurrentCulture).ToList();

            summary.Opponents = games.GroupBy(g => GameInfo.HeroClass(g.OpponentHero))
                .Select(g => Row(ClassName(g.Key), null, g.Key, g))
                .OrderByDescending(r => r.Games).ThenBy(r => r.Name, StringComparer.CurrentCulture).ToList();

            summary.Matches = games.Take(MaxMatches).Select(g =>
            {
                var playerClass = GameInfo.HeroClass(g.PlayerHero);
                var opponentClass = GameInfo.HeroClass(g.OpponentHero);
                var detail = new List<string>();
                if (!GameInfo.IsArena(g.GameType) && !string.IsNullOrEmpty(g.DeckName))
                    detail.Add(g.DeckName);
                detail.Add(GameInfo.ModeName(g.GameType, g.FormatType));
                var rankText = RankChange(g);
                if (rankText.Length > 0)
                    detail.Add(rankText);
                if (g.Duration > 0)
                    detail.Add(DurationText(g.Duration));
                return new MatchRow
                {
                    ResultText = g.Result == "win" ? "GY" : g.Result == "loss" ? "V" : "D",
                    ResultKind = g.Result == "win" ? "win" : g.Result == "loss" ? "loss" : "tie",
                    When = g.StartedUtc.ToLocalTime().ToString("MM.dd. HH:mm"),
                    PlayerClass = ClassName(playerClass),
                    PlayerDot = ClassBrush(playerClass),
                    OpponentClass = ClassName(opponentClass),
                    OpponentDot = ClassBrush(opponentClass),
                    Detail = string.Join(" · ", detail),
                };
            }).ToList();
            return summary;
        }

        /// <summary>
        /// A Battlegrounds nézet: a csempéken meccsek, első helyek, átlagos helyezés és a top 4 (Duosban top 2) aránya; a táblákban a hősök,
        /// a helyezések megoszlása és a meccsek a rating változásával.
        /// </summary>
        /// <param name="games">A szűrt Battlegrounds meccsek (egy mód), a legújabb elöl.</param>
        /// <param name="rating">A játékból legutóbb kiolvasott rating ebben a módban (lehet null).</param>
        public static StatsSummary ComputeBattlegrounds(List<GameRecord> games, bool duos, BgHeroes heroes, int? rating)
        {
            var topLimit = duos ? 2 : 4;
            var places = duos ? 4 : 8;
            var top = games.Count(g => g.Placement <= topLimit);
            var summary = new StatsSummary
            {
                Battlegrounds = true,
                WinsLabel = "1. HELY",
                LossesLabel = "ÁTLAGOS HELY",
                RateLabel = "TOP " + topLimit,
                FirstTab = "Hősök",
                SecondTab = "Helyezések",
                FirstHeader = "HŐS",
                SecondHeader = "HELYEZÉS",
                Col2Header = "1.",
                Col3Header = "ÁTLAG",
                RateHeader = "TOP " + topLimit,
                SecondCol2Header = "",
                SecondCol3Header = "",
                Games = games.Count,
                Wins = top,
                Losses = games.Count - top,
            };
            summary.WinsText = games.Count(g => g.Placement == 1).ToString();
            summary.LossesText = games.Count > 0 ? AverageText(games.Average(g => g.Placement)) : "–";
            summary.RateText = RateText(summary.Wins, summary.Losses);
            summary.RateKind = RateKind(summary.Wins, summary.Losses);

            // Rating: a játékból most kiolvasott, annak híján a legutóbbi meccs utáni; a változás a szűrt meccsek összege.
            var lastRated = games.FirstOrDefault(g => g.RatingAfter != null);
            var current = rating ?? lastRated?.RatingAfter;
            if (current != null)
                summary.Chips.Add(new StatChip { Label = "Rating", Value = NumberText(current.Value), Kind = "none", Tip = "A jelenlegi ratinged ebben a módban" });
            var changes = games.Where(g => g.RatingBefore != null && g.RatingAfter != null).Select(g => g.RatingAfter.Value - g.RatingBefore.Value).ToList();
            if (changes.Count > 0)
            {
                var sum = changes.Sum();
                summary.Chips.Add(new StatChip
                {
                    Label = "Változás",
                    Value = DeltaText(sum),
                    Kind = sum > 0 ? "good" : sum < 0 ? "bad" : "none",
                    Tip = $"A rating változása összesen ({changes.Count} meccs alapján)",
                });
            }
            var peak = games.Where(g => g.RatingAfter != null).Select(g => g.RatingAfter.Value)
                .Concat(games.Where(g => g.RatingBefore != null).Select(g => g.RatingBefore.Value)).DefaultIfEmpty(0).Max();
            if (peak > 0 && peak != current)
                summary.Chips.Add(new StatChip { Label = "Csúcs", Value = NumberText(peak), Kind = "none", Tip = "A legmagasabb ratinged a szűrt meccseken" });
            var timed = games.Where(g => g.Duration > 0).ToList();
            if (timed.Count > 0)
                summary.Chips.Add(new StatChip
                {
                    Label = "Meccshossz",
                    Value = DurationText((int)Math.Round(timed.Average(g => g.Duration))),
                    Kind = "none",
                    Tip = "Egy meccs átlagos hossza (perc:másodperc)",
                });

            // Hősök: egy hős minden megjelenése egy sor; a pötty az átlagos helyezés színe.
            summary.Decks = games.GroupBy(g => heroes?.BaseId(g.PlayerHero) ?? g.PlayerHero ?? "").Select(g =>
            {
                var list = g.ToList();
                var latest = list[0];
                var heroTop = list.Count(x => x.Placement <= topLimit);
                var average = list.Average(x => x.Placement);
                var parts = BarParts(heroTop, list.Count - heroTop);
                return new StatsRow
                {
                    Name = heroes != null ? heroes.Name(latest.PlayerHero, latest.HeroName) : string.IsNullOrEmpty(latest.HeroName) ? "Ismeretlen hős" : latest.HeroName,
                    Dot = PlaceBrush((int)Math.Round(average * (duos ? 2 : 1))),
                    Games = list.Count,
                    Col2 = list.Count(x => x.Placement == 1).ToString(),
                    Col3 = AverageText(average),
                    Col3Neutral = true,
                    RateText = RateText(heroTop, list.Count - heroTop),
                    RateKind = RateKind(heroTop, list.Count - heroTop),
                    WinStar = parts.Item1,
                    LossStar = parts.Item2,
                    BarVisibility = Visibility.Visible,
                };
            }).OrderByDescending(r => r.Games).ThenBy(r => r.Name, StringComparer.CurrentCulture).ToList();

            // Helyezések: hány meccs végződött az egyes helyeken, és ez a meccsek hány százaléka.
            summary.Opponents = Enumerable.Range(1, places).Select(place =>
            {
                var count = games.Count(g => g.Placement == place);
                return new StatsRow
                {
                    Name = place + ". hely",
                    Dot = PlaceBrush(duos ? place * 2 - 1 : place),
                    Games = count,
                    Col2 = "",
                    Col3 = "",
                    Col3Neutral = true,
                    BarNeutral = true,
                    RateText = games.Count > 0 ? Math.Round(100.0 * count / games.Count) + "%" : "–",
                    RateKind = "none",
                    WinStar = new GridLength(count, GridUnitType.Star),
                    LossStar = new GridLength(Math.Max(0, games.Count - count), GridUnitType.Star),
                    BarVisibility = games.Count > 0 ? Visibility.Visible : Visibility.Hidden,
                };
            }).ToList();

            summary.Matches = games.Take(MaxMatches).Select(g =>
            {
                var detail = new List<string> { GameInfo.ModeName(g.GameType, g.FormatType) };
                if (g.RatingBefore != null && g.RatingAfter != null)
                    detail.Add($"{NumberText(g.RatingBefore.Value)} → {NumberText(g.RatingAfter.Value)} ({DeltaText(g.RatingAfter.Value - g.RatingBefore.Value)})");
                else if (g.RatingAfter != null || g.RatingBefore != null)
                    detail.Add("rating: " + NumberText((g.RatingAfter ?? g.RatingBefore).Value));
                if (g.Duration > 0)
                    detail.Add(DurationText(g.Duration));
                return new MatchRow
                {
                    ResultText = g.Placement + ".",
                    ResultKind = "place",
                    PillBrush = PlaceBrush(duos ? g.Placement * 2 - 1 : g.Placement),
                    When = g.StartedUtc.ToLocalTime().ToString("MM.dd. HH:mm"),
                    PlayerClass = heroes != null ? heroes.Name(g.PlayerHero, g.HeroName) : string.IsNullOrEmpty(g.HeroName) ? "Ismeretlen hős" : g.HeroName,
                    PlayerDot = Brushes.Transparent,
                    OpponentVisibility = Visibility.Collapsed,
                    Detail = string.Join(" · ", detail),
                };
            }).ToList();
            return summary;
        }

        /// <summary>A rangsorolt meccs rangja: "Arany 5 → Arany 4", ha változott; különben a rang; "" ha nem ismert.</summary>
        private static string RankChange(GameRecord g)
        {
            if (g.GameType != "GT_RANKED")
                return "";
            var before = GameInfo.RankName(g.RankBefore, g.LegendBefore);
            var after = GameInfo.RankName(g.RankAfter, g.LegendAfter);
            if (before.Length > 0 && after.Length > 0 && before != after)
                return before + " → " + after;
            return after.Length > 0 ? after : before;
        }

        private static Brush PlaceBrush(int place) => PlaceBrushes[Math.Min(PlaceBrushes.Length, Math.Max(1, place)) - 1];

        private static string AverageText(double value) => value.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("hu-HU"));

        private static string NumberText(int value) => value.ToString("#,0", System.Globalization.CultureInfo.GetCultureInfo("hu-HU"));

        private static string DeltaText(int value) => value > 0 ? "+" + value : value < 0 ? "−" + (-value) : "±0";

        /// <summary>A nagy arány sáv két része (csillag szélességek); ha nincs eldőlt meccs, null.</summary>
        public static Tuple<GridLength, GridLength> BarParts(int wins, int losses)
        {
            if (wins + losses == 0)
                return null;
            return Tuple.Create(new GridLength(wins, GridUnitType.Star), new GridLength(losses, GridUnitType.Star));
        }

        private static string DeckKey(GameRecord g)
        {
            if (GameInfo.IsArena(g.GameType))
                return "arena|" + GameInfo.ModeName(g.GameType, g.FormatType) + "|" + GameInfo.HeroClass(g.PlayerHero);
            return g.DeckId != 0 ? "id|" + g.DeckId : "name|" + g.DeckName + "|" + GameInfo.HeroClass(g.PlayerHero) + "|" + g.FormatType;
        }

        private static StatsRow Row(string name, string sub, string dotClass, IEnumerable<GameRecord> games)
        {
            var list = games.ToList();
            var wins = list.Count(g => g.Result == "win");
            var losses = list.Count(g => g.Result == "loss");
            var parts = BarParts(wins, losses);
            return new StatsRow
            {
                Name = name,
                Sub = sub,
                Dot = ClassBrush(dotClass),
                Games = list.Count,
                Wins = wins,
                Losses = losses,
                Col2 = wins.ToString(),
                Col3 = losses.ToString(),
                RateText = RateText(wins, losses),
                RateKind = RateKind(wins, losses),
                WinStar = parts?.Item1 ?? new GridLength(0, GridUnitType.Star),
                LossStar = parts?.Item2 ?? new GridLength(1, GridUnitType.Star),
                BarVisibility = parts == null ? Visibility.Hidden : Visibility.Visible,
            };
        }

        private static void AddOrderChip(List<StatChip> chips, string label, IEnumerable<GameRecord> games)
        {
            var list = games.ToList();
            var wins = list.Count(g => g.Result == "win");
            var losses = list.Count(g => g.Result == "loss");
            if (wins + losses == 0)
                return;
            chips.Add(new StatChip
            {
                Label = label,
                Value = RateText(wins, losses),
                Kind = RateKind(wins, losses),
                Tip = $"{label}: {wins} győzelem, {losses} vereség",
            });
        }

        private static int? Rate(int wins, int losses) => wins + losses > 0 ? (int?)Math.Round(100.0 * wins / (wins + losses)) : null;

        private static string RateText(int wins, int losses)
        {
            var rate = Rate(wins, losses);
            return rate == null ? "–" : rate + "%";
        }

        private static string RateKind(int wins, int losses)
        {
            if (wins + losses == 0 || wins == losses)
                return "none";
            return wins > losses ? "good" : "bad";
        }

        private static string DurationText(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        private static string ClassName(string heroClass) => heroClass == "?" ? "Ismeretlen" : heroClass;

        private static string FormatSuffix(string formatType)
        {
            switch (formatType)
            {
                case "FT_STANDARD": return " · Standard";
                case "FT_WILD": return " · Wild";
                case "FT_CLASSIC": return " · Classic";
                case "FT_TWIST": return " · Twist";
                default: return "";
            }
        }

        private static Brush ClassBrush(string heroClass) =>
            heroClass != null && ClassBrushes.TryGetValue(heroClass, out var brush) ? brush : UnknownBrush;

        private static Brush Frozen(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
