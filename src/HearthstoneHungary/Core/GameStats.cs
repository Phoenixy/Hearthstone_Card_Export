using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace HearthstoneHungary.Core
{
    /// <summary>Egy sor a Statisztika fül tábláiban: egy pakli vagy egy ellenfél kaszt mérlege.</summary>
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
        /// <summary>"GY", "V" vagy "D".</summary>
        public string ResultText { get; set; }

        /// <summary>"win", "loss" vagy "tie".</summary>
        public string ResultKind { get; set; }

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
        public const string AllModes = "Minden mód";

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

        /// <summary>A módok a szűrőhöz: elöl a „Minden mód”, utána a játszott módok (a legtöbbet játszott elöl).</summary>
        public static List<string> Modes(IEnumerable<GameRecord> games)
        {
            var modes = new List<string> { AllModes };
            modes.AddRange(games.GroupBy(g => GameInfo.ModeName(g.GameType, g.FormatType))
                .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.CurrentCulture).Select(g => g.Key));
            return modes;
        }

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
                if (!string.IsNullOrEmpty(mode) && mode != AllModes && GameInfo.ModeName(g.GameType, g.FormatType) != mode)
                    return false;
                var local = g.StartedUtc.ToLocalTime();
                return local >= from && local < to;
            }).OrderByDescending(g => g.StartedUtc).ToList();
        }

        /// <param name="games">A szűrt meccsek, a legújabb elöl.</param>
        public static StatsSummary Compute(List<GameRecord> games)
        {
            var summary = new StatsSummary
            {
                Games = games.Count,
                Wins = games.Count(g => g.Result == "win"),
                Losses = games.Count(g => g.Result == "loss"),
            };
            summary.RateText = RateText(summary.Wins, summary.Losses);
            summary.RateKind = RateKind(summary.Wins, summary.Losses);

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
