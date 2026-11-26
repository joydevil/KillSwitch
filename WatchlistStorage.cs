using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace KillSwitch
{
    public class WatchData
    {
        public HashSet<string> Whitelist { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Watchlist { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public static class WatchlistStorage
    {
        private static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "watchlist.json");
        private static WatchData _data = Load();

        private static string Clean(string n) => TagStorage.NormalizeKey(n).Trim(',', ' ', '"', '\'');

        private static WatchData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    var d = JsonSerializer.Deserialize<WatchData>(File.ReadAllText(FilePath)) ?? new();
                    d.Watchlist = new HashSet<string>(d.Watchlist.Select(Clean).Where(x => !string.IsNullOrEmpty(x)), StringComparer.OrdinalIgnoreCase);
                    d.Whitelist = new HashSet<string>(d.Whitelist.Select(Clean).Where(x => !string.IsNullOrEmpty(x)), StringComparer.OrdinalIgnoreCase);
                    return d;
                }
            }
            catch { }
            return new();
        }

        private static void Save() { try { File.WriteAllText(FilePath, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true })); } catch { } }

        public static bool IsWhitelisted(string name) => _data.Whitelist.Contains(Clean(name));
        public static bool IsWatched(string name) => _data.Watchlist.Contains(Clean(name));
        public static List<string> GetWatchedAll() => _data.Watchlist.ToList();

        public static void AddWhitelist(string name) { string k = Clean(name); _data.Watchlist.Remove(k); _data.Whitelist.Add(k); Save(); }
        public static void AddWatchlist(string name) { string k = Clean(name); if (string.IsNullOrEmpty(k)) return; _data.Whitelist.Remove(k); _data.Watchlist.Add(k); Save(); }
        public static void RemoveWatchlist(string name) { _data.Watchlist.Remove(Clean(name)); Save(); }
        public static void ClearWatchlist() { _data.Watchlist.Clear(); Save(); }
    }
}
