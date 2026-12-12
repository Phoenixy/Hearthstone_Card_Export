using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using HearthstoneHungary.Core;

namespace HearthstoneHungary
{
    /// <summary>
    /// A Statisztika fül: szűrők (mód, időszak), összesítés, majd a paklik, az ellenfelek, a meccsek és a hónapok táblázata, végül a rang diagramja.
    /// A paklik, az ellenfelek és a hónapok sorai kattintásra lenyílnak (pakli alatt az ellenfél kasztok, ellenfél és hónap alatt a paklik).
    /// Battlegrounds módban ugyanez a felület a helyezéseket mutatja: első helyek, átlagos helyezés, top 4 arány; hősök, helyezések, meccsek, hónapok, rating.
    /// </summary>
    public partial class MainWindow
    {
        private bool _fillingStats;
        private string _statsSignature;
        private List<GameRecord> _previewGames;

        /// <summary>A lenyitott sorok kulcsai (StatsRow.Key): a táblák frissítése után is nyitva maradnak.</summary>
        private readonly HashSet<string> _expandedRows = new HashSet<string>();

        private void InitStatsUi()
        {
            _fillingStats = true;
            StatsPeriodCombo.ItemsSource = GameStats.Periods;
            StatsPeriodCombo.SelectedIndex = 0;
            _fillingStats = false;
        }

        private void StatsFilter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (_fillingStats || _initializing)
                return;
            // A módok közti elválasztó nem választható: billentyűvel vagy görgővel ráérve a következő (visszafelé az előző) módra lépünk.
            if (ReferenceEquals(sender, StatsModeCombo) && StatsModeCombo.SelectedItem as string == GameStats.ModeSeparator)
            {
                var index = StatsModeCombo.SelectedIndex;
                var previous = e.RemovedItems.Count > 0 ? StatsModeCombo.Items.IndexOf(e.RemovedItems[0]) : -1;
                var next = previous > index ? index - 1 : index + 1;
                StatsModeCombo.SelectedIndex = next >= 0 && next < StatsModeCombo.Items.Count ? next : previous;
                return;
            }
            RefreshStatsUi();
        }

        private void StatsTab_Checked(object sender, RoutedEventArgs e)
        {
            // Az InitializeComponent közben is lefut, amikor a többi elem még nem létezik.
            if (!_initializing && !_fillingStats && StatsChart != null)
                RefreshStatsUi();
        }

        /// <summary>Kattintás egy pakli, ellenfél vagy hónap sorára: a bontása lenyílik vagy becsukódik.</summary>
        private void StatsRow_Click(object sender, MouseButtonEventArgs e)
        {
            var element = sender as FrameworkElement;
            if (!(element?.DataContext is StatsRow row) || !row.Expandable)
                return;
            row.Expanded = !row.Expanded;
            if (!row.Expanded)
            {
                _expandedRows.Remove(row.Key);
                return;
            }
            _expandedRows.Add(row.Key);
            // A lenyitott sor a bontásával együtt látszódjon (a lista alján lévő sornál odagörgetünk).
            if (element.Parent is FrameworkElement whole)
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(whole.BringIntoView));
        }

        private void RefreshStatsUi()
        {
            var games = _previewGames ?? _app.Games.Games;
            var tracking = _app.Settings.TrackGames;
            var pending = _previewGames != null ? 0 : _app.Games.PendingCount;
            StatsStatusRun.Text = !tracking ? "A statisztikák mentése ki van kapcsolva (Beállítások fül)."
                : games.Count == 0 ? ""
                : !_app.Sync.IsLinked && _previewGames == null ? "A meccsek csak ezen a gépen vannak meg. Kösd össze az alkalmazást a profiloddal a Gyűjtemény fülön, és feltöltődnek."
                : pending > 0 ? $"{pending} meccs feltöltésre vár."
                : "Minden meccs feltöltve a profilodba.";

            if (games.Count == 0)
            {
                StatsEmptyText.Text = tracking ? NoGamesText : "Még nincs rögzített meccs.";
                StatsEmptyText.Visibility = Visibility.Visible;
                StatsContent.Visibility = Visibility.Collapsed;
                _statsSignature = null;
                return;
            }
            StatsEmptyText.Visibility = Visibility.Collapsed;
            StatsContent.Visibility = Visibility.Visible;

            // A módok listája csak akkor cserélődik, ha változott (a választás megmarad).
            var modes = GameStats.Modes(games);
            var mode = StatsModeCombo.SelectedItem as string;
            if (!(StatsModeCombo.ItemsSource is List<string> current) || !current.SequenceEqual(modes))
            {
                _fillingStats = true;
                StatsModeCombo.ItemsSource = modes;
                StatsModeCombo.SelectedItem = mode != null && modes.Contains(mode) ? mode : modes[0];
                _fillingStats = false;
                mode = StatsModeCombo.SelectedItem as string;
            }
            var period = Math.Max(0, StatsPeriodCombo.SelectedIndex);
            // 0: paklik (hősök), 1: ellenfelek (helyezések), 2: meccsek, 3: hónapok, 4: a rang (rating) diagramja
            var view = StatsChartTab.IsChecked == true ? 4 : StatsMonthsTab.IsChecked == true ? 3
                : StatsMatchesTab.IsChecked == true ? 2 : StatsOpponentsTab.IsChecked == true ? 1 : 0;

            // Ha semmi nem változott, a táblázatokhoz nem nyúlunk (különben minden állapotfrissítésnél visszaugrana a görgetés).
            var battlegrounds = GameStats.IsBattlegroundsMode(mode);
            var duos = mode == GameInfo.DuosName;
            var filtered = GameStats.Filter(games, mode, period, DateTime.Now);

            // A játékból most kiolvasott rang (ha egyetlen rangsorolt formátum van kiválasztva) és Battlegrounds rating; az előnézetben nincs.
            var live = _previewGames == null;
            var formatKey = !battlegrounds && filtered.Count > 0 && filtered.All(g => g.GameType == "GT_RANKED" && g.FormatType == filtered[0].FormatType)
                ? GameInfo.FormatKey(filtered[0].FormatType) : null;
            var rank = live ? _app.Games.KnownRank(formatKey) : null;
            var rating = live && battlegrounds ? _app.Games.KnownBgRating(duos) : null;
            var heroes = _app.Games.Heroes;
            var newest = games[0];

            string Signature(int shown) => $"{games.Count}|{newest.Uid}|{newest.RankAfter}|{newest.RatingAfter}|{mode}|{period}|{shown}|{DateTime.Now:yyyyMMdd}"
                + $"|{rank?.Rank}|{rank?.Legend}|{rank?.Best}|{rating}|{heroes.Version}";
            if (Signature(view) == _statsSignature)
                return;

            var stats = battlegrounds ? GameStats.ComputeBattlegrounds(filtered, duos, heroes, rating) : GameStats.Compute(filtered, rank);

            // A diagram füle csak akkor látszik, ha van mit rajzolni; ha épp az volt kiválasztva, az első fülre váltunk.
            StatsChartTab.Content = stats.ChartTab;
            StatsChartTab.Visibility = stats.Chart != null ? Visibility.Visible : Visibility.Collapsed;
            if (view == 4 && stats.Chart == null)
            {
                _fillingStats = true;
                StatsDecksTab.IsChecked = true;
                _fillingStats = false;
                view = 0;
            }
            _statsSignature = Signature(view);
            foreach (var row in stats.Decks.Concat(stats.Opponents).Concat(stats.Months))
            {
                if (row.Key != null && _expandedRows.Contains(row.Key))
                    row.Expanded = true;
            }
            StatGamesText.Text = stats.Games.ToString();
            StatWinsText.Text = stats.WinsText;
            StatLossesText.Text = stats.LossesText;
            StatRateText.Text = stats.RateText;
            StatWinsLabel.Text = stats.WinsLabel;
            StatLossesLabel.Text = stats.LossesLabel;
            StatRateLabel.Text = stats.RateLabel;
            // Battlegroundsban a harmadik csempe az átlagos helyezés: az nem vereség, ezért nem piros
            StatLossesText.SetResourceReference(TextBlock.ForegroundProperty, stats.Battlegrounds ? "HshuText" : "LossRed");

            // A nyerési arány csempéje kiemelve: 50% fölött zöld, alatta piros
            var good = stats.RateKind == "good";
            var bad = stats.RateKind == "bad";
            StatRateText.SetResourceReference(TextBlock.ForegroundProperty, good ? "WinGreen" : bad ? "LossRed" : "HshuText");
            StatRateLabel.SetResourceReference(TextBlock.ForegroundProperty, good ? "WinGreen" : bad ? "LossRed" : "HshuMuted");
            StatRateTile.SetResourceReference(Border.BackgroundProperty, good ? "WinTint" : bad ? "LossTint" : "TileBackground");
            StatRateTile.SetResourceReference(Border.BorderBrushProperty, good ? "WinGreen" : bad ? "LossRed" : "RowBorder");

            var parts = GameStats.BarParts(stats.Wins, stats.Losses);
            StatsBar.SetResourceReference(Border.BackgroundProperty, parts == null ? "RowBorder" : "LossRed");
            StatsBarFill.Visibility = parts == null || stats.Wins == 0 ? Visibility.Collapsed : Visibility.Visible;
            StatsBarFill.CornerRadius = stats.Losses == 0 ? new CornerRadius(4) : new CornerRadius(4, 0, 0, 4);
            StatsBarWin.Width = parts?.Item1 ?? new GridLength(1, GridUnitType.Star);
            StatsBarLoss.Width = parts?.Item2 ?? new GridLength(1, GridUnitType.Star);

            StatsChips.ItemsSource = stats.Chips;
            StatsChips.Visibility = stats.Chips.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            var table = view == 0 || view == 1 || view == 3;
            StatsTableView.Visibility = table ? Visibility.Visible : Visibility.Collapsed;
            StatsMatchesView.Visibility = view == 2 ? Visibility.Visible : Visibility.Collapsed;
            StatsChart.Visibility = view == 4 ? Visibility.Visible : Visibility.Collapsed;
            StatsDecksTab.Content = stats.FirstTab;
            StatsOpponentsTab.Content = stats.SecondTab;
            StatsNameHeader.Text = view == 3 ? stats.MonthsHeader : view == 1 ? stats.SecondHeader : stats.FirstHeader;
            StatsCol2Header.Text = view == 1 ? stats.SecondCol2Header : stats.Col2Header;
            StatsCol3Header.Text = view == 1 ? stats.SecondCol3Header : stats.Col3Header;
            StatsRateHeader.Text = view == 1 ? stats.SecondRateHeader : stats.RateHeader;
            StatsRows.ItemsSource = view == 3 ? stats.Months : view == 1 ? stats.Opponents : stats.Decks;
            StatsMatches.ItemsSource = stats.Matches;
            StatsChart.Data = stats.Chart;
            StatsRowsScroll.ScrollToTop();
            StatsMatchesView.ScrollToTop();
            StatsNoRowsText.Visibility = stats.Games == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Előnézet: a játékmódok listájának lenyitása (a lista tartalmát adja vissza, hogy képre kerülhessen) vagy becsukása.</summary>
        internal FrameworkElement PreviewModeList(bool open)
        {
            StatsModeCombo.IsDropDownOpen = open;
            return open ? (StatsModeCombo.Template.FindName("PART_Popup", StatsModeCombo) as System.Windows.Controls.Primitives.Popup)?.Child as FrameworkElement : null;
        }

        /// <summary>
        /// Előnézet (lásd PreviewRenderer): minta meccsek, a megadott fül, a Statisztika belső füle (0 paklik, 1 ellenfelek, 2 meccsek, 3 hónapok,
        /// 4 diagram) és a játékmód (null: az első). A <paramref name="expandRow"/> sorszámú sor lenyitva látszik; a diagramon egy pont kiemelve.
        /// </summary>
        internal void ShowPreview(List<GameRecord> games, int tab, int statsView, string mode = null, int expandRow = -1)
        {
            _previewGames = games;
            _expandedRows.Clear();
            _statsSignature = null;
            (tab == 0 ? CollectionTab : tab == 1 ? DecksTab : tab == 2 ? StatsTab : SettingsTab).IsChecked = true;
            RefreshStatsUi();
            if (StatsModeCombo.ItemsSource is List<string> modes && modes.Count > 0)
                StatsModeCombo.SelectedItem = mode != null && modes.Contains(mode) ? mode : modes[0];
            (statsView == 4 ? StatsChartTab : statsView == 3 ? StatsMonthsTab : statsView == 2 ? StatsMatchesTab
                : statsView == 1 ? StatsOpponentsTab : StatsDecksTab).IsChecked = true;
            RefreshStatsUi();
            if (expandRow >= 0 && StatsRows.ItemsSource is List<StatsRow> rows && expandRow < rows.Count)
                rows[expandRow].Expanded = true;
            if (statsView == 4)
                StatsChart.PreviewHover(0.62);
        }
    }
}
