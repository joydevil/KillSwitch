using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace KillSwitch
{
    public class ProcItem
    {
        public int Pid { get; set; }
        public string Name { get; set; } = "";
        public string DisplayName { get; set; } = "";
        public string RamMb { get; set; } = "";
        public double RawRam { get; set; }
        public string Path { get; set; } = "";
        public string Risk { get; set; } = "";
        public string DetailedExplain { get; set; } = "";
        public string RoleExplain { get; set; } = "";
        public bool HasNetwork { get; set; }
        public bool IsGroup { get; set; }
        public List<ProcItem> Children { get; set; } = new();
        public string TagColor => HasNetwork ? "#0EA5E9" : TagStorage.Get(Name).ColorHex;
        public string UserNote => string.IsNullOrEmpty(TagStorage.Get(Name).Note)
            ? "Нет заметки" : $"📝 Заметка: {TagStorage.Get(Name).Note}";
    }

    public static partial class ProcessesModule
    {
        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtSuspendProcess(IntPtr processHandle);

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtResumeProcess(IntPtr processHandle);

        private static string DecodeProcessDetails(string cmdLine, Process p)
        {
            string title = "";
            try { title = p.MainWindowTitle?.Trim() ?? ""; } catch { }

            if (string.IsNullOrWhiteSpace(cmdLine))
                return !string.IsNullOrEmpty(title) ? $"🪟 Окно: {title}" : $"PID {p.Id} (фоновый/защищённый поток)";

            if (cmdLine.Contains("--type=renderer"))
            {
                if (cmdLine.Contains("--extension-process"))
                {
                    var mExt = Regex.Match(cmdLine, @"--extension-id=([a-zA-Z0-9]+)");
                    return mExt.Success ? $"🧩 Плагин/Расширение [{mExt.Groups[1].Value}]" : "🧩 Расширение / Плагин браузера";
                }
                if (cmdLine.Contains("--instant-process")) return "⚡ Предзагрузка новой вкладки";
                return !string.IsNullOrEmpty(title) ? $"🌐 Вкладка: {title}" : "🌐 Открытая вкладка / Веб-страница";
            }
            if (cmdLine.Contains("--type=gpu-process")) return "🎮 Видеодвижок (ускорение GPU / WebGL)";
            if (cmdLine.Contains("--type=utility"))
            {
                var mSub = Regex.Match(cmdLine, @"--utility-sub-type=([^\s""]+)");
                if (mSub.Success)
                {
                    string sub = mSub.Groups[1].Value.Split('.').Last();
                    return sub switch
                    {
                        "NetworkService" => "📡 Сетевой стек браузера (DNS/HTTPS)",
                        "AudioService" => "🔊 Аудио-движок вкладок",
                        "StorageService" => "💾 Хранилище кэша / IndexedDB",
                        "VideoCaptureService" => "📷 Захват видео / камеры",
                        _ => $"🔧 Служба браузера: {sub}"
                    };
                }
                return "🔧 Фоновая служба браузера";
            }
            if (cmdLine.Contains("--type=crashpad")) return "🛡️ Модуль отчётов о сбоях (Crashpad)";
            if (p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase))
            {
                var mSvc = Regex.Match(cmdLine, @"-s\s+([^\s""]+)");
                if (mSvc.Success) return $"⚙️ Служба Windows: {mSvc.Groups[1].Value}";
            }
            if (!string.IsNullOrEmpty(title)) return $"🪟 {title}";

            string cleanArgs = Regex.Replace(cmdLine, @"^""[^""]+""\s*|^[^\s]+\s*", "").Trim();
            if (!string.IsNullOrEmpty(cleanArgs))
                return $"⌨️ Аргументы: {(cleanArgs.Length > 68 ? cleanArgs.Substring(0, 68) + "..." : cleanArgs)}";

            return "Управляющий процесс (без аргументов)";
        }
        private static HashSet<int> GetActiveNetworkPids()
        {
            var pids = new HashSet<int>();
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", "/c netstat -ano")
                {
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                foreach (var line in p!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 5 && int.TryParse(parts.Last(), out int pid) && pid > 4)
                    {
                        string rem = parts.ElementAt(2);
                        if (!rem.StartsWith("127.0.0.1") && !rem.StartsWith("0.0.0.0") && !rem.StartsWith("[::") && !rem.StartsWith("*:*"))
                            pids.Add(pid);
                    }
                }
            }
            catch { }
            return pids;
        }

        private static List<ProcItem> ScanGroupedProcesses(CancellationToken token)
        {
            var netPids = GetActiveNetworkPids();
            var cmdMap = new Dictionary<int, string>();
            try
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"Get-CimInstance Win32_Process | ForEach-Object { Write-Output ($_.ProcessId.ToString() + '|' + $_.CommandLine) }\"") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 };
                using var ps = Process.Start(psi);
                foreach (var ln in ps!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    int sep = ln.IndexOf('|');
                    if (sep > 0 && int.TryParse(ln.Substring(0, sep), out int cpid)) cmdMap[cpid] = ln.Substring(sep + 1);
                }
            }
            catch { }

            var rawList = new List<ProcItem>();
            foreach (var p in Process.GetProcesses())
            {
                if (token.IsCancellationRequested) break;
                try
                {
                    string path = "Защищён ядром Windows";
                    try { path = p.MainModule?.FileName ?? path; } catch { }
                    double mb = Math.Round(p.WorkingSet64 / 1024.0 / 1024.0, 1);
                    bool hasNet = netPids.Contains(p.Id);
                    bool inAppData = path.Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase) || path.Contains(@"\Temp\", StringComparison.OrdinalIgnoreCase);
                    bool fakeSys = (p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                        && !path.Contains(@"\Windows\", StringComparison.OrdinalIgnoreCase) && path != "Защищён ядром Windows";

                    string baseRisk = fakeSys ? "🚨 ПОДМЕНА!" : (inAppData ? "⚠️ AppData" : "Норма");
                    string risk = hasNet ? $"🌐 СЕТЬ | {baseRisk}" : baseRisk;
                    string explain = fakeSys ? "КРИТИЧЕСКАЯ ТРЕВОГА: Маскировка под системный процесс!"
                        : (inAppData ? "ПОЯСНЕНИЕ: Запуск из пользовательской папки AppData." : "Штатный процесс из системной или стандартной директории.");

                    cmdMap.TryGetValue(p.Id, out string? cmd);
                    string role = DecodeProcessDetails(cmd ?? "", p);
                    rawList.Add(new ProcItem
                    {
                        Pid = p.Id, Name = p.ProcessName, DisplayName = $"{p.ProcessName}.exe ({role})",
                        RamMb = $"{mb} МБ", RawRam = mb, Path = path, Risk = risk, DetailedExplain = explain, RoleExplain = role, HasNetwork = hasNet
                    });
                }
                catch { }
            }

            var grouped = new List<ProcItem>();
            var orderedGroups = rawList.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(g => g.Any(x => x.HasNetwork)).ThenByDescending(g => g.Sum(x => x.RawRam));
            foreach (var g in orderedGroups)
            {
                var items = g.OrderByDescending(x => x.HasNetwork).ThenByDescending(x => x.RawRam).ToList();
                var mainItem = items.First();
                double totalRam = Math.Round(items.Sum(x => x.RawRam), 1);
                bool groupNet = items.Any(x => x.HasNetwork);
                if (items.Count > 1)
                {
                    string grpRisk = groupNet ? $"🌐 СЕТЬ ({items.Count(x => x.HasNetwork)}) | {mainItem.Risk.Replace("🌐 СЕТЬ | ", "")}" : mainItem.Risk;
                    grouped.Add(new ProcItem
                    {
                        Pid = mainItem.Pid, Name = mainItem.Name, DisplayName = $"▶ {mainItem.Name}.exe [{items.Count} проц.]",
                        RamMb = $"{totalRam} МБ", RawRam = totalRam, Path = mainItem.Path, Risk = grpRisk, HasNetwork = groupNet,
                        DetailedExplain = mainItem.DetailedExplain, RoleExplain = $"Группа из {items.Count} процессов. Двойной клик — развернуть.",
                        IsGroup = true, Children = items
                    });
                }
                else { mainItem.DisplayName = $"{mainItem.Name}.exe"; grouped.Add(mainItem); }
            }
            return grouped;
        }
        private static string GetProcessConnection(int pid, out string? firstRemoteIp)
        {
            firstRemoteIp = null;
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", $"/c netstat -ano | findstr {pid}")
                {
                    RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                var lines = p!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var remoteList = new List<string>();
                foreach (var line in lines)
                {
                    var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 5 && parts.ElementAt(4) == pid.ToString())
                    {
                        string proto = parts.ElementAt(0), remote = parts.ElementAt(2), state = parts.ElementAt(3);
                        if (!remote.StartsWith("127.0.0.1") && !remote.StartsWith("0.0.0.0") && !remote.StartsWith("[::") && !remote.StartsWith("*:*"))
                        {
                            remoteList.Add($"{proto} -> {remote} [{state}]");
                            if (firstRemoteIp == null)
                            {
                                int colon = remote.LastIndexOf(':');
                                if (colon > 0) firstRemoteIp = remote.Substring(0, colon);
                            }
                        }
                    }
                }
                return remoteList.Count > 0 ? string.Join("\n", remoteList.Distinct().Take(6)) : "Нет активных внешних соединений";
            }
            catch { return "Не удалось прочитать сокеты"; }
        }

        private static void RunPingTest(string ip, Action<string> log)
        {
            using var ping = new Ping();
            int ok = 0; long sum = 0;
            for (int i = 1; i <= 4; i++)
            {
                try
                {
                    var reply = ping.Send(ip, 1500);
                    if (reply.Status == IPStatus.Success)
                    {
                        ok++; sum += reply.RoundtripTime;
                        log($"Пакет #{i}: ответ от {reply.Address} | время={reply.RoundtripTime} мс | TTL={reply.Options?.Ttl}");
                    }
                    else log($"Пакет #{i}: {reply.Status}");
                }
                catch (Exception ex) { log($"Пакет #{i}: ошибка ({ex.Message})"); }
                Thread.Sleep(250);
            }
            log(ok > 0 ? $"✅ Итог: доставлено {ok}/4, средний пинг = {sum / ok} мс" : "❌ Узел не отвечает на ICMP-запросы.");
        }

        private static void RunTraceRoute(string ip, Action<string> log)
        {
            using var ping = new Ping();
            var buf = new byte[32];
            for (int ttl = 1; ttl <= 15; ttl++)
            {
                var opts = new PingOptions(ttl, true);
                var sw = Stopwatch.StartNew();
                var reply = ping.Send(ip, 1200, buf, opts);
                sw.Stop();
                log($"Узел {ttl:D2}: {reply.Address?.ToString() ?? "*",-16} | {sw.ElapsedMilliseconds} мс | {reply.Status}");
                if (reply.Status == IPStatus.Success) { log("✅ Маршрут до конечного узла построен."); break; }
            }
        }

        public static void ToggleFreeze(int pid, bool freeze, MainWindow main)
        {
            try
            {
                var p = Process.GetProcessById(pid);
                if (freeze) NtSuspendProcess(p.Handle); else NtResumeProcess(p.Handle);
                main.LogConsole(freeze ? $"[FREEZE] PID={pid} заморожен." : $"[RESUME] PID={pid} разморожен.");
            }
            catch (Exception ex) { main.LogConsole($"[ERR] {ex.Message}"); }
        }

        public static string ExportDevOpsReport(ProcItem item)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"=== DEVOPS ДОСЬЕ: {item.Name} (PID: {item.Pid}) ===");
            sb.AppendLine($"Заметка: {item.UserNote}\nРоль: {item.RoleExplain}\nПуть: {item.Path}\nСтатус: {item.DetailedExplain}\n\n--- СЕТЕВЫЕ СОЕДИНЕНИЯ ---");
            sb.AppendLine(GetProcessConnection(item.Pid, out _));
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"Report_{item.Name}_{item.Pid}.txt");
            File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
            return file;
        }
    }
}
