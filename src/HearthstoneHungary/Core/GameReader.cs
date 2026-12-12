using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HackF5.UnitySpy.HearthstoneLib;
using HearthstoneHungary.Memory;

namespace HearthstoneHungary.Core
{
    internal enum GameState
    {
        /// <summary>Nem fut a Hearthstone.</summary>
        NotRunning,

        /// <summary>Fut, de a gyűjtemény még nem töltött be (indul a játék / bejelentkezés).</summary>
        Loading,

        /// <summary>A gyűjtemény kiolvasható.</summary>
        Ready
    }

    /// <summary>
    /// A Hearthstone memóriájának olvasása a Firestone UnitySpy könyvtárával (external\unityspy, MIT).
    /// Csak olvas, a játékot nem módosítja. Nem szálbiztos önmagában: minden hívás a zár alatt fut.
    /// </summary>
    internal sealed class GameReader : IDisposable
    {
        private const string ProcessName = "Hearthstone";

        /// <summary>
        /// Ha a csatlakozás után ennyi ideig sem töltött be a gyűjtemény, újracsatlakozunk. A nagyon korán (a játék ablaka előtt)
        /// létrehozott olvasó a játék még be nem töltött belső részeit jegyezheti meg, és utána sosem látná betöltöttnek a gyűjteményt.
        /// </summary>
        private static readonly TimeSpan ReattachAfter = TimeSpan.FromSeconds(90);

        private readonly object _lock = new object();
        private MindVision _mindVision;
        private int _processId;
        private DateTime _attachedUtc;
        private readonly HashSet<string> _loggedOnce = new HashSet<string>(StringComparer.Ordinal);

        public GameState State { get; private set; } = GameState.NotRunning;

        /// <summary>Megnézi, fut-e a játék, és szükség esetén (újra) csatlakozik hozzá.</summary>
        public GameState Refresh()
        {
            lock (_lock)
            {
                var processId = FindProcessId(out var hasWindow);
                if (processId == 0)
                {
                    Reset();
                    return State = GameState.NotRunning;
                }
                // A játék még indul (nincs ablaka): még nem csatlakozunk, hogy a félig betöltött állapotot ne jegyezzük meg.
                if (!hasWindow && _mindVision == null)
                    return State = GameState.Loading;

                if (_mindVision == null || _processId != processId)
                {
                    Reset();
                    try
                    {
                        _mindVision = new MindVision(OnLibraryMessage, inputProcessId: processId);
                        _processId = processId;
                        _attachedUtc = DateTime.UtcNow;
                        Log.Info($"Csatlakozva a Hearthstone-hoz (PID {processId}).");
                    }
                    catch (Exception ex)
                    {
                        // Induláskor a játék memóriája még nem olvasható, később újrapróbáljuk.
                        Log.Info("A Hearthstone még nem olvasható: " + ex.Message);
                        Reset();
                        return State = GameState.Loading;
                    }
                }

                bool ready;
                try
                {
                    ready = _mindVision.IsCollectionInit();
                }
                catch (Exception ex)
                {
                    Log.Warn("Hiba a gyűjtemény állapotának olvasásakor: " + ex.Message);
                    Reset();
                    return State = GameState.Loading;
                }
                if (!ready && State != GameState.Ready && DateTime.UtcNow - _attachedUtc >= ReattachAfter)
                {
                    // Még mindig nem látjuk a gyűjteményt: a következő körben új olvasóval próbáljuk.
                    Log.Info("A gyűjtemény még nem olvasható, újracsatlakozás a Hearthstone-hoz.");
                    Reset();
                    return State = GameState.Loading;
                }
                return State = ready ? GameState.Ready : GameState.Loading;
            }
        }

        /// <returns>A gyűjtemény, vagy null, ha most nem olvasható.</returns>
        public CollectionSnapshot ReadCollection()
        {
            lock (_lock)
            {
                if (Refresh() != GameState.Ready)
                    return null;
                try
                {
                    var cards = _mindVision.GetCollectionCards();
                    if (cards == null || cards.Count == 0)
                        return null;

                    string battleTag = null;
                    try
                    {
                        battleTag = _mindVision.GetAccountInfo()?.BattleTag;
                    }
                    catch (Exception ex)
                    {
                        Log.Warn("A BattleTag nem olvasható: " + ex.Message);
                    }

                    // Count / PremiumCount / DiamondCount / SignatureCount: a saját lapok, a próba (trial) lapok külön vannak.
                    var owned = cards
                        .Where(c => !string.IsNullOrEmpty(c.CardId))
                        .Select(c => new OwnedCard(c.CardId, Math.Max(0, c.Count), Math.Max(0, c.PremiumCount), Math.Max(0, c.DiamondCount), Math.Max(0, c.SignatureCount)));
                    var snapshot = new CollectionSnapshot(battleTag, owned);
                    if (snapshot.TotalCards == 0)
                        return null;
                    return snapshot;
                }
                catch (Exception ex)
                {
                    Log.Warn("Hiba a gyűjtemény kiolvasásakor: " + ex);
                    Reset();
                    return null;
                }
            }
        }

        /// <summary>
        /// A rangok (formátumonként) és a Battlegrounds rating most. A rangokat a játék a meccseken kívül is tárolja; ha az a hely nem
        /// olvasható, rangsorolt meccs közben a meccs adataiból vesszük (az a meccs eleji állapot). Ami nem olvasható, az kimarad.
        /// </summary>
        /// <returns>null, ha a játék most nem olvasható, vagy semmit sem sikerült kiolvasni.</returns>
        public LiveSnapshot ReadLive(bool inRankedGame)
        {
            lock (_lock)
            {
                if (_mindVision == null || State != GameState.Ready)
                    return null;
                var snapshot = new LiveSnapshot { TakenUtc = DateTime.UtcNow };
                try
                {
                    var medals = HshuMemory.ReadMedals(_mindVision, out var diagnostics);
                    if (medals != null)
                    {
                        foreach (var medal in medals)
                        {
                            var key = FormatKey(medal.Format);
                            if (key != null && medal.Rank >= 1 && medal.Rank <= 51)
                                snapshot.Ranks[key] = new RankValue { Rank = medal.Rank, Legend = medal.Legend, Best = medal.BestRank, Season = medal.SeasonId };
                        }
                        snapshot.RanksAreLive = snapshot.Ranks.Count > 0;
                    }
                    else if (diagnostics != null)
                    {
                        LogOnce("A rangok a meccseken kívül nem olvashatók: " + diagnostics);
                    }
                }
                catch (Exception ex)
                {
                    LogOnce("Hiba a rangok olvasásakor: " + ex.Message);
                }

                if (snapshot.Ranks.Count == 0 && inRankedGame)
                {
                    try
                    {
                        var player = _mindVision.GetMatchInfo()?.LocalPlayer;
                        if (player != null)
                        {
                            AddMatchRank(snapshot, "standard", player.Standard);
                            AddMatchRank(snapshot, "wild", player.Wild);
                            AddMatchRank(snapshot, "classic", player.Classic);
                            AddMatchRank(snapshot, "twist", player.Twist);
                        }
                    }
                    catch (Exception ex)
                    {
                        LogOnce("Hiba a meccs rangjainak olvasásakor: " + ex.Message);
                    }
                }

                try
                {
                    var bacon = HshuMemory.ReadBaconRating(_mindVision);
                    if (bacon.Rating >= 0)
                        snapshot.BgRating = bacon.Rating;
                    if (bacon.DuosRating >= 0)
                        snapshot.BgDuosRating = bacon.DuosRating;
                }
                catch (Exception ex)
                {
                    LogOnce("Hiba a Battlegrounds rating olvasásakor: " + ex.Message);
                }
                return snapshot.IsEmpty ? null : snapshot;
            }
        }

        /// <summary>A most véget ért Battlegrounds meccs utáni rating (a játék a meccs végi képernyőn tárolja); null, ha (még) nincs meg.</summary>
        public int? ReadBgNewRating()
        {
            lock (_lock)
            {
                if (_mindVision == null || State != GameState.Ready)
                    return null;
                try
                {
                    var rating = _mindVision.GetBattlegroundsNewRating();
                    return rating > 0 ? rating : (int?)null;
                }
                catch (Exception ex)
                {
                    LogOnce("Hiba a meccs utáni Battlegrounds rating olvasásakor: " + ex.Message);
                    return null;
                }
            }
        }

        /// <summary>A játék FormatType értéke → a formátum kulcsa.</summary>
        private static string FormatKey(int format)
        {
            switch (format)
            {
                case 1: return "wild";
                case 2: return "standard";
                case 3: return "classic";
                case 4: return "twist";
                default: return null;
            }
        }

        /// <summary>A könyvtár rangja (liga: 5 = bronz … 1 = gyémánt, azon belül 10-től 1-ig) a közös skálán: 1 = Bronz 10 … 50 = Gyémánt 1, 51 = Legenda.</summary>
        private static void AddMatchRank(LiveSnapshot snapshot, string key, IRank rank)
        {
            if (rank == null)
                return;
            if (rank.LegendRank > 0)
                snapshot.Ranks[key] = new RankValue { Rank = 51, Legend = rank.LegendRank, Season = Math.Max(0, rank.SeasonId) };
            else if (rank.LeagueId >= 1 && rank.LeagueId <= 5 && rank.RankValue >= 1 && rank.RankValue <= 10)
                snapshot.Ranks[key] = new RankValue { Rank = (5 - rank.LeagueId) * 10 + (11 - rank.RankValue), Season = Math.Max(0, rank.SeasonId) };
        }

        /// <summary>Ugyanazt a figyelmeztetést csak egyszer írjuk a naplóba (20 másodpercenként olvasunk).</summary>
        private void LogOnce(string message)
        {
            if (_loggedOnce.Count < 50 && _loggedOnce.Add(message))
                Log.Warn(message);
        }

        /// <param name="hasWindow">Van-e már ablaka a játéknak (induláskor egy ideig nincs).</param>
        private static int FindProcessId(out bool hasWindow)
        {
            hasWindow = false;
            var processes = Process.GetProcessesByName(ProcessName);
            try
            {
                if (processes.Length == 0)
                    return 0;
                try
                {
                    hasWindow = processes[0].MainWindowHandle != IntPtr.Zero;
                }
                catch (Exception)
                {
                    // ha nem kérdezhető le, ne akadályozza a csatlakozást
                    hasWindow = true;
                }
                return processes[0].Id;
            }
            finally
            {
                foreach (var p in processes)
                    p.Dispose();
            }
        }

        private static void OnLibraryMessage(object sender, EventArgs e)
        {
            if (e is MessageEventArgs message && !string.IsNullOrEmpty(message.Message))
                Log.Info("[UnitySpy] " + message.Message);
        }

        private void Reset()
        {
            try
            {
                _mindVision?.Dispose();
            }
            catch
            {
                // nem baj
            }
            _mindVision = null;
            _processId = 0;
        }

        public void Dispose()
        {
            lock (_lock)
                Reset();
        }
    }
}
