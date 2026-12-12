using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using HearthstoneHungary.Core;

namespace HearthstoneHungary
{
    /// <summary>A Statisztika fül: szűrők (mód, időszak), összesítés, majd a paklik, az ellenfelek és a meccsek táblázata.</summary>
    public partial class MainWindow
    {
        private bool _fillingStats;
        private string _statsSignature;
        private List<GameRecord> _previewGames;

        private void InitStatsUi()
        {
            _fillingStats = true;
            StatsPeriodCombo.ItemsSource = GameStats.Periods;
            StatsPeriodCombo.SelectedIndex = 0;
            _fillingStats = false;
        }

        private void StatsFilter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!_fillingStats && !_initializing)
                RefreshStatsUi();
        }

        private void StatsTab_Checked(object sender, RoutedEventArgs e)
        {
            // Az InitializeComponent közben is lefut, amikor a többi elem még nem létezik.
            if (!_initializing && StatsMatchesView != null)
                RefreshStatsUi();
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
                StatsModeCombo.SelectedItem = mode != null && modes.Contains(mode) ? mode : GameStats.AllModes;
                _fillingStats = false;
                mode = StatsModeCombo.SelectedItem as string;
            }
            var period = Math.Max(0, StatsPeriodCombo.SelectedIndex);
            var view = StatsMatchesTab.IsChecked == true ? 2 : StatsOpponentsTab.IsChecked == true ? 1 : 0;

            // Ha semmi nem változott, a táblázatokhoz nem nyúlunk (különben minden állapotfrissítésnél visszaugrana a görgetés).
            var signature = $"{games.Count}|{games[0].Uid}|{mode}|{period}|{view}|{DateTime.Now:yyyyMMdd}";
            if (signature == _statsSignature)
                return;
            _statsSignature = signature;

            var stats = GameStats.Compute(GameStats.Filter(games, mode, period, DateTime.Now));
            StatGamesText.Text = stats.Games.ToString();
            StatWinsText.Text = stats.Wins.ToString();
            StatLossesText.Text = stats.Losses.ToString();
            StatRateText.Text = stats.RateText;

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

            StatsTableView.Visibility = view == 2 ? Visibility.Collapsed : Visibility.Visible;
            StatsMatchesView.Visibility = view == 2 ? Visibility.Visible : Visibility.Collapsed;
            StatsNameHeader.Text = view == 1 ? "ELLENFÉL" : "PAKLI";
            StatsRows.ItemsSource = view == 1 ? stats.Opponents : stats.Decks;
            StatsMatches.ItemsSource = stats.Matches;
            StatsRowsScroll.ScrollToTop();
            StatsMatchesView.ScrollToTop();
            StatsNoRowsText.Visibility = stats.Games == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        /// <summary>Előnézet (lásd PreviewRenderer): minta meccsek, a megadott fül és a Statisztika belső füle (0 paklik, 1 ellenfelek, 2 meccsek).</summary>
        internal void ShowPreview(List<GameRecord> games, int tab, int statsView)
        {
            _previewGames = games;
            (tab == 0 ? CollectionTab : tab == 1 ? DecksTab : tab == 2 ? StatsTab : SettingsTab).IsChecked = true;
            (statsView == 2 ? StatsMatchesTab : statsView == 1 ? StatsOpponentsTab : StatsDecksTab).IsChecked = true;
            RefreshStatsUi();
        }
    }
}
