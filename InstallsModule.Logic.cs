using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Win32;

namespace KillSwitch
{
    public static partial class InstallsModule
    {
        private static List<InstalledItem> ScanRecentDrops(int minutesBack, CancellationToken token)
        {
            var list = new List<InstalledItem>();
            var cutoff = DateTime.Now.AddMinutes(-minutesBack);
            string[] watchDirs = {
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
            };

            string[] ignore = { "Microsoft", "Windows", "Packages", "Temp", "NVIDIA", "AMD", "Intel", "KillSwitch", "Google", "BraveSoftware" };

            foreach (var root in watchDirs.Where(Directory.Exists).Distinct())
            {
                if (token.IsCancellationRequested) break;
                try
                {
                    foreach (var dir in Directory.GetDirectories(root))
                    {
                        if (token.IsCancellationRequested) break;
                        var info = new DirectoryInfo(dir);
                        if (ignore.Any(ig => info.Name.Equals(ig, StringComparison.OrdinalIgnoreCase))) continue;
                        if (info.CreationTime >= cutoff || info.LastWriteTime >= cutoff)
                        {
                            DateTime latest = info.CreationTime > info.LastWriteTime ? info.CreationTime : info.LastWriteTime;
                            list.Add(new InstalledItem
                            {
                                Name = info.Name,
                                Publisher = dir,
                                ParsedDate = latest,
                                InstallDateStr = latest.ToString("dd.MM HH:mm:ss"),
                                UninstallCmd = dir,
                                RiskNote = "🚨 СВЕЖАК НА ДИСКЕ!"
                            });
                        }
                    }
                }
                catch { }
            }
            return list.OrderByDescending(x => x.ParsedDate).ToList();
        }

        private static List<InstalledItem> ScanInstalls(int limit, string fromStr, string toStr, CancellationToken token)
        {
            var list = new List<InstalledItem>();
            string[] roots = { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" };

            void ReadHive(RegistryKey baseKey)
            {
                foreach (var path in roots)
                {
                    if (token.IsCancellationRequested) return;
                    using var rk = baseKey.OpenSubKey(path);
                    if (rk == null) continue;
                    foreach (var sub in rk.GetSubKeyNames())
                    {
                        if (token.IsCancellationRequested) return;
                        using var appKey = rk.OpenSubKey(sub);
                        string? name = appKey?.GetValue("DisplayName")?.ToString();
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        string pub = appKey?.GetValue("Publisher")?.ToString() ?? "Неизвестный издатель";
                        string rawDate = appKey?.GetValue("InstallDate")?.ToString() ?? "";
                        DateTime dt = DateTime.MinValue;
                        if (DateTime.TryParseExact(rawDate, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)) dt = parsed;

                        bool isSusp = pub == "Неизвестный издатель" || (dt != DateTime.MinValue && (DateTime.Now - dt).TotalDays <= 1);
                        list.Add(new InstalledItem
                        {
                            Name = name, Publisher = pub, ParsedDate = dt,
                            InstallDateStr = dt == DateTime.MinValue ? "Нет даты" : dt.ToString("dd.MM.yyyy"),
                            UninstallCmd = appKey?.GetValue("UninstallString")?.ToString() ?? "",
                            RiskNote = isSusp ? "⚠️ Свежее / Без автора" : "Норма"
                        });
                    }
                }
            }
            ReadHive(Registry.LocalMachine);
            ReadHive(Registry.CurrentUser);
            return list.OrderByDescending(x => x.ParsedDate).Take(limit).ToList();
        }

        private static void PurgeProgram(InstalledItem item, MainWindow main)
        {
            string keyword = new string(item.Name.Split(' ').First().Where(char.IsLetterOrDigit).ToArray());
            if (keyword.Length >= 3)
            {
                foreach (var p in Process.GetProcesses().Where(p => p.ProcessName.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
                    try { p.Kill(true); main.Dispatcher.Invoke(() => main.LogConsole($"[KILL] Убит процесс: {p.ProcessName}")); } catch { }
            }

            // Если это папка свежака — сносим её целиком вместе со всем содержимым
            if (Directory.Exists(item.UninstallCmd))
            {
                try { Directory.Delete(item.UninstallCmd, true); main.Dispatcher.Invoke(() => main.LogConsole($"[NUKE] Снесена папка: {item.UninstallCmd}")); } catch { }
            }
            else if (!string.IsNullOrEmpty(item.UninstallCmd))
            {
                string silentCmd = item.UninstallCmd.Contains("msiexec", StringComparison.OrdinalIgnoreCase)
                    ? item.UninstallCmd.Replace("/I", "/X") + " /qn /norestart"
                    : item.UninstallCmd + " /S";
                try { Process.Start(new ProcessStartInfo("cmd.exe", $"/c {silentCmd}") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(12000); } catch { }
            }

            if (keyword.Length >= 3)
            {
                string[] dirs = {
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)
                };
                foreach (var baseDir in dirs.Where(Directory.Exists))
                {
                    foreach (var dir in Directory.GetDirectories(baseDir).Where(d => Path.GetFileName(d).Contains(keyword, StringComparison.OrdinalIgnoreCase)))
                    {
                        try { Directory.Delete(dir, true); main.Dispatcher.Invoke(() => main.LogConsole($"[CLEAN] Удалены хвосты: {dir}")); } catch { }
                    }
                }
            }
            main.Dispatcher.Invoke(() => main.LogConsole($"[PURGE] '{item.Name}' полностью вычищен с диска."));
        }
    }
}

