using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace HearthstoneHungary.Core
{
    /// <summary>
    /// Egy sor a Statisztika fül tábláiban: egy pakli, egy ellenfél kaszt vagy egy hónap mérlege; Battlegroundsban egy hős vagy egy helyezés.
    /// A sor lenyitható, ha van bontása (<see cref="Children"/>): a pakli alatt az ellenfél kasztok, az ellenfél és a hónap alatt a paklik.
    /// </summary>
    public sealed class StatsRow : INotifyPropertyChanged
    {
        private bool _expanded;

        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>A sor azonosítója: ez alapján marad lenyitva a tábla frissítése után is.</summary>
        public string Key { get; set; }

        public string Name { get; set; }

        /// <summary>Második, halvány sor (pl. kaszt és formátum); üres is lehet.</summary>
        public string Sub { get; set; }

        public Visibility SubVisibility => string.IsNullOrEmpty(Sub) ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>A kaszt színe (pötty a név előtt); null, ha a sornak nincs pöttye (hónap).</summary>
        public Brush Dot { get; set; }

        public Visibility DotVisibility => Dot == null ? Visibility.Collapsed : Visibility.Visible;

        /// <summary>A sor bontása (kattintásra nyílik le); null vagy üres, ha nincs.</summary>
        public List<StatsRow> Children { get; set; }

        public bool Expandable => Children != null && Children.Count > 0;

        public bool Expanded
        {
            get => _expanded;
            set
            {
                if (_expanded == value)
                    return;
                _expanded = value;
                foreach (var name in new[] { nameof(Expanded), nameof(ChildrenVisibility), nameof(ChevronAngle) })
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
            }
        }

        public Visibility ChildrenVisibility => Expandable && _expanded ? Visibility.Visible : Visibility.Collapsed;

        /// <summary>A kis nyíl a név után: jobbra mutat, lenyitva lefelé.</summary>
        public Visibility ChevronVisibility => Expandable ? Visibility.Visible : Visibility.Collapsed;

        public double ChevronAngle => _expanded ? 90 : 0;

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
        public string ChartTab = "Rang";
        public string FirstHeader = "PAKLI";
        public string SecondHeader = "ELLENFÉL";
        public string MonthsHeader = "HÓNAP";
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

        /// <summary>Havi összesítés, a legújabb hónap elöl (a fejléce az első tábláé).</summary>
        public List<StatsRow> Months = new List<StatsRow>();

        /// <summary>A rang (Battlegroundsban a rating) alakulása; null, ha a szűrt meccsek között nincs hozzá adat.</summary>
        public ChartData Chart;
    }

    /// <summary>A rögzített meccsek összesítése a Statisztika fülhöz: szűrés (mód, időszak), paklik, ellenfelek, legutóbbi meccsek.</summary>
    internal static class GameStats
    {
        /// <summary>A szűrő első eleme: minden Ranked, Casual és aréna meccs együtt (a Battlegrounds külön nézet).</summary>
        public const string AllModes = "Hearthstone és Aréna";

        /// <summary>Elválasztó a módok listájában a Battlegrounds módok előtt (nem választható, a legördülő listában vonalként látszik).</summary>
        public const string ModeSeparator = "—";

        /// <summary>A diagram vonalainak színe formátumonként; a Battlegrounds rating az elsőt kapja.</summary>
        private static readonly Dictionary<string, Brush> FormatBrushes = new Dictionary<string, Brush>
        {
            ["FT_STANDARD"] = Frozen("#427FED"), ["FT_WILD"] = Frozen("#E8912D"), ["FT_CLASSIC"] = Frozen("#9B6BD3"), ["FT_TWIST"] = Frozen("#2E9E4F"),
        };

        private static readonly string[] FormatOrder = { "FT_STANDARD", "FT_WILD", "FT_CLASSIC", "FT_TWIST" };

        private static readonly System.Globalization.CultureInfo Hungarian = System.Globalization.CultureInfo.GetCultureInfo("hu-HU");

        /// <summary>Ennyi segédvonal fér el a diagramon a feliratával.</summary>
        private const int MaxTicks = 7;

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
        /// A módok a szűrőhöz: elöl a „Hearthstone és Aréna” (ha van nem Battlegrounds meccs), utána a játszott módok (a legtöbbet játszott elöl),
        /// a lista alján elválasztva a Battlegrounds és a Battlegrounds Duos.
        /// A Battlegrounds külön nézet (ott helyezés van, nem győzelem és vereség), ezért az összesítésben nincs benne.
        /// </summary>
        public static List<string> Modes(IEnumerable<GameRecord> games)
        {
            var list = games.ToList();
            var modes = new List<string>();
            var other = list.Where(g => !GameInfo.IsBattlegrounds(g.GameType)).ToList();
            if (other.Count > 0)
                modes.Add(AllModes);
            modes.AddRange(other.GroupBy(g => GameInfo.ModeName(g.GameType, g.FormatType))
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCulture).Select(g => g.Key));
            var battlegrounds = new[] { GameInfo.BattlegroundsName, GameInfo.DuosName }
                .Where(name => list.Any(g => GameInfo.IsBattlegrounds(g.GameType) && GameInfo.ModeName(g.GameType, g.FormatType) == name)).ToList();
            if (modes.Count > 0 && battlegrounds.Count > 0)
                modes.Add(ModeSeparator);
            modes.AddRange(battlegrounds);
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
                    Label = "Meccs hossza",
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
            // Egy pakli lenyitva: ellenfél kasztonként a mérlege.
            summary.Decks = DeckRows(games, false);
            foreach (var row in summary.Decks)
                row.Key = "deck|" + row.Key;

            // Egy ellenfél kaszt lenyitva: paklinként a mérleg ellene.
            summary.Opponents = OpponentRows(games);
            foreach (var row in summary.Opponents)
            {
                row.Children = DeckRows(games.Where(g => GameInfo.HeroClass(g.OpponentHero) == row.Key), true);
                row.Key = "opponent|" + row.Key;
            }

            // Hónapok: a rangsorolt szezon is egy naptári hónap, ezért a sor alatt az abban a hónapban elért legjobb rang áll; lenyitva a hónap paklijai.
            summary.Months = games.GroupBy(MonthOf).OrderByDescending(g => g.Key).Select(g =>
            {
                var row = Row(MonthName(g.Key), BestRankText(g), null, g);
                row.Dot = null;
                row.Key = "month|" + g.Key.ToString("yyyy-MM");
                row.Children = DeckRows(g, true);
                return row;
            }).ToList();

            summary.Chart = RankChart(games);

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
                ChartTab = "Rating",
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
                    Label = "Meccs hossza",
                    Value = DurationText((int)Math.Round(timed.Average(g => g.Duration))),
                    Kind = "none",
                    Tip = "Egy meccs átlagos hossza (perc:másodperc)",
                });

            // Hősök: egy hős minden megjelenése egy sor; a pötty az átlagos helyezés színe.
            summary.Decks = HeroRows(games, duos, heroes);

            // Hónapok: alattuk a rating változása és a hónap csúcsa; lenyitva a hónap hősei.
            summary.Months = games.GroupBy(MonthOf).OrderByDescending(g => g.Key).Select(g =>
            {
                var row = PlacementRow(MonthName(g.Key), g.ToList(), duos);
                row.Dot = null;
                row.Sub = RatingText(g);
                row.Key = "month|" + g.Key.ToString("yyyy-MM");
                row.Children = HeroRows(g, duos, heroes);
                return row;
            }).ToList();

            summary.Chart = RatingChart(games);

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

        /// <summary>Paklik a meccsekből, a legtöbbet játszott elöl. A bontásban (<paramref name="child"/>) egysorosak, és nincs további bontásuk.</summary>
        private static List<StatsRow> DeckRows(IEnumerable<GameRecord> games, bool child)
        {
            return games.GroupBy(DeckKey).Select(g =>
            {
                var latest = g.First();
                var playerClass = GameInfo.HeroClass(latest.PlayerHero);
                var arena = GameInfo.IsArena(latest.GameType);
                var mode = GameInfo.ModeName(latest.GameType, latest.FormatType);
                var deck = string.IsNullOrEmpty(latest.DeckName) ? "Ismeretlen pakli" : latest.DeckName;
                var name = !arena ? deck : child ? mode + " · " + ClassName(playerClass) : ClassName(playerClass);
                var sub = child ? null : arena ? mode : ClassName(playerClass) + FormatSuffix(latest.FormatType);
                var row = Row(name, sub, playerClass, g);
                row.Key = g.Key;
                if (!child)
                    row.Children = OpponentRows(g);
                return row;
            }).OrderByDescending(r => r.Games).ThenBy(r => r.Name, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Ellenfél kasztok a meccsekből, a leggyakoribb elöl; a sor kulcsa a kaszt.</summary>
        private static List<StatsRow> OpponentRows(IEnumerable<GameRecord> games)
        {
            return games.GroupBy(g => GameInfo.HeroClass(g.OpponentHero)).Select(g =>
            {
                var row = Row(ClassName(g.Key), null, g.Key, g);
                row.Key = g.Key;
                return row;
            }).OrderByDescending(r => r.Games).ThenBy(r => r.Name, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Battlegrounds hősök a meccsekből (egy hős minden megjelenése egy sor), a legtöbbet játszott elöl.</summary>
        private static List<StatsRow> HeroRows(IEnumerable<GameRecord> games, bool duos, BgHeroes heroes)
        {
            return games.GroupBy(g => heroes?.BaseId(g.PlayerHero) ?? g.PlayerHero ?? "").Select(g =>
            {
                var list = g.ToList();
                var latest = list[0];
                var name = heroes != null ? heroes.Name(latest.PlayerHero, latest.HeroName) : string.IsNullOrEmpty(latest.HeroName) ? "Ismeretlen hős" : latest.HeroName;
                return PlacementRow(name, list, duos);
            }).OrderByDescending(r => r.Games).ThenBy(r => r.Name, StringComparer.CurrentCulture).ToList();
        }

        /// <summary>Battlegrounds sor: meccsek, első helyek, átlagos helyezés és a top 4 (Duosban top 2) aránya; a pötty az átlagos helyezés színe.</summary>
        private static StatsRow PlacementRow(string name, List<GameRecord> games, bool duos)
        {
            var topLimit = duos ? 2 : 4;
            var top = games.Count(g => g.Placement <= topLimit);
            var average = games.Average(g => g.Placement);
            var parts = BarParts(top, games.Count - top);
            return new StatsRow
            {
                Name = name,
                Dot = PlaceBrush((int)Math.Round(average * (duos ? 2 : 1))),
                Games = games.Count,
                Col2 = games.Count(g => g.Placement == 1).ToString(),
                Col3 = AverageText(average),
                Col3Neutral = true,
                RateText = RateText(top, games.Count - top),
                RateKind = RateKind(top, games.Count - top),
                WinStar = parts.Item1,
                LossStar = parts.Item2,
                BarVisibility = Visibility.Visible,
            };
        }

        /// <summary>A meccs hónapja (a gép helyi ideje szerint).</summary>
        private static DateTime MonthOf(GameRecord g)
        {
            var local = g.StartedUtc.ToLocalTime();
            return new DateTime(local.Year, local.Month, 1);
        }

        private static string MonthName(DateTime month) => month.ToString("yyyy. MMMM", Hungarian);

        private static string When(GameRecord g) => g.StartedUtc.ToLocalTime().ToString("MM.dd. HH:mm");

        private static string Day(GameRecord g) => g.StartedUtc.ToLocalTime().ToString("MM.dd.");

        /// <summary>Érvényes rang (1 = Bronz 10 … 51 = Legenda), különben null.</summary>
        private static int? ValidRank(int? rank) => rank >= 1 && rank <= 51 ? rank : null;

        /// <summary>
        /// A meccseken elért legjobb rang: "Legjobb rang: Arany 5"; ha több formátumban is volt rangsorolt meccs, formátumonként
        /// ("Standard: Arany 5 · Wild: Ezüst 3"). Null, ha nincs rang adat.
        /// </summary>
        private static string BestRankText(IEnumerable<GameRecord> games)
        {
            var parts = new List<Tuple<string, string>>();
            foreach (var format in games.Where(g => g.GameType == "GT_RANKED").GroupBy(g => g.FormatType ?? "").OrderBy(g => FormatIndex(g.Key)))
            {
                var best = 0;
                int? legend = null;
                foreach (var game in format)
                {
                    foreach (var value in new[] { Tuple.Create(game.RankBefore, game.LegendBefore), Tuple.Create(game.RankAfter, game.LegendAfter) })
                    {
                        var rank = ValidRank(value.Item1) ?? 0;
                        var position = rank == 51 && value.Item2 > 0 ? value.Item2 : null;
                        if (rank > best)
                        {
                            best = rank;
                            legend = position;
                        }
                        else if (rank == best && position != null && (legend == null || position < legend))
                        {
                            legend = position;
                        }
                    }
                }
                if (best > 0)
                    parts.Add(Tuple.Create(FormatName(format.Key), GameInfo.RankName(best, legend)));
            }
            if (parts.Count == 0)
                return null;
            return parts.Count == 1 ? "Legjobb rang: " + parts[0].Item2 : string.Join(" · ", parts.Select(p => p.Item1 + ": " + p.Item2));
        }

        /// <summary>A Battlegrounds rating a meccseken: a változás összesen és a legmagasabb érték ("Rating +360 · csúcs 6 600"); null, ha nincs adat.</summary>
        private static string RatingText(IEnumerable<GameRecord> games)
        {
            var list = games.ToList();
            var changes = list.Where(g => g.RatingBefore != null && g.RatingAfter != null).Select(g => g.RatingAfter.Value - g.RatingBefore.Value).ToList();
            var values = list.Where(g => g.RatingAfter != null).Select(g => g.RatingAfter.Value)
                .Concat(list.Where(g => g.RatingBefore != null).Select(g => g.RatingBefore.Value)).ToList();
            if (values.Count == 0)
                return null;
            var peak = "csúcs " + NumberText(values.Max());
            return changes.Count > 0 ? "Rating " + DeltaText(changes.Sum()) + " · " + peak : "Rating " + peak;
        }

        /// <summary>
        /// A rang alakulása a rangsorolt meccseken, formátumonként egy vonal. Minden meccs egy lépés a vízszintes tengelyen (a meccs utáni ranggal),
        /// a vonal a formátum első meccse előtti rangról indul. Null, ha egy meccsnél sincs rang.
        /// </summary>
        /// <param name="games">A szűrt meccsek, a legújabb elöl.</param>
        private static ChartData RankChart(List<GameRecord> games)
        {
            var ranked = games.Where(g => g.GameType == "GT_RANKED" && (ValidRank(g.RankAfter) ?? ValidRank(g.RankBefore)) != null).Reverse().ToList();
            if (ranked.Count == 0)
                return null;
            var data = new ChartData { Slots = ranked.Count + 1, Caption = ranked.Count + " rangsorolt meccs" };
            var series = new Dictionary<string, ChartSeries>();
            for (var i = 0; i < ranked.Count; i++)
            {
                var game = ranked[i];
                var format = game.FormatType ?? "";
                if (!series.TryGetValue(format, out var line))
                {
                    line = new ChartSeries { Name = FormatName(format), Brush = FormatBrushes.TryGetValue(format, out var brush) ? brush : UnknownBrush };
                    series.Add(format, line);
                    if (ValidRank(game.RankBefore) != null)
                        line.Points.Add(new ChartPoint
                        {
                            Slot = i,
                            Value = game.RankBefore.Value,
                            Tip = When(game) + " · a meccs előtt: " + GameInfo.RankName(game.RankBefore, game.LegendBefore),
                        });
                }
                line.Points.Add(new ChartPoint
                {
                    Slot = i + 1,
                    Value = (ValidRank(game.RankAfter) ?? ValidRank(game.RankBefore)).Value,
                    Tip = When(game) + " · " + GameInfo.ResultName(game.Result) + " · " + RankChange(game),
                });
            }
            data.Series.AddRange(series.OrderBy(s => FormatIndex(s.Key)).Select(s => s.Value));
            SetDayLabels(data, ranked);

            var values = data.Series.SelectMany(s => s.Points).Select(p => p.Value).ToList();
            data.Min = values.Min() - 1;
            data.Max = values.Max() + 1;
            // A segédvonalak a rangok lépcsőin állnak (minden rang, minden második, minden ötödik vagy a ligák alja), hogy olvasható maradjon.
            foreach (var step in new[] { 1, 2, 5, 10 })
            {
                var ticks = Enumerable.Range(1, 51).Where(v => v >= data.Min && v <= data.Max && (v - 1) % step == 0).ToList();
                if (ticks.Count > MaxTicks && step < 10)
                    continue;
                data.Ticks.AddRange(ticks.Select(v => new ChartTick { Value = v, Label = GameInfo.RankName(v, null) }));
                break;
            }
            return data;
        }

        /// <summary>A Battlegrounds rating alakulása meccsről meccsre. Null, ha egy meccsnél sincs rating.</summary>
        /// <param name="games">A szűrt Battlegrounds meccsek (egy mód), a legújabb elöl.</param>
        private static ChartData RatingChart(List<GameRecord> games)
        {
            var rated = games.Where(g => g.RatingAfter != null || g.RatingBefore != null).Reverse().ToList();
            if (rated.Count == 0)
                return null;
            var data = new ChartData { Slots = rated.Count + 1, Caption = rated.Count + " meccs" };
            var line = new ChartSeries { Name = "Rating", Brush = FormatBrushes["FT_STANDARD"] };
            data.Series.Add(line);
            if (rated[0].RatingBefore != null)
                line.Points.Add(new ChartPoint { Slot = 0, Value = rated[0].RatingBefore.Value, Tip = When(rated[0]) + " · a meccs előtt: " + NumberText(rated[0].RatingBefore.Value) });
            for (var i = 0; i < rated.Count; i++)
            {
                var game = rated[i];
                var after = game.RatingAfter ?? game.RatingBefore.Value;
                var change = game.RatingBefore != null && game.RatingAfter != null
                    ? $"{NumberText(game.RatingBefore.Value)} → {NumberText(after)} ({DeltaText(after - game.RatingBefore.Value)})"
                    : NumberText(after);
                line.Points.Add(new ChartPoint { Slot = i + 1, Value = after, Tip = $"{When(game)} · {game.Placement}. hely · {change}" });
            }
            SetDayLabels(data, rated);

            var min = line.Points.Min(p => p.Value);
            var max = line.Points.Max(p => p.Value);
            var pad = Math.Max(10, (max - min) * 0.08);
            data.Min = Math.Max(0, min - pad);
            data.Max = max + pad;
            // Kerek lépésköz (1, 2, 5 × 10 hatványa), hogy legfeljebb MaxTicks segédvonal legyen
            var raw = (data.Max - data.Min) / (MaxTicks - 1);
            var power = Math.Pow(10, Math.Floor(Math.Log10(raw)));
            var step = new[] { 1.0, 2, 5, 10 }.Select(m => m * power).First(s => s >= raw);
            for (var value = Math.Ceiling(data.Min / step) * step; value <= data.Max; value += step)
                data.Ticks.Add(new ChartTick { Value = value, Label = NumberText((int)Math.Round(value)) });
            return data;
        }

        /// <summary>A diagram vízszintes tengelyének két vége: az első és az utolsó meccs napja (ha ugyanaz a nap, csak egyszer).</summary>
        private static void SetDayLabels(ChartData data, List<GameRecord> oldestFirst)
        {
            data.FromLabel = Day(oldestFirst[0]);
            var last = Day(oldestFirst[oldestFirst.Count - 1]);
            data.ToLabel = last == data.FromLabel ? null : last;
        }

        private static int FormatIndex(string formatType)
        {
            var index = Array.IndexOf(FormatOrder, formatType);
            return index < 0 ? FormatOrder.Length : index;
        }

        private static string FormatName(string formatType)
        {
            switch (formatType)
            {
                case "FT_STANDARD": return "Standard";
                case "FT_WILD": return "Wild";
                case "FT_CLASSIC": return "Classic";
                case "FT_TWIST": return "Twist";
                default: return "Egyéb";
            }
        }

        private static Brush PlaceBrush(int place) => PlaceBrushes[Math.Min(PlaceBrushes.Length, Math.Max(1, place)) - 1];

        /// <summary>Átlagos helyezés egy tizedesre; kerek számnál tizedes nélkül ("2", nem "2,0").</summary>
        private static string AverageText(double value) => value.ToString("0.#", Hungarian);

        private static string NumberText(int value) => value.ToString("#,0", Hungarian);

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

        private static string FormatSuffix(string formatType) => FormatIndex(formatType) < FormatOrder.Length ? " · " + FormatName(formatType) : "";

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
