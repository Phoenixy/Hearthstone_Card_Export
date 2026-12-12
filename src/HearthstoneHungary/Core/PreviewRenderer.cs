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
                    window.ShowPreview(noGames, 2, 0);
                    Save(window, Path.Combine(directory, $"stats-empty-{theme}.png"));
                    window.ShowPreview(games, 0, 0);
                    Save(window, Path.Combine(directory, $"collection-{theme}.png"));
                    window.ShowPreview(games, 1, 0);
                    Save(window, Path.Combine(directory, $"decks-{theme}.png"));
                    window.ShowPreview(games, 3, 0);
                    Save(window, Path.Combine(directory, $"settings-{theme}.png"));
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

        /// <summary>Az ablak tartalma PNG-be, kétszeres felbontásban (hogy a részletek is látsszanak).</summary>
        private static void Save(Window window, string path)
        {
            window.UpdateLayout();
            window.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle, new Action(() => { }));
            var root = (FrameworkElement)window.Content;
            const int scale = 2;
            var bitmap = new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth) * scale, (int)Math.Ceiling(root.ActualHeight) * scale,
                96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bitmap.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var stream = File.Create(path))
                encoder.Save(stream);
        }

        /// <summary>Minta meccsek: mindig ugyanazok (rögzített véletlenszám-generátor), többféle paklival, móddal és ellenféllel.</summary>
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
            return games;
        }
    }
}
