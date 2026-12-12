using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace HearthstoneHungary.Core
{
    /// <summary>
    /// A lejátszott meccsek rögzítése a játék naplójából és feltöltése a HSHU-ra.
    /// A Power.log-ot folyamatosan követi (csak az új sorokat olvassa), a befejezett meccshez a Decks.log-ból keresi meg a paklit:
    ///
    ///   I 16:13:09.7026166 Finding Game With Deck:            (arénában: Starting Arena Game With Deck:)
    ///   I 16:13:09.7026166 ### Pakli neve
    ///   I 16:13:09.7026166 # Deck ID: 2777523599
    ///   I 16:13:09.7026166 AAECAR8E…
    ///
    /// A rangsorolt meccsekhez a rangot, a Battlegrounds meccsekhez a ratinget a játék memóriájából olvassuk (lásd <see cref="Sample"/>):
    /// a meccs előtti érték a meccs vége előtti utolsó olvasás, a meccs utánit a játék pár másodperccel a meccs vége után frissíti,
    /// ezért a meccs addig nem megy fel (<see cref="GameRecord.AwaitingAfter"/>). Ha nem sikerül kiolvasni, a meccs e nélkül megy fel.
    /// </summary>
    internal sealed class GameTracker
    {
        private const string PowerLog = "Power.log";
        private const string DecksLog = "Decks.log";
        private const int ChunkBytes = 4 * 1024 * 1024;
        private const int UploadBatch = 50;

        /// <summary>Ennél régebbi meccset az oldal már nem fogad el, ezért fel sem küldjük.</summary>
        private static readonly TimeSpan MaxUploadAge = TimeSpan.FromDays(30);
        private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(5);

        /// <summary>Ennyi olvasást tartunk meg (20 másodpercenként egy): ebből kerül ki a meccs előtti állapot.</summary>
        private const int MaxSnapshots = 12;

        /// <summary>Csak a most véget ért meccsnél várunk a meccs utáni értékre (egy régi napló beolvasásakor nem).</summary>
        private static readonly TimeSpan AwaitWindow = TimeSpan.FromMinutes(2);

        /// <summary>A meccs vége után legalább ennyivel készült olvasásból vesszük a meccs utáni rangot, hogy a játék már frissíthesse.</summary>
        private static readonly TimeSpan RankDelay = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan RankGiveUp = TimeSpan.FromMinutes(2);

        /// <summary>A meccs végi képernyőn ennyi ideig keressük a Battlegrounds meccs utáni ratinget (sűrű lekérdezéssel).</summary>
        private static readonly TimeSpan BgFastPoll = TimeSpan.FromSeconds(60);
        private static readonly TimeSpan BgCacheDelay = TimeSpan.FromSeconds(8);
        private static readonly TimeSpan BgGiveUp = TimeSpan.FromMinutes(3);

        /// <summary>Ha nincs feltöltendő meccs, a rangok változását legfeljebb ilyen gyakran küldjük fel.</summary>
        private static readonly TimeSpan RanksOnlyInterval = TimeSpan.FromMinutes(2);

        private static readonly Regex FolderStamp = new Regex(@"(\d{4})_(\d{2})_(\d{2})_(\d{2})_(\d{2})_(\d{2})", RegexOptions.Compiled);
        private static readonly Regex DeckLine = new Regex(@"^[A-Z] (\d{1,2}:\d{2}:\d{2}(?:\.\d+)?) (.*)$", RegexOptions.Compiled);
        private static readonly Regex Deckstring = new Regex(@"^AA[A-Za-z0-9+/]{10,680}={0,2}$", RegexOptions.Compiled);

        private readonly AppSettings _settings;
        private readonly GameStore _store;
        private readonly object _lock = new object();
        private string _file;
        private long _offset;
        private PowerLogParser _parser;
        private DateTime _sessionStart;
        private DateTime _nextUploadUtc = DateTime.MinValue;
        private int _uploading;

        // A memóriából olvasott rangok és ratingek: a legutóbbi olvasások (a legújabb a végén), és minden eddig látott érték összefésülve.
        private readonly List<LiveSnapshot> _snapshots = new List<LiveSnapshot>();
        private readonly LiveSnapshot _known = new LiveSnapshot();
        private string _uploadedRanksKey;
        private DateTime _nextRanksUploadUtc = DateTime.MinValue;
        private volatile bool _bgInProgress;
        private long _fastPollUntilTicks;

        public GameTracker(AppSettings settings)
        {
            _settings = settings;
            _store = GameStore.Load();
        }

        /// <summary>Új meccs került a listába, vagy változott a feltöltés állapota. Háttérszálról jön.</summary>
        public event Action Changed;

        /// <summary>A rögzített meccsek, a legújabb elöl.</summary>
        public List<GameRecord> Games => _store.Snapshot();

        public int PendingCount => _store.PendingCount;

        /// <summary>A megjelenítés frissítése, ha a meccseken kívül változott valami (pl. megjöttek a hősök nevei).</summary>
        public void NotifyChanged() => Changed?.Invoke();

        /// <summary>A Battlegrounds hősök neve (a statisztika táblázatához).</summary>
        public BgHeroes Heroes { get; } = BgHeroes.Load();

        /// <summary>
        /// Battlegrounds meccs megy, vagy most ért véget és a meccs utáni ratingre várunk: ilyenkor a naplót és a ratinget pár másodpercenként
        /// nézzük (<see cref="Refresh"/> + <see cref="PollBattlegrounds"/>), mert a rating csak a meccs végi képernyőn olvasható ki biztosan.
        /// </summary>
        public bool NeedsFastPoll => _bgInProgress || DateTime.UtcNow.Ticks < Interlocked.Read(ref _fastPollUntilTicks);

        /// <summary>A legutóbb kiolvasott rang a formátumban ("standard", "wild", …), vagy null.</summary>
        public RankValue KnownRank(string formatKey)
        {
            if (formatKey == null)
                return null;
            lock (_lock)
                return _known.Ranks.TryGetValue(formatKey, out var rank) ? rank : null;
        }

        /// <summary>A legutóbb kiolvasott Battlegrounds rating (egyéni vagy Duos), vagy null.</summary>
        public int? KnownBgRating(bool duos)
        {
            lock (_lock)
                return duos ? _known.BgDuosRating : _known.BgRating;
        }

        /// <summary>A Power.log új sorainak feldolgozása. Háttérszálon hívandó (fájlt olvas).</summary>
        /// <param name="installDir">A futó játék mappája; ha null, a legutóbb ismert mappát használjuk (a játék bezárása előtti utolsó meccshez).</param>
        public void Refresh(string installDir)
        {
            lock (_lock)
            {
                try
                {
                    var logDir = HearthstoneLogs.FindLogDirectory(installDir ?? _settings.HearthstoneDir);
                    if (logDir == null)
                        return;
                    var file = Path.Combine(logDir, PowerLog);
                    var info = new FileInfo(file);
                    if (!info.Exists)
                        return;
                    if (file != _file || info.Length < _offset)
                    {
                        _file = file;
                        _offset = 0;
                        _sessionStart = SessionStart(logDir, info);
                        _parser = new PowerLogParser(_sessionStart, _settings.Uploads.ToArray().Select(u => u.BattleTag).Where(t => !string.IsNullOrEmpty(t)));
                    }
                    if (info.Length == _offset)
                        return;

                    var added = 0;
                    foreach (var line in ReadNewLines(file))
                    {
                        var parsed = _parser.Feed(line);
                        if (parsed != null && Record(parsed, logDir))
                            added++;
                    }
                    _bgInProgress = _parser.InGame && GameInfo.IsBattlegrounds(_parser.CurrentGameType);
                    if (added > 0)
                        Changed?.Invoke();
                }
                catch (Exception ex)
                {
                    Log.Warn("Hiba a Power.log olvasásakor: " + ex.Message);
                }
            }
        }

        /// <summary>
        /// A rangok és a Battlegrounds rating kiolvasása a játékból (futó játéknál, minden körben), és a rájuk váró meccsek lezárása.
        /// Háttérszálon hívandó, a <see cref="Refresh"/> után.
        /// </summary>
        public void Sample(GameReader reader)
        {
            bool inRankedGame;
            lock (_lock)
                inRankedGame = _parser != null && _parser.InGame && _parser.CurrentGameType == "GT_RANKED";
            var snapshot = reader.ReadLive(inRankedGame);
            lock (_lock)
            {
                if (snapshot != null)
                {
                    _snapshots.Add(snapshot);
                    if (_snapshots.Count > MaxSnapshots)
                        _snapshots.RemoveAt(0);
                    foreach (var rank in snapshot.Ranks)
                        _known.Ranks[rank.Key] = rank.Value;
                    _known.BgRating = snapshot.BgRating ?? _known.BgRating;
                    _known.BgDuosRating = snapshot.BgDuosRating ?? _known.BgDuosRating;
                    _known.TakenUtc = snapshot.TakenUtc;
                }
                FinishAwaiting(snapshot);
            }
        }

        /// <summary>A meccs végi képernyőn a Battlegrounds meccs utáni rating. Háttérszálon hívandó, sűrűn, amíg a <see cref="NeedsFastPoll"/> igaz.</summary>
        public void PollBattlegrounds(GameReader reader)
        {
            GameRecord game;
            lock (_lock)
                game = _store.Awaiting().Where(g => GameInfo.IsBattlegrounds(g.GameType) && DateTime.UtcNow - g.EndedUtc < BgFastPoll)
                    .OrderByDescending(g => g.StartedUtc).FirstOrDefault();
            if (game == null)
                return;
            var rating = reader.ReadBgNewRating();
            if (rating == null)
                return;
            lock (_lock)
            {
                if (!game.AwaitingAfter)
                    return;
                game.RatingAfter = rating;
                game.AwaitingAfter = false;
                Interlocked.Exchange(ref _fastPollUntilTicks, 0);
                _store.SaveChanges();
                Log.Info($"Battlegrounds rating a meccs után: {rating}" + (game.RatingBefore != null ? $" ({rating - game.RatingBefore:+0;-0;0})" : "") + ".");
            }
            Changed?.Invoke();
        }

        /// <summary>A meccs utáni rangra / ratingre váró meccsek lezárása: megjött az érték, vagy letelt a várakozás. A zár alatt hívandó.</summary>
        private void FinishAwaiting(LiveSnapshot snapshot)
        {
            var now = DateTime.UtcNow;
            var changed = false;
            foreach (var game in _store.Awaiting())
            {
                var age = now - game.EndedUtc;
                if (GameInfo.IsBattlegrounds(game.GameType))
                {
                    // ha a meccs végi képernyőről nem sikerült: a játék a Battlegrounds előcsarnokba visszatérve frissíti a ratinget
                    var rating = snapshot == null ? null : GameInfo.IsDuos(game.GameType) ? snapshot.BgDuosRating : snapshot.BgRating;
                    if (rating != null && game.RatingBefore != null && rating != game.RatingBefore && snapshot.TakenUtc >= game.EndedUtc + BgCacheDelay)
                        game.RatingAfter = rating;
                    else if (age < BgGiveUp)
                        continue;
                }
                else
                {
                    var key = GameInfo.FormatKey(game.FormatType);
                    if (snapshot != null && snapshot.RanksAreLive && key != null && snapshot.TakenUtc >= game.EndedUtc + RankDelay
                        && snapshot.Ranks.TryGetValue(key, out var rank))
                    {
                        game.RankAfter = rank.Rank;
                        game.LegendAfter = rank.Legend > 0 ? rank.Legend : (int?)null;
                    }
                    else if (age < RankGiveUp)
                    {
                        continue;
                    }
                }
                game.AwaitingAfter = false;
                changed = true;
            }
            if (changed)
            {
                _store.SaveChanges();
                Changed?.Invoke();
            }
        }

        /// <summary>A meccs vége előtti utolsó olvasás (a meccs alatt a játék még a meccs előtti rangot és ratinget tárolja); null, ha nincs ilyen.</summary>
        private LiveSnapshot SnapshotBefore(GameRecord game)
        {
            var limit = game.EndedUtc.AddSeconds(-1);
            var oldest = game.StartedUtc.AddMinutes(-10);
            for (var i = _snapshots.Count - 1; i >= 0; i--)
            {
                if (_snapshots[i].TakenUtc <= limit)
                    return _snapshots[i].TakenUtc >= oldest ? _snapshots[i] : null;
            }
            return null;
        }

        /// <summary>A fájl új, teljes sorai az előző olvasás óta (a félig kiírt utolsó sor a következő körre marad).</summary>
        private IEnumerable<string> ReadNewLines(string file)
        {
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var buffer = new byte[ChunkBytes];
                while (true)
                {
                    stream.Seek(_offset, SeekOrigin.Begin);
                    var read = 0;
                    int n;
                    while (read < buffer.Length && (n = stream.Read(buffer, read, buffer.Length - read)) > 0)
                        read += n;
                    var end = read > 0 ? Array.LastIndexOf(buffer, (byte)'\n', read - 1, read) : -1;
                    if (read == 0 || end < 0)
                    {
                        // egyetlen sor sem fér a pufferbe (ilyen hosszú sor nincs a naplóban): átugorjuk, hogy ne akadjunk el
                        if (read == buffer.Length)
                            _offset += read;
                        yield break;
                    }
                    var text = Encoding.UTF8.GetString(buffer, 0, end + 1);
                    _offset += end + 1;
                    var start = 0;
                    while (start < text.Length)
                    {
                        var stop = text.IndexOf('\n', start);
                        if (stop < 0)
                            stop = text.Length;
                        var length = stop - start;
                        if (length > 0 && text[stop - 1] == '\r')
                            length--;
                        yield return text.Substring(start, length);
                        start = stop + 1;
                    }
                    if (read < buffer.Length)
                        yield break;
                }
            }
        }

        /// <returns>true, ha a meccs új, és számolt módban játszották.</returns>
        private bool Record(ParsedGame parsed, string logDir)
        {
            if (!GameInfo.IsCounted(parsed.GameType))
            {
                Log.Info($"Meccs vége ({parsed.GameType}): ezt a módot nem számoljuk.");
                return false;
            }
            var uid = Sha1(Path.GetFileName(logDir) + "|" + parsed.StartStamp);
            if (_store.Contains(uid))
                return false;

            var battlegrounds = GameInfo.IsBattlegrounds(parsed.GameType);
            // a Battlegrounds meccshez nem tartozik pakli (a Decks.log utolsó paklija egy korábbi meccsé)
            var deck = battlegrounds ? null : FindDeck(logDir, parsed.StartLocal);
            var game = new GameRecord
            {
                Uid = uid,
                StartedUtc = parsed.StartLocal.ToUniversalTime(),
                Duration = (int)Math.Min(65535, Math.Max(0, (parsed.EndLocal - parsed.StartLocal).TotalSeconds)),
                GameType = parsed.GameType,
                FormatType = parsed.FormatType,
                Result = parsed.Result,
                First = parsed.First,
                PlayerHero = parsed.PlayerHero,
                OpponentHero = parsed.OpponentHero,
                DeckId = deck?.DeckId ?? 0,
                DeckName = deck?.Name ?? "",
                Deckstring = deck?.Deckstring ?? "",
                Build = parsed.Build,
                Placement = parsed.Placement,
                HeroName = parsed.HeroName ?? "",
                // a nagyon régi meccs (pl. egy régi napló első beolvasása) csak a helyi listába kerül
                Uploaded = DateTime.Now - parsed.StartLocal > MaxUploadAge
            };

            // A meccs előtti rang / rating, és hogy várunk-e a meccs utánira (csak a most véget ért meccsnél van értelme).
            var before = SnapshotBefore(game);
            var sinceEnd = DateTime.UtcNow - game.EndedUtc;
            var justEnded = !game.Uploaded && sinceEnd < AwaitWindow && sinceEnd > TimeSpan.FromMinutes(-1);
            if (battlegrounds)
            {
                game.RatingBefore = GameInfo.IsDuos(game.GameType) ? before?.BgDuosRating : before?.BgRating;
                game.AwaitingAfter = justEnded;
                if (justEnded)
                    Interlocked.Exchange(ref _fastPollUntilTicks, (game.EndedUtc + BgFastPoll).Ticks);
            }
            else if (game.GameType == "GT_RANKED")
            {
                var key = GameInfo.FormatKey(game.FormatType);
                if (before != null && key != null && before.Ranks.TryGetValue(key, out var rank))
                {
                    game.RankBefore = rank.Rank;
                    game.LegendBefore = rank.Legend > 0 ? rank.Legend : (int?)null;
                }
                // a meccs utáni rang csak akkor jön meg, ha a rangok a meccseken kívül is olvashatók
                game.AwaitingAfter = justEnded && key != null && _snapshots.Count > 0 && _snapshots[_snapshots.Count - 1].RanksAreLive;
            }

            if (!_store.Add(game))
                return false;
            if (battlegrounds)
                Log.Info($"Meccs rögzítve: {GameInfo.ModeName(game.GameType, game.FormatType)}, {game.Placement}. hely, hős: "
                    + (game.HeroName.Length > 0 ? game.HeroName : game.PlayerHero)
                    + (game.RatingBefore != null ? $", rating előtte: {game.RatingBefore}" : ", a rating nem volt kiolvasható"));
            else
                Log.Info($"Meccs rögzítve: {GameInfo.ModeName(game.GameType, game.FormatType)}, {GameInfo.ResultName(game.Result)}, "
                    + $"{GameInfo.HeroClass(game.PlayerHero)} – {GameInfo.HeroClass(game.OpponentHero)}"
                    + (game.Deckstring.Length > 0 ? $", pakli: {(game.DeckName.Length > 0 ? game.DeckName : "névtelen")}" : ", pakli nélkül")
                    + (game.RankBefore != null ? ", rang: " + GameInfo.RankName(game.RankBefore, game.LegendBefore) : ""));
            return true;
        }

        /// <summary>A meccshez indított pakli: a Decks.log utolsó "… Game With Deck" blokkja a meccs kezdete előtt.</summary>
        private SavedDeck FindDeck(string logDir, DateTime gameStart)
        {
            try
            {
                var file = Path.Combine(logDir, DecksLog);
                if (!File.Exists(file))
                    return null;
                return FindDeck(HearthstoneLogs.ReadAllLines(file), _sessionStart, gameStart);
            }
            catch (Exception ex)
            {
                Log.Warn("Hiba a Decks.log olvasásakor: " + ex.Message);
                return null;
            }
        }

        internal static SavedDeck FindDeck(IEnumerable<string> lines, DateTime sessionStart, DateTime gameStart)
        {
            var clock = new LogClock(sessionStart);
            // a pakli választása mindig a meccs előtt van; pár másodperc ráhagyás a két napló órájának eltérésére
            var limit = gameStart.AddSeconds(5);
            SavedDeck found = null;
            var inGameBlock = false;
            string name = null;
            long deckId = 0;

            foreach (var raw in lines)
            {
                var m = DeckLine.Match(raw ?? "");
                if (!m.Success || !TimeSpan.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var time))
                    continue;
                if (clock.At(time) > limit)
                    break;
                var line = m.Groups[2].Value.Trim();
                if (line.StartsWith("### ", StringComparison.Ordinal) || line == "###")
                {
                    name = line.Length > 4 ? line.Substring(4).Trim() : "";
                    deckId = 0;
                }
                else if (line.StartsWith("# Deck ID:", StringComparison.OrdinalIgnoreCase))
                {
                    long.TryParse(line.Substring(10).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out deckId);
                }
                else if (line.StartsWith("#", StringComparison.Ordinal))
                {
                    // a pakli kód megjegyzés sorai
                }
                else if (Deckstring.IsMatch(line))
                {
                    if (inGameBlock)
                        found = new SavedDeck { Name = name ?? "", DeckId = deckId, Deckstring = line };
                    name = null;
                    deckId = 0;
                }
                else if (line.EndsWith(":", StringComparison.Ordinal))
                {
                    inGameBlock = line.IndexOf("Game With Deck", StringComparison.OrdinalIgnoreCase) >= 0;
                    name = null;
                    deckId = 0;
                }
            }
            return found;
        }

        /// <summary>A játék indításának ideje a naplómappa nevéből (Hearthstone_2026_11_24_16_11_58); ha nem olvasható ki, a fájl létrehozásából.</summary>
        private static DateTime SessionStart(string logDir, FileInfo powerLog)
        {
            var m = FolderStamp.Match(Path.GetFileName(logDir) ?? "");
            if (m.Success)
            {
                try
                {
                    return new DateTime(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value),
                        int.Parse(m.Groups[4].Value), int.Parse(m.Groups[5].Value), int.Parse(m.Groups[6].Value), DateTimeKind.Local);
                }
                catch (ArgumentException)
                {
                    // nem dátum: a fájl ideje marad
                }
            }
            return powerLog.CreationTime;
        }

        private static string Sha1(string text)
        {
            using (var sha = SHA1.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2")));
        }

        /// <summary>A még fel nem töltött meccsek elküldése, ha az alkalmazás össze van kötve. Hiba után pár percig nem próbálkozik újra.</summary>
        public async Task UploadPendingAsync()
        {
            if (DateTime.UtcNow < _nextUploadUtc)
                return;
            var hasGames = _store.HasUploadable;
            string ranksKey = null;
            Newtonsoft.Json.Linq.JObject ranks = null;
            lock (_lock)
            {
                // A rangok és ratingek állása a meccsekkel együtt megy fel; meccs nélkül akkor, ha változott (és épp nem várunk meccs utáni értékre).
                if (!_known.IsEmpty && _known.Key != _uploadedRanksKey && _store.Awaiting().Count == 0
                    && (hasGames || DateTime.UtcNow >= _nextRanksUploadUtc))
                {
                    ranks = HshuApiClient.RanksJson(_known);
                    ranksKey = _known.Key;
                }
            }
            if (!hasGames && ranks == null)
                return;
            var token = TokenStore.Unprotect(_settings.ProtectedToken);
            if (token == null)
                return;
            if (Interlocked.Exchange(ref _uploading, 1) == 1)
                return;
            try
            {
                while (true)
                {
                    var batch = _store.Pending(UploadBatch);
                    if (batch.Count == 0 && ranks == null)
                        break;
                    var result = await HshuApiClient.UploadGamesAsync(token, batch, ranks);
                    if (result.Status == ApiStatus.Ok || result.Status == ApiStatus.BadRequest)
                    {
                        if (ranks != null)
                        {
                            _uploadedRanksKey = ranksKey;
                            _nextRanksUploadUtc = DateTime.UtcNow + RanksOnlyInterval;
                            ranks = null;
                        }
                        if (result.Status == ApiStatus.Ok)
                            Log.Info(batch.Count > 0 ? $"Meccsek feltöltve: {batch.Count}." : "A rangok állása feltöltve.");
                        else
                            // hibásnak ítélt adat: újraküldve sem menne át, ezért nem próbáljuk tovább (a helyi listában megmarad)
                            Log.Warn($"A szerver nem fogadta el a meccseket ({batch.Count}): {result.Message}");
                        if (batch.Count > 0)
                        {
                            _store.MarkUploaded(batch);
                            Changed?.Invoke();
                        }
                        continue;
                    }
                    // leválasztott eszköz (ezt az összekötés ellenőrzése kezeli), hálózati vagy szerverhiba: később újra
                    Log.Warn($"A meccsek feltöltése nem sikerült ({result.Status}): {result.Message}");
                    _nextUploadUtc = DateTime.UtcNow + RetryDelay;
                    break;
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Hiba a meccsek feltöltésekor: " + ex.Message);
                _nextUploadUtc = DateTime.UtcNow + RetryDelay;
            }
            finally
            {
                Interlocked.Exchange(ref _uploading, 0);
            }
        }
    }
}
