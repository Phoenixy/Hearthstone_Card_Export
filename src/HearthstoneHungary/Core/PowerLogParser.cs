using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace HearthstoneHungary.Core
{
    /// <summary>
    /// A naplósorok órája (a naplóban csak óra:perc:másodperc van) dátummal együtt: a kezdőnaptól indul, és éjfél után a következő napra lép.
    /// </summary>
    internal sealed class LogClock
    {
        private static readonly TimeSpan Rollover = TimeSpan.FromHours(12);
        private readonly DateTime _startDate;
        private TimeSpan _last;
        private int _days;

        /// <param name="sessionStart">A játék indításának helyi ideje (a naplómappa nevéből).</param>
        public LogClock(DateTime sessionStart)
        {
            _startDate = sessionStart.Date;
            _last = sessionStart.TimeOfDay;
        }

        /// <summary>A sor helyi ideje. A sorokat időrendben kell adni.</summary>
        public DateTime At(TimeSpan timeOfDay)
        {
            if (timeOfDay < _last - Rollover)
                _days++;
            _last = timeOfDay;
            return _startDate.AddDays(_days) + timeOfDay;
        }
    }

    /// <summary>A Power.log egy befejezett meccse, még pakli nélkül.</summary>
    internal sealed class ParsedGame
    {
        /// <summary>A CREATE_GAME sor időbélyege, ahogy a naplóban áll (a meccs azonosítójához).</summary>
        public string StartStamp;
        public DateTime StartLocal;
        public DateTime EndLocal;
        public string GameType;
        public string FormatType;
        public int Build;
        public string Result;
        public bool? First;
        public string PlayerHero;
        public string OpponentHero;
        public string PlayerName;

        /// <summary>Battlegrounds: a helyezés (1-8, Duosban a csapaté: 1-4); más módban 0.</summary>
        public int Placement;

        /// <summary>Battlegrounds: a hős neve, ahogy a napló kiírja (a játék nyelvén, megjelenésnél annak a neve); lehet üres.</summary>
        public string HeroName;
    }

    /// <summary>
    /// A Hearthstone Power.log olvasása: a meccs módja, a két hős és az eredmény. Csak a GameState sorait nézi
    /// (a PowerTaskList ugyanezt késleltetve megismétli):
    ///
    ///   D 16:13:34.8693380 GameState.DebugPrintPower() - CREATE_GAME
    ///   D 16:13:34.8693380 GameState.DebugPrintPower() -     Player EntityID=2 PlayerID=1 GameAccountId=[hi=… lo=…]
    ///   D 16:13:34.8693380 GameState.DebugPrintPower() -         tag=HERO_ENTITY value=68
    ///   D 16:13:34.8693380 GameState.DebugPrintPower() - FULL_ENTITY - Creating ID=68 CardID=HERO_01u
    ///   D 16:13:34.8693380 GameState.DebugPrintGame() - GameType=GT_RANKED
    ///   D 16:13:34.8693380 GameState.DebugPrintGame() - PlayerID=1, PlayerName=UNKNOWN HUMAN PLAYER
    ///   D 16:13:34.8693380 GameState.DebugPrintGame() - PlayerID=2, PlayerName=Név#1234
    ///   D 16:21:14.6276173 GameState.DebugPrintPower() - TAG_CHANGE Entity=Név#1234 tag=PLAYSTATE value=LOST
    ///   D 16:21:14.6276173 GameState.DebugPrintPower() - TAG_CHANGE Entity=GameEntity tag=STATE value=COMPLETE
    ///
    /// A saját játékos az, akinek a neve a meccs elején ismert (az ellenfélé ekkor még "UNKNOWN HUMAN PLAYER").
    ///
    /// Battlegrounds (GameType=GT_BATTLEGROUNDS, GT_BATTLEGROUNDS_DUO): a másik "játékos" a kocsma (GameAccountId=[hi=0 lo=0]), a saját hős
    /// a hősválasztás után lesz a játékos HERO_ENTITY-je, a helyezés pedig a hős PLAYER_LEADERBOARD_PLACE címkéje (az utolsó értéke a végeredmény):
    ///
    ///   D 13:17:54.2795495 GameState.DebugPrintPower() -     Player EntityID=14 PlayerID=5 GameAccountId=[hi=144115198130930503 lo=38593682]
    ///   D 13:18:11.0621247 GameState.DebugPrintPower() -     TAG_CHANGE Entity=Név#1234 tag=HERO_ENTITY value=93
    ///   D 13:27:06.7498178 GameState.DebugPrintPower() - TAG_CHANGE Entity=[entityName=Millhouse Manastorm id=93 zone=PLAY zonePos=0 cardId=TB_BaconShop_HERO_49 player=5] tag=PLAYER_LEADERBOARD_PLACE value=1
    /// </summary>
    internal sealed class PowerLogParser
    {
        private const string UnknownPlayer = "UNKNOWN HUMAN PLAYER";

        private static readonly Regex Line = new Regex(
            @"^[A-Z] (\d{1,2}:\d{2}:\d{2}(?:\.\d+)?) GameState\.DebugPrint(Power|Game)\(\) - (.*)$", RegexOptions.Compiled);
        private static readonly Regex PlayerEntity = new Regex(@"^Player EntityID=(\d+) PlayerID=(\d+)(?: GameAccountId=\[hi=\d+ lo=(\d+)\])?", RegexOptions.Compiled);
        private static readonly Regex FullEntity = new Regex(@"^FULL_ENTITY - Creating ID=(\d+) CardID=(\S*)", RegexOptions.Compiled);
        private static readonly Regex UpdatedEntity = new Regex(@"^(?:FULL_ENTITY|SHOW_ENTITY|CHANGE_ENTITY) - Updating Entity=(.+) CardID=(\S*)", RegexOptions.Compiled);
        private static readonly Regex Bracket = new Regex(@"^\[entityName=(.*?) id=(\d+) zone=\S+ zonePos=-?\d+ cardId=(\S*) player=(\d+)\]$", RegexOptions.Compiled);
        private static readonly Regex HeroEntity = new Regex(@"^tag=HERO_ENTITY value=(\d+)", RegexOptions.Compiled);
        private static readonly Regex TagChange = new Regex(@"^TAG_CHANGE Entity=(.+) tag=(\w+) value=(\w+)", RegexOptions.Compiled);
        private static readonly Regex PlayerName = new Regex(@"^PlayerID=(\d+), PlayerName=(.*)$", RegexOptions.Compiled);

        private readonly LogClock _clock;
        private readonly HashSet<string> _knownNames;
        private Game _game;
        private int _blockPlayer;
        private string _blockEntity;
        private bool _spectating;

        /// <param name="knownPlayerNames">A saját BattleTag(ek), ha ismert: újracsatlakozás után a napló mindkét nevet kiírja, ilyenkor ebből derül ki, melyik a saját.</param>
        public PowerLogParser(DateTime sessionStart, IEnumerable<string> knownPlayerNames = null)
        {
            _clock = new LogClock(sessionStart);
            _knownNames = new HashSet<string>(knownPlayerNames ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        private sealed class Game
        {
            public string StartStamp;
            public DateTime StartLocal;
            public string GameType;
            public string FormatType;
            public int Build;
            public readonly Dictionary<string, int> EntityPlayer = new Dictionary<string, int>();
            public readonly Dictionary<int, string> HeroEntity = new Dictionary<int, string>();
            public readonly Dictionary<string, string> EntityCard = new Dictionary<string, string>();
            public readonly Dictionary<int, string> Names = new Dictionary<int, string>();
            public readonly List<KeyValuePair<string, string>> PlayStates = new List<KeyValuePair<string, string>>();
            public string FirstEntity;

            // Battlegrounds
            /// <summary>Valódi fiókhoz tartozó játékosok (a kocsma GameAccountId-ja 0).</summary>
            public readonly HashSet<int> RealPlayers = new HashSet<int>();
            /// <summary>A játékos mostani hőse (a HERO_ENTITY utolsó értéke).</summary>
            public readonly Dictionary<int, string> CurrentHero = new Dictionary<int, string>();
            /// <summary>A hős lapok (a CardID-ben "HERO") kártyaazonosítója, neve és gazdája entitásonként.</summary>
            public readonly Dictionary<string, string> BgCard = new Dictionary<string, string>();
            public readonly Dictionary<string, string> BgName = new Dictionary<string, string>();
            public readonly Dictionary<string, int> BgController = new Dictionary<string, int>();
            public readonly Dictionary<string, int> Places = new Dictionary<string, int>();
            /// <summary>Játékosonként az az entitás, amelyiknek utoljára változott a helyezése.</summary>
            public readonly Dictionary<int, string> LastPlaced = new Dictionary<int, string>();
        }

        /// <summary>Folyamatban van-e meccs (a napló eddig olvasott része szerint).</summary>
        public bool InGame => _game != null;

        /// <summary>A folyamatban lévő meccs játékmódja (pl. GT_RANKED), vagy null.</summary>
        public string CurrentGameType => _game?.GameType;

        /// <summary>A folyamatban lévő meccs kezdete (helyi idő), vagy null.</summary>
        public DateTime? CurrentGameStart => _game?.StartLocal;

        /// <summary>Egy naplósor feldolgozása. Befejezett (és értelmezhető) meccsnél a meccset adja vissza, különben null-t.</summary>
        public ParsedGame Feed(string line)
        {
            if (string.IsNullOrEmpty(line))
                return null;
            if (line.IndexOf("GameState.DebugPrint", StringComparison.Ordinal) < 0)
            {
                // Mások meccsének nézése közben a napló ugyanúgy íródik: ezeket nem számoljuk.
                if (line.IndexOf("Begin Spectating", StringComparison.Ordinal) >= 0)
                {
                    _spectating = true;
                    _game = null;
                }
                else if (line.IndexOf("End Spectator", StringComparison.Ordinal) >= 0)
                {
                    _spectating = false;
                    _game = null;
                }
                return null;
            }
            var m = Line.Match(line);
            if (!m.Success || !TimeSpan.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, out var time))
                return null;
            var when = _clock.At(time);
            var text = m.Groups[3].Value.Trim();

            if (m.Groups[2].Value == "Game")
            {
                ReadGameInfo(text);
                return null;
            }
            if (text == "CREATE_GAME")
            {
                _game = _spectating ? null : new Game { StartStamp = m.Groups[1].Value, StartLocal = when };
                _blockPlayer = 0;
                _blockEntity = null;
                return null;
            }
            if (_game == null)
                return null;

            if (text.StartsWith("tag=", StringComparison.Ordinal))
            {
                Match hero;
                if (_blockPlayer > 0 && (hero = HeroEntity.Match(text)).Success)
                    _game.HeroEntity[_blockPlayer] = hero.Groups[1].Value;
                else if (_blockEntity != null)
                    ReadEntityTag(_game, _blockEntity, text);
                return null;
            }
            _blockPlayer = 0;
            _blockEntity = null;

            Match match;
            if ((match = PlayerEntity.Match(text)).Success)
            {
                _blockPlayer = int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
                _game.EntityPlayer[match.Groups[1].Value] = _blockPlayer;
                if (match.Groups[3].Success && match.Groups[3].Value.TrimStart('0').Length > 0)
                    _game.RealPlayers.Add(_blockPlayer);
            }
            else if (text.StartsWith("FULL_ENTITY - Creating", StringComparison.Ordinal))
            {
                if ((match = FullEntity.Match(text)).Success)
                {
                    var id = match.Groups[1].Value;
                    var card = match.Groups[2].Value;
                    // a két kezdő hős lapja (ebből lesz a kaszt)
                    if (_game.HeroEntity.ContainsValue(id) && !_game.EntityCard.ContainsKey(id))
                        _game.EntityCard[id] = card;
                    // Battlegrounds: a hős lapok (a helyezésük a blokk címkéi között is jöhet)
                    if (IsHeroCard(card))
                    {
                        _game.BgCard[id] = card;
                        _blockEntity = id;
                    }
                }
            }
            else if (text.IndexOf(" - Updating Entity=", StringComparison.Ordinal) > 0)
            {
                // felfedett vagy átalakult hős lap (Battlegrounds)
                if ((match = UpdatedEntity.Match(text)).Success && IsHeroCard(match.Groups[2].Value))
                {
                    var id = EntityId(_game, match.Groups[1].Value);
                    if (id != null)
                    {
                        _game.BgCard[id] = match.Groups[2].Value;
                        _blockEntity = id;
                    }
                }
            }
            else if (text.StartsWith("TAG_CHANGE", StringComparison.Ordinal) && (match = TagChange.Match(text)).Success)
            {
                var entity = match.Groups[1].Value;
                var tag = match.Groups[2].Value;
                var value = match.Groups[3].Value;
                if (tag == "PLAYSTATE" && (value == "WON" || value == "LOST" || value == "TIED"))
                    _game.PlayStates.Add(new KeyValuePair<string, string>(entity, value));
                else if (tag == "FIRST_PLAYER" && value == "1")
                    _game.FirstEntity = entity;
                else if (tag == "HERO_ENTITY")
                {
                    var player = PlayerOf(_game, entity);
                    if (player != 0)
                        _game.CurrentHero[player] = value;
                }
                else if (tag == "PLAYER_LEADERBOARD_PLACE")
                {
                    var id = EntityId(_game, entity);
                    if (id != null && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var place))
                        SetPlace(_game, id, place);
                }
                else if (tag == "STATE" && value == "COMPLETE" && (entity == "GameEntity" || entity == "1"))
                {
                    var finished = Finish(_game, when);
                    _game = null;
                    return finished;
                }
            }
            return null;
        }

        private void ReadGameInfo(string text)
        {
            if (_game == null)
                return;
            Match match;
            if (text.StartsWith("GameType=", StringComparison.Ordinal))
                _game.GameType = text.Substring(9).Trim();
            else if (text.StartsWith("FormatType=", StringComparison.Ordinal))
                _game.FormatType = text.Substring(11).Trim();
            else if (text.StartsWith("BuildNumber=", StringComparison.Ordinal))
                int.TryParse(text.Substring(12).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out _game.Build);
            else if ((match = PlayerName.Match(text)).Success)
                _game.Names[int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)] = match.Groups[2].Value.Trim();
        }

        /// <summary>Battlegrounds módok (a baráti és a gép elleni változat is ezzel kezdődik).</summary>
        private static bool IsBattlegrounds(string gameType) => gameType != null && gameType.StartsWith("GT_BATTLEGROUNDS", StringComparison.Ordinal);

        /// <summary>Hős lap-e (Battlegrounds hősök: TB_BaconShop_HERO_49, BG20_HERO_101, megjelenésnél …_SKIN_A).</summary>
        private static bool IsHeroCard(string cardId) => cardId != null && cardId.IndexOf("HERO", StringComparison.Ordinal) >= 0;

        /// <summary>Az Entity= értékből az entitás száma: lehet maga a szám, vagy [entityName=… id=93 … cardId=… player=5]. A hős lapok nevét és gazdáját is megjegyzi.</summary>
        private static string EntityId(Game game, string entity)
        {
            if (entity.Length == 0)
                return null;
            if (entity[0] != '[')
                return char.IsDigit(entity[0]) && entity.All(char.IsDigit) ? entity : null;
            var m = Bracket.Match(entity);
            if (!m.Success)
                return null;
            var id = m.Groups[2].Value;
            if (IsHeroCard(m.Groups[3].Value))
            {
                game.BgCard[id] = m.Groups[3].Value;
                game.BgName[id] = m.Groups[1].Value;
                game.BgController[id] = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            }
            return id;
        }

        /// <summary>Egy entitás blokkjának (FULL_ENTITY, SHOW_ENTITY) címkéje: a hős helyezése és gazdája.</summary>
        private static void ReadEntityTag(Game game, string id, string text)
        {
            const string place = "tag=PLAYER_LEADERBOARD_PLACE value=";
            const string controller = "tag=CONTROLLER value=";
            int value;
            if (text.StartsWith(place, StringComparison.Ordinal))
            {
                if (int.TryParse(text.Substring(place.Length).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    SetPlace(game, id, value);
            }
            else if (text.StartsWith(controller, StringComparison.Ordinal))
            {
                if (int.TryParse(text.Substring(controller.Length).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                    game.BgController[id] = value;
            }
        }

        private static void SetPlace(Game game, string id, int place)
        {
            game.Places[id] = place;
            if (game.BgController.TryGetValue(id, out var player))
                game.LastPlaced[player] = id;
        }

        /// <summary>Az Entity= érték melyik játékosé (a játékos-entitás száma vagy a neve); 0, ha egyiké sem.</summary>
        private static int PlayerOf(Game game, string entity)
        {
            if (game.EntityPlayer.TryGetValue(entity, out var id))
                return id;
            foreach (var name in game.Names)
            {
                if (string.Equals(name.Value, entity, StringComparison.Ordinal))
                    return name.Key;
            }
            return 0;
        }

        /// <summary>Befejezett Battlegrounds meccs: a saját hős és a helyezés. null, ha nem derül ki a helyezés.</summary>
        private ParsedGame FinishBattlegrounds(Game game, DateTime end)
        {
            // a saját játékos az egyetlen valódi fiók (a másik a kocsma); ha ez nem dönt, a név alapján
            var local = game.RealPlayers.Count == 1 ? game.RealPlayers.First() : FindLocalPlayer(game);
            if (local == 0)
                return null;

            // a hős: a játékos mostani hőse; ha annak nincs helyezése (vagy még a hősválasztás előtti helykitöltő), az utoljára helyezést kapott saját hős
            string hero = null;
            if ((game.CurrentHero.TryGetValue(local, out var current) || game.HeroEntity.TryGetValue(local, out current)) && game.Places.ContainsKey(current))
                hero = current;
            if (hero == null && game.LastPlaced.TryGetValue(local, out var placed))
                hero = placed;
            if (hero == null || !game.Places.TryGetValue(hero, out var place) || place < 1 || place > 8)
                return null;
            game.BgCard.TryGetValue(hero, out var card);
            game.BgName.TryGetValue(hero, out var heroName);
            game.Names.TryGetValue(local, out var localName);
            var duo = game.GameType.IndexOf("DUO", StringComparison.Ordinal) >= 0;
            return new ParsedGame
            {
                StartStamp = game.StartStamp,
                StartLocal = game.StartLocal,
                EndLocal = end < game.StartLocal ? game.StartLocal : end,
                GameType = game.GameType,
                FormatType = game.FormatType ?? "",
                Build = game.Build,
                Result = place <= (duo ? 2 : 4) ? "win" : "loss",
                First = null,
                PlayerHero = card ?? "",
                OpponentHero = "",
                PlayerName = localName ?? "",
                Placement = place,
                HeroName = heroName ?? ""
            };
        }

        private ParsedGame Finish(Game game, DateTime end)
        {
            if (IsBattlegrounds(game.GameType))
                return FinishBattlegrounds(game, end);
            var local = FindLocalPlayer(game);
            if (local == 0 || string.IsNullOrEmpty(game.GameType))
                return null;
            var localName = game.Names[local];

            // A saját eredmény; ha csak az ellenfélé van meg, annak a fordítottja.
            string own = null, other = null;
            foreach (var state in game.PlayStates)
            {
                if (IsPlayer(game, state.Key, local, localName))
                    own = state.Value;
                else
                    other = state.Value;
            }
            if (own == null && other != null)
                own = other == "WON" ? "LOST" : other == "LOST" ? "WON" : "TIED";
            if (own == null)
                return null;

            var opponent = game.Names.Keys.FirstOrDefault(id => id != local);
            return new ParsedGame
            {
                StartStamp = game.StartStamp,
                StartLocal = game.StartLocal,
                EndLocal = end < game.StartLocal ? game.StartLocal : end,
                GameType = game.GameType,
                FormatType = game.FormatType ?? "",
                Build = game.Build,
                Result = own == "WON" ? "win" : own == "LOST" ? "loss" : "tie",
                First = game.FirstEntity == null ? (bool?)null : IsPlayer(game, game.FirstEntity, local, localName),
                PlayerHero = HeroCard(game, local),
                OpponentHero = HeroCard(game, opponent),
                PlayerName = localName
            };
        }

        /// <summary>A saját játékos PlayerID-je, vagy 0, ha nem dönthető el (pl. gép elleni meccs: az úgysem számít).</summary>
        private int FindLocalPlayer(Game game)
        {
            if (game.Names.Count != 2)
                return 0;
            var known = game.Names.Where(n => n.Value.Length > 0 && n.Value != UnknownPlayer).ToList();
            if (known.Count == 1)
                return known[0].Key;
            var mine = known.Where(n => _knownNames.Contains(n.Value)).ToList();
            return mine.Count == 1 ? mine[0].Key : 0;
        }

        /// <summary>Az Entity= érték a megadott játékosé-e: lehet a neve vagy a játékos-entitás száma.</summary>
        private static bool IsPlayer(Game game, string entity, int player, string playerName)
        {
            if (game.EntityPlayer.TryGetValue(entity, out var id))
                return id == player;
            return string.Equals(entity, playerName, StringComparison.Ordinal);
        }

        private static string HeroCard(Game game, int player)
        {
            return game.HeroEntity.TryGetValue(player, out var entity) && game.EntityCard.TryGetValue(entity, out var card) ? card : "";
        }
    }
}
