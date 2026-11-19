using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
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
        public bool IsGroup { get; set; }
        public List<ProcItem> Children { get; set; } = new();
        public string TagColor => TagStorage.Get(Name).ColorHex;
        public string UserNote => string.IsNullOrEmpty(TagStorage.Get(Name).Note) ? "Нет заметки" : $"📝 Заметка: {TagStorage.Get(Name).Note}";
    }

    public static partial class ProcessesModule
    {
        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtSuspendProcess(IntPtr processHandle);

        [DllImport("ntdll.dll", SetLastError = true)]
        private static extern int NtResumeProcess(IntPtr processHandle);

        private static string GetBrowserRole(string cmdLine, string procName)
        {
            if (string.IsNullOrWhiteSpace(cmdLine)) return "Основной процесс приложения.";
            if (cmdLine.Contains("--type=renderer")) return cmdLine.Contains("--extension-process") ? "🧩 Расширение / Плагин браузера" : "🌐 Открытая вкладка / Веб-страница";
            if (cmdLine.Contains("--type=gpu-process")) return "🎮 Видеодвижок (ускорение GPU)";
            if (cmdLine.Contains("--type=utility")) return "📡 Сетевая / Аудио служба браузера";
            if (cmdLine.Contains("--type=crashpad")) return "🛡️ Модуль отчётов о сбоях";
            if (procName.Equals("svchost", StringComparison.OrdinalIgnoreCase))
            {
                int idx = cmdLine.IndexOf("-s ", StringComparison.OrdinalIgnoreCase);
                if (idx > 0) return $"⚙️ Служба Windows: {cmdLine.Substring(idx + 3).Split(' ').FirstOrDefault()}";
            }
            return "Главное окно / Управляющий процесс";
        }

        private static List<ProcItem> ScanGroupedProcesses(CancellationToken token)
        {
            var cmdMap = new Dictionary<int, string>();
            try
            {
                using var searcher = new ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process");
                foreach (ManagementObject obj in searcher.Get())
                {
                    if (token.IsCancellationRequested) break;
                    cmdMap[Convert.ToInt32(obj["ProcessId"])] = obj["CommandLine"]?.ToString() ?? "";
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

                    bool inAppData = path.Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase) || path.Contains(@"\Temp\", StringComparison.OrdinalIgnoreCase);
                    bool fakeSys = (p.ProcessName.Equals("svchost", StringComparison.OrdinalIgnoreCase) || p.ProcessName.Equals("explorer", StringComparison.OrdinalIgnoreCase))
                                   && !path.Contains(@"\Windows\", StringComparison.OrdinalIgnoreCase) && path != "Защищён ядром Windows";

                    string risk = fakeSys ? "🚨 ПОДМЕНА СИСТЕМНОГО!" : (inAppData ? "⚠️ Запуск из AppData" : "Норма");
                    string explain = fakeSys
                        ? "КРИТИЧЕСКАЯ ТРЕВОГА: Файл маскируется под системный процесс Windows, но лежит в посторонней папке!"
                        : (inAppData
                            ? "ПОЯСНЕНИЕ: Программа запущена из скрытой пользовательской папки AppData. Обычный софт ставится в Program Files. В AppData часто прячутся майнеры и загрузчики, хотя туда же ставятся Spotify, Discord и TeraBox."
                            : "Штатный процесс из системной или стандартной директории Program Files.");

                    cmdMap.TryGetValue(p.Id, out string? cmd);
                    string role = GetBrowserRole(cmd ?? "", p.ProcessName);

                    rawList.Add(new ProcItem
                    {
                        Pid = p.Id, Name = p.ProcessName, DisplayName = $"{p.ProcessName}.exe ({role})",
                        RamMb = $"{mb} МБ", RawRam = mb, Path = path, Risk = risk, DetailedExplain = explain, RoleExplain = role
                    });
                }
                catch { }
            }

            var grouped = new List<ProcItem>();
            foreach (var g in rawList.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Sum(x => x.RawRam)))
            {
                var items = g.OrderByDescending(x => x.RawRam).ToList();
                var mainItem = items.First();
                double totalRam = Math.Round(items.Sum(x => x.RawRam), 1);
                if (items.Count > 1)
                {
                    grouped.Add(new ProcItem
                    {
                        Pid = mainItem.Pid, Name = mainItem.Name, DisplayName = $"▶ {mainItem.Name}.exe [{items.Count} проц.]",
                        RamMb = $"{totalRam} МБ", RawRam = totalRam, Path = mainItem.Path, Risk = mainItem.Risk,
                        DetailedExplain = mainItem.DetailedExplain, RoleExplain = $"Группа из {items.Count} процессов. Двойной клик — развернуть.",
                        IsGroup = true, Children = items
                    });
                }
                else
                {
                    mainItem.DisplayName = $"{mainItem.Name}.exe";
                    grouped.Add(mainItem);
                }
            }
            return grouped;
        }
    }
}
namespace KillSwitch
{
    public static partial class ProcessesModule
    {
        private static string GetProcessConnection(int pid, out string? firstRemoteIp)
        {
            firstRemoteIp = null;
            try
            {
                var psi = new ProcessStartInfo("cmd.exe", $"/c netstat -ano | findstr {pid}") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                using var p = Process.Start(psi);
                var lines = p!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                var remoteList = new List<string>();
                foreach (var line in lines)
                {
                    var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (parts.Length >= 5 && parts.ElementAt(4) == pid.ToString())
                    {
                        string proto = parts.ElementAt(0);
                        string remote = parts.ElementAt(2);
                        string state = parts.ElementAt(3);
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
                string addr = reply.Address?.ToString() ?? "*";
                log($"Узел {ttl:D2}: {addr,-16} | {sw.ElapsedMilliseconds} мс | {reply.Status}");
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
            sb.AppendLine($"Заметка: {item.UserNote}");
            sb.AppendLine($"Роль: {item.RoleExplain}");
            sb.AppendLine($"Путь: {item.Path}");
            sb.AppendLine($"Статус: {item.DetailedExplain}");
            sb.AppendLine("\n--- СЕТЕВЫЕ СОЕДИНЕНИЯ ---");
            sb.AppendLine(GetProcessConnection(item.Pid, out _));
            string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"Report_{item.Name}_{item.Pid}.txt");
            File.WriteAllText(file, sb.ToString(), Encoding.UTF8);
            return file;
        }
    }
}



