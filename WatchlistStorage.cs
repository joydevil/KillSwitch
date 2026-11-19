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

        private static WatchData Load()
        {
            try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<WatchData>(File.ReadAllText(FilePath)) ?? new(); } catch { }
            return new();
        }

        private static void Save() { try { File.WriteAllText(FilePath, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true })); } catch { } }
        private static string Clean(string n) => TagStorage.NormalizeKey(n);

        public static bool IsWhitelisted(string name) => _data.Whitelist.Contains(Clean(name));
        public static bool IsWatched(string name) => _data.Watchlist.Contains(Clean(name));
        public static List<string> GetWatchedAll() => _data.Watchlist.ToList();

        public static void AddWhitelist(string name) { string k = Clean(name); _data.Watchlist.Remove(k); _data.Whitelist.Add(k); Save(); }
        public static void AddWatchlist(string name) { string k = Clean(name); _data.Whitelist.Remove(k); _data.Watchlist.Add(k); Save(); }
    }
}
