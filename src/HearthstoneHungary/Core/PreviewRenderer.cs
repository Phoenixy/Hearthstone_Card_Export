using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace HearthstoneHungary.Core
{
    /// <summary>
    /// Képernyőképek az ablakról mintaadatokkal, világos és sötét megjelenésben:
    ///
    ///   HearthstoneHungary.exe --render-preview &lt;mappa&gt;
    ///
    /// A GitHub Actions minden fordításnál lefuttatja, a képek a futás oldalán az „Artifacts” résznél tölthetők le (preview).
    /// Így a felület változásai Windows és Hearthstone nélkül is megnézhetők, és kiderül, ha az ablak el sem indul.
    /// A mód nem változtat a beállításokon és a rögzített meccseken, és nem használja a hálózatot.
    /// </summary>
    internal static class PreviewRenderer
    {
        private const string Arg = "--render-preview";

        /// <summary>A kapcsoló utáni mappa; null, ha a program nem ebben a módban indult.</summary>
        public static string DirectoryFromArgs(string[] args)
        {
            var index = Array.FindIndex(args, a => string.Equals(a, Arg, StringComparison.OrdinalIgnoreCase));
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        /// <returns>A folyamat kilépési kódja: 0, ha minden kép elkészült. Hiba esetén a részletek a mappában az error.txt-ben vannak.</returns>
        public static int Run(App app, string directory)
        {
            try
            {
                Directory.CreateDirectory(directory);
                var games = SampleGames();
                var noGames = new List<GameRecord>();
                // A képernyőn kívül nyílik meg, hogy ne villanjon fel.
                var window = new MainWindow(app)
                {
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = -20000,
                    Top = -20000,
                    ShowInTaskbar = false,
                    ShowActivated = false,
                };
                foreach (var dark in new[] { false, true })
                {
                    ThemeManager.ApplyForPreview(dark);
                    if (!window.IsVisible)
                        window.Show();
                    var theme = dark ? "dark" : "light";
                    window.ShowPreview(games, 2, 0);
                    Save(window, Path.Combine(directory, $"stats-decks-{theme}.png"));
                    window.ShowPreview(games, 2, 1);
                    Save(window, Path.Combine(directory, $"stats-opponents-{theme}.png"));
                    window.ShowPreview(games, 2, 2);
                    Save(window, Path.Combine(directory, $"stats-matches-{theme}.png"));
                    window.ShowPreview(games, 2, 2, "Rangsorolt · Standard");
                    Save(window, Path.Combine(directory, $"stats-ranked-{theme}.png"));
                    window.ShowPreview(games, 2, 0, null, 0);
                    Save(window, Path.Combine(directory, $"stats-decks-open-{theme}.png"));
                    window.ShowPreview(games, 2, 1, null, 1);
                    Save(window, Path.Combine(directory, $"stats-opponents-open-{theme}.png"));
                    window.ShowPreview(games, 2, 3);
                    Save(window, Path.Combine(directory, $"stats-months-{theme}.png"));
                    window.ShowPreview(games, 2, 3, "Rangsorolt · Standard", 0);
                    Save(window, Path.Combine(directory, $"stats-months-open-{theme}.png"));
                    window.ShowPreview(games, 2, 4);
                    Save(window, Path.Combine(directory, $"stats-rank-all-{theme}.png"));
                    window.ShowPreview(games, 2, 4, "Rangsorolt · Standard");
                    Save(window, Path.Combine(directory, $"stats-rank-{theme}.png"));
                    window.ShowPreview(games, 2, 3, GameInfo.BattlegroundsName, 0);
                    Save(window, Path.Combine(directory, $"stats-bg-months-{theme}.png"));
                    window.ShowPreview(games, 2, 4, GameInfo.BattlegroundsName);
                    Save(window, Path.Combine(directory, $"stats-bg-rating-{theme}.png"));
                    window.ShowPreview(games, 2, 0, GameInfo.BattlegroundsName);
                    Save(window, Path.Combine(directory, $"stats-bg-heroes-{theme}.png"));
                    window.ShowPreview(games, 2, 1, GameInfo.BattlegroundsName);
                    Save(window, Path.Combine(directory, $"stats-bg-places-{theme}.png"));
                    window.ShowPreview(games, 2, 2, GameInfo.BattlegroundsName);
                    Save(window, Path.Combine(directory, $"stats-bg-matches-{theme}.png"));
                    window.ShowPreview(games, 2, 0, GameInfo.DuosName);
                    Save(window, Path.Combine(directory, $"stats-bg-duos-{theme}.png"));
                    window.ShowPreview(noGames, 2, 0);
                    Save(window, Path.Combine(directory, $"stats-empty-{theme}.png"));
                    window.ShowPreview(games, 0, 0);
                    Save(window, Path.Combine(directory, $"collection-{theme}.png"));
                    window.ShowPreview(games, 1, 0);
                    Save(window, Path.Combine(directory, $"decks-{theme}.png"));
                    window.ShowPreview(games, 3, 0);
                    Save(window, Path.Combine(directory, $"settings-{theme}.png"));
                    SaveModeList(window, games, Path.Combine(directory, $"stats-modes-{theme}.png"));
                }
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(Path.Combine(directory, "error.txt"), ex.ToString());
                }
                catch
                {
                    // a mappa sem írható: marad a kilépési kód
                }
                return 1;
            }
        }

        /// <summary>A játékmódok lenyitott listája külön képre (a lista külön ablak, az ablak képén nem látszik). Ha nem sikerül, a többi kép attól még elkészül.</summary>
        private static void SaveModeList(MainWindow window, List<GameRecord> games, string path)
        {
            try
            {
                window.ShowPreview(games, 2, 0);
                var list = window.PreviewModeList(true);
                if (list != null)
                    Save(window, path, list);
            }
            catch (Exception ex)
            {
                File.WriteAllText(path + ".txt", ex.ToString());
            }
            finally
            {
                window.PreviewModeList(false);
            }
        }

        /// <summary>Az ablak tartalma (vagy a megadott eleme) PNG-be, kétszeres felbontásban (hogy a részletek is látsszanak).</summary>
        private static void Save(Window window, string path, FrameworkElement element = null)
        {
            window.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
            var root = element ?? (FrameworkElement)window.Content;
            const int scale = 2;
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth) * scale, (int)Math.Ceiling(root.ActualHeight) * scale,
                96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path))
                encoder.Save(stream);
        }

        /// <summary>Minta meccsek: mindig ugyanazok (rögzített véletlenszám-generátor), többféle paklival, móddal és ellenféllel, Battlegrounds meccsekkel és rangokkal.</summary>
        private static List<GameRecord> SampleGames()
        {
            // név, hős, játékmód, formátum, pakli azonosító, győzelmi esély, meccsek száma
            var decks = new[]
            {
                Tuple.Create("Old God Rexxar", "HERO_05", "GT_RANKED", "FT_STANDARD", 1001L, 0.7, 23),
                Tuple.Create("Protoss Mage, egy nagyon hosszú nevű pakli a levágás próbájához", "HERO_08", "GT_RANKED", "FT_STANDARD", 1004L, 0.6, 19),
                Tuple.Create("Imbue Paladin", "HERO_04", "GT_RANKED", "FT_STANDARD", 1002L, 0.6, 17),
                Tuple.Create("Cycle Rogue", "HERO_03", "GT_RANKED", "FT_WILD", 1003L, 0.42, 12),
                Tuple.Create("Aggro Demon Hunter", "HERO_10", "GT_CASUAL", "FT_STANDARD", 1005L, 0.3, 6),
                Tuple.Create("Blood Death Knight", "HERO_11", "GT_RANKED", "FT_WILD", 1006L, 1.0, 2),
                Tuple.Create("", "HERO_05", "GT_ARENA", "FT_WILD", 2001L, 0.6, 7),
                Tuple.Create("", "HERO_08", "GT_ARENA", "FT_WILD", 2002L, 0.5, 4),
                Tuple.Create("", "HERO_07", "GT_UNDERGROUND_ARENA", "FT_WILD", 2003L, 0.45, 9),
            };
            var random = new Random(20261212);
            var games = new List<GameRecord>();
            foreach (var deck in decks)
            {
                for (var i = 0; i < deck.Item7; i++)
                {
                    games.Add(new GameRecord
                    {
                        GameType = deck.Item3,
                        FormatType = deck.Item4,
                        Result = random.NextDouble() < deck.Item6 ? "win" : "loss",
                        First = random.Next(2) == 0,
                        PlayerHero = deck.Item2,
                        OpponentHero = "HERO_" + random.Next(1, 12).ToString("00"),
                        DeckId = deck.Item5,
                        DeckName = deck.Item1,
                        Duration = random.Next(180, 900),
                        Uploaded = true,
                    });
                }
            }
            // időben összekeverve, a legújabb pár perce volt
            var time = DateTime.UtcNow.AddMinutes(-12);
            for (var i = games.Count - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                var swap = games[i];
                games[i] = games[j];
                games[j] = swap;
            }
            for (var i = 0; i < games.Count; i++)
            {
                games[i].Uid = "preview-" + i;
                games[i].StartedUtc = time;
                time = time.AddMinutes(-random.Next(12, 400));
            }

            // rangok a rangsorolt meccsekhez, a legrégebbitől: három csillag egy rang, győzelem +1, vereség -1 csillag
            var stars = new Dictionary<string, int> { ["FT_STANDARD"] = 78, ["FT_WILD"] = 52 };
            for (var i = games.Count - 1; i >= 0; i--)
            {
                var game = games[i];
                if (game.GameType != "GT_RANKED" || !stars.TryGetValue(game.FormatType, out var star))
                    continue;
                game.RankBefore = Math.Min(50, 1 + star / 3);
                star = Math.Max(0, star + (game.Result == "win" ? 1 : -1));
                game.RankAfter = Math.Min(50, 1 + star / 3);
                stars[game.FormatType] = star;
            }

            // Battlegrounds: hős (megjelenéssel is), helyezés és a rating változása; a legrégebbitől, hogy a rating láncot alkosson
            var heroes = new[]
            {
                Tuple.Create("TB_BaconShop_HERO_49", "Millhouse Manastorm"), Tuple.Create("TB_BaconShop_HERO_49_SKIN_A", "Pyrospike Millhouse"),
                Tuple.Create("TB_BaconShop_HERO_38", "King Mukla"), Tuple.Create("TB_BaconShop_HERO_56", "Alexstrasza"),
                Tuple.Create("BG20_HERO_202", "Mr. Bigglesworth"), Tuple.Create("TB_BaconShop_HERO_14", "Queen Wagtoggle"),
                Tuple.Create("BG22_HERO_007", "Ambassador Faelin"), Tuple.Create("TB_BaconShop_HERO_25", "Lich Baz'hial"),
                Tuple.Create("BG21_HERO_000", "Cariel Roame, a hosszú nevű hős a levágás próbájához"),
            };
            var battlegrounds = new List<GameRecord>();
            foreach (var duos in new[] { false, true })
            {
                var rating = duos ? 4350 : 6120;
                var count = duos ? 11 : 46;
                var start = DateTime.UtcNow.AddDays(-30);
                for (var i = 0; i < count; i++)
                {
                    var hero = heroes[Math.Min(heroes.Length - 1, (int)(Math.Pow(random.NextDouble(), 1.6) * heroes.Length))];
                    var place = duos ? random.Next(1, 5) : Math.Min(8, 1 + (int)(Math.Pow(random.NextDouble(), 1.25) * 8));
                    var change = duos ? (5 - place * 2) * random.Next(18, 34) : (9 - place * 2) * random.Next(9, 16);
                    start = start.AddMinutes(random.Next(40, 30 * 24 * 60 / count));
                    battlegrounds.Add(new GameRecord
                    {
                        Uid = "preview-bg-" + (duos ? "d" : "s") + i,
                        StartedUtc = start,
                        GameType = duos ? "GT_BATTLEGROUNDS_DUO" : "GT_BATTLEGROUNDS",
                        FormatType = "FT_WILD",
                        Result = place <= (duos ? 2 : 4) ? "win" : "loss",
                        PlayerHero = hero.Item1,
                        HeroName = hero.Item2,
                        OpponentHero = "",
                        DeckName = "",
                        Placement = place,
                        RatingBefore = rating,
                        RatingAfter = Math.Max(0, rating + change),
                        Duration = random.Next(900, 2400),
                        Uploaded = true,
                    });
                    rating = Math.Max(0, rating + change);
                }
            }
            games.AddRange(battlegrounds);
            games.Sort((a, b) => b.StartedUtc.CompareTo(a.StartedUtc));
            return games;
        }
    }
}
