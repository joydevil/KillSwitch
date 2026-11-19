using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace KillSwitch
{
    public class AppTagInfo
    {
        public string ColorHex { get; set; } = "Transparent";
        public string Note { get; set; } = "";
    }

    public static class TagStorage
    {
        private static readonly string FilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tags.json");
        private static Dictionary<string, AppTagInfo> _cache = Load();

        private static Dictionary<string, AppTagInfo> Load()
        {
            try
            {
                if (File.Exists(FilePath))
                    return JsonSerializer.Deserialize<Dictionary<string, AppTagInfo>>(File.ReadAllText(FilePath)) ?? new(StringComparer.OrdinalIgnoreCase);
            }
            catch { }
            return new(StringComparer.OrdinalIgnoreCase);
        }

        private static void Save()
        {
            try { File.WriteAllText(FilePath, JsonSerializer.Serialize(_cache, new JsonSerializerOptions { WriteIndented = true })); } catch { }
        }

        public static string NormalizeKey(string rawName)
        {
            var clean = rawName.Replace(".exe", "", StringComparison.OrdinalIgnoreCase).Split('(').First().Trim();
            return clean.Split(' ').First().Trim();
        }

        public static AppTagInfo Get(string rawName)
        {
            string key = NormalizeKey(rawName);
            return _cache.TryGetValue(key, out var info) ? info : new AppTagInfo();
        }

        public static void SetColor(string rawName, string hex)
        {
            string key = NormalizeKey(rawName);
            if (!_cache.ContainsKey(key)) _cache[key] = new AppTagInfo();
            _cache[key].ColorHex = hex;
            Save();
        }

        public static void SetNote(string rawName, string note)
        {
            string key = NormalizeKey(rawName);
            if (!_cache.ContainsKey(key)) _cache[key] = new AppTagInfo();
            _cache[key].Note = note;
            Save();
        }
    }
}



