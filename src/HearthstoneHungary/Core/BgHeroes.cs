using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HearthstoneHungary.Core
{
    /// <summary>
    /// A Battlegrounds hősök neve és a megjelenések (skinek) alap hőse a HSHU-ról (api/app/bg_heroes.php), hogy egy hős minden
    /// megjelenése egy sorba kerüljön a statisztikában. Helyben tárolva: %AppData%\HearthstoneHungary\bg_heroes.json.
    /// Ha a lista nincs meg, a hős a játék naplójában látott néven és azonosítóval szerepel.
    /// </summary>
    internal sealed class BgHeroes
    {
        private const string FileName = "bg_heroes.json";
        private static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(7);

        /// <summary>Ismeretlen hős (új hős vagy megjelenés a játékban) esetén legfeljebb ilyen gyakran kérjük le újra a listát.</summary>
        private static readonly TimeSpan UnknownInterval = TimeSpan.FromDays(1);
        private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(1);
        private static readonly Regex SkinSuffix = new Regex(@"_SKIN_[A-Za-z0-9]+$", RegexOptions.Compiled);

        private readonly object _lock = new object();
        private Dictionary<string, string> _names = new Dictionary<string, string>(StringComparer.Ordinal);
        private Dictionary<string, string> _skins = new Dictionary<string, string>(StringComparer.Ordinal);
        private DateTime _fetchedUtc;
        private DateTime _lastTryUtc;
        private int _busy;

        /// <summary>Minden betöltéskor és frissítéskor nő: ebből látszik, hogy a nevek változhattak.</summary>
        public int Version { get; private set; }

        private static string FilePath => Path.Combine(AppSettings.DataDir, FileName);

        public static BgHeroes Load()
        {
            var heroes = new BgHeroes();
            try
            {
                if (File.Exists(FilePath))
                {
                    var json = JObject.Parse(File.ReadAllText(FilePath));
                    heroes.Fill(json);
                    heroes._fetchedUtc = json.Value<DateTime?>("fetched")?.ToUniversalTime() ?? default(DateTime);
                }
            }
            catch (Exception ex)
            {
                Log.Info("A Battlegrounds hősök listája nem tölthető be: " + ex.Message);
            }
            return heroes;
        }

        /// <summary>A hős alap azonosítója (a megjelenések a hősükhöz tartoznak).</summary>
        public string BaseId(string card)
        {
            if (string.IsNullOrEmpty(card))
                return "";
            lock (_lock)
            {
                if (_names.ContainsKey(card))
                    return card;
                if (_skins.TryGetValue(card, out var hero))
                    return hero;
            }
            return SkinSuffix.Replace(card, "");
        }

        /// <summary>A hős neve; ha a lista nem ismeri, a naplóban látott név, annak híján az azonosító.</summary>
        public string Name(string card, string logName)
        {
            var hero = BaseId(card);
            lock (_lock)
            {
                if (_names.TryGetValue(hero, out var name) && name.Length > 0)
                    return name;
            }
            return !string.IsNullOrEmpty(logName) ? logName : hero.Length > 0 ? hero : "Ismeretlen hős";
        }

        /// <param name="cards">A rögzített Battlegrounds meccsek hősei.</param>
        public bool IsRefreshDue(IEnumerable<string> cards)
        {
            var now = DateTime.UtcNow;
            lock (_lock)
            {
                if (now - _lastTryUtc < RetryInterval)
                    return false;
                var used = cards.Where(c => !string.IsNullOrEmpty(c)).Distinct().ToList();
                if (used.Count == 0)
                    return false;
                if (now - _fetchedUtc >= RefreshInterval)
                    return true;
                return now - _fetchedUtc >= UnknownInterval && used.Any(c => !_names.ContainsKey(c) && !_skins.ContainsKey(c));
            }
        }

        /// <returns>true, ha a lista frissült.</returns>
        public async Task<bool> RefreshAsync()
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1)
                return false;
            try
            {
                lock (_lock)
                    _lastTryUtc = DateTime.UtcNow;
                string body;
                using (var response = await Http.Client.GetAsync(HshuConfig.BgHeroesApiUrl).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
                var json = JObject.Parse(body);
                if (json.Value<bool?>("ok") != true || !Fill(json))
                    return false;
                lock (_lock)
                    _fetchedUtc = DateTime.UtcNow;
                Save();
                return true;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is JsonException)
            {
                // nem fontos: addig a naplóban látott nevek maradnak
                Log.Info("A Battlegrounds hősök listája most nem érhető el: " + ex.Message);
                return false;
            }
            catch (Exception ex)
            {
                Log.Warn("Hiba a Battlegrounds hősök listájának frissítésekor: " + ex.Message);
                return false;
            }
            finally
            {
                Volatile.Write(ref _busy, 0);
            }
        }

        private bool Fill(JObject json)
        {
            if (!(json["heroes"] is JObject heroes) || heroes.Count == 0)
                return false;
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var hero in heroes.Properties())
                names[hero.Name] = hero.Value.Type == JTokenType.String ? (string)hero.Value : "";
            var skins = new Dictionary<string, string>(StringComparer.Ordinal);
            if (json["skins"] is JObject list)
            {
                foreach (var skin in list.Properties())
                {
                    if (skin.Value.Type == JTokenType.String)
                        skins[skin.Name] = (string)skin.Value;
                }
            }
            lock (_lock)
            {
                _names = names;
                _skins = skins;
                Version++;
            }
            return true;
        }

        private void Save()
        {
            try
            {
                JObject json;
                lock (_lock)
                {
                    json = new JObject
                    {
                        ["fetched"] = _fetchedUtc,
                        ["heroes"] = JObject.FromObject(_names),
                        ["skins"] = JObject.FromObject(_skins),
                    };
                }
                Directory.CreateDirectory(AppSettings.DataDir);
                File.WriteAllText(FilePath, json.ToString(Formatting.None));
            }
            catch (Exception ex)
            {
                Log.Info("A Battlegrounds hősök listája nem menthető: " + ex.Message);
            }
        }
    }
}
