using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillSwitch
{
    public class NetConnItem
    {
        public string Proto { get; set; } = "";
        public string Local { get; set; } = "";
        public string Remote { get; set; } = "";
        public string State { get; set; } = "";
        public int Pid { get; set; }
        public string ProcName { get; set; } = "";
        public string TagColor => "#3B82F6";
        public string UserNote => $"{ProcName} -> {Remote}";
    }

    public static partial class NetworkAndHipsModule
    {
        private static bool _hipsActive = false;
        private static readonly List<FileSystemWatcher> _hipsWatchers = new();
        private static Button? _hipsTabBtn;

        public static void SetHipsState(bool enable, MainWindow main, bool save = true)
        {
            if (_hipsActive == enable && (_hipsWatchers.Count > 0) == enable) return;
            _hipsActive = enable;
            if (save) SettingsHelper.SetHipsEnabled(enable);
            main.SyncHipsCheckbox(enable);
            if (_hipsTabBtn != null)
            {
                _hipsTabBtn.Content = enable ? "🛡️ HIPS-Щит: ВКЛ" : "🛡️ HIPS-Щит: ВЫКЛ";
                _hipsTabBtn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(enable ? "#16A34A" : "#7F1D1D"));
            }
            ToggleHipsShield(enable, main);
        }
        public static UIElement BuildView(MainWindow main)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            var btnDnsDpi = new Button { Content = "🌐 DNS и GoodbyeDPI", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6D28D9")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnNetScan = new Button { Content = "📡 Сканировать сеть", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnBtScan = new Button { Content = "🔵 Сканировать Bluetooth", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnRefresh = new Button { Content = "🔄 Соединения ПК", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 14, 0) };
            var btnHips = new Button { Content = _hipsActive ? "🛡️ HIPS-Щит: ВКЛ" : "🛡️ HIPS-Щит: ВЫКЛ", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_hipsActive ? "#16A34A" : "#7F1D1D")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7) };
            _hipsTabBtn = btnHips;

            btnDnsDpi.Click += (_, _) => DnsAndDpiWindow.Show(main);
            bar.Children.Add(btnDnsDpi); bar.Children.Add(btnNetScan); bar.Children.Add(btnBtScan); bar.Children.Add(btnRefresh); bar.Children.Add(btnHips);

            var grid = UiGridHelper.CreateGrid(null, ("PID", "Pid", 65), ("Процесс", "ProcName", 170), ("Протокол", "Proto", 80), ("Внешний адрес (Куда стучится)", "Remote", 250), ("Статус", "State", 130));
            var ctx = new ContextMenu();
            var mKill = new MenuItem { Header = "💀 Убить процесс" };
            var mBlock = new MenuItem { Header = "🚫 Заблокировать в Firewall" };
            ctx.Items.Add(mKill); ctx.Items.Add(mBlock); grid.ContextMenu = ctx;

            mKill.Click += (_, _) => { if (grid.SelectedItem is NetConnItem n) { try { Process.GetProcessById(n.Pid).Kill(true); main.LogConsole($"[KILL] {n.ProcName} уничтожен."); } catch { } } };
            mBlock.Click += (_, _) => { if (grid.SelectedItem is NetConnItem n) { try { string p = Process.GetProcessById(n.Pid).MainModule?.FileName ?? ""; if (File.Exists(p)) { Process.Start(new ProcessStartInfo("netsh", $"advfirewall firewall add rule name=\"BLOCK_{n.ProcName}\" dir=out action=block program=\"{p}\"") { CreateNoWindow = true, UseShellExecute = false }); main.LogConsole($"[FW] Заблокирован: {n.ProcName}"); } } catch { } } };

            async Task LoadConns()
            {
                var items = await Task.Run(() =>
                {
                    var res = new List<NetConnItem>();
                    var pMap = Process.GetProcesses().ToDictionary(p => p.Id, p => p.ProcessName);
                    var psi = new ProcessStartInfo("cmd.exe", "/c netstat -ano") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                    using var p = Process.Start(psi);
                    foreach (var line in p!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                        if (parts.Length >= 5 && int.TryParse(parts.Last(), out int pid) && pid > 4)
                        {
                            string rem = parts.ElementAt(2);
                            if (!rem.StartsWith("127.0.0.1") && !rem.StartsWith("0.0.0.0") && !rem.StartsWith("[::") && !rem.StartsWith("*:*"))
                                res.Add(new NetConnItem { Proto = parts.ElementAt(0), Local = parts.ElementAt(1), Remote = rem, State = parts.ElementAt(3), Pid = pid, ProcName = pMap.TryGetValue(pid, out var nm) ? nm : "System" });
                        }
                    }
                    return res;
                });
                grid.ItemsSource = items;
            }

            btnHips.Click += (_, _) => SetHipsState(!_hipsActive, main);
            btnNetScan.Click += (_, _) => LanScannerWindow.Show(main);
            btnBtScan.Click += (_, _) => BluetoothWindow.Show(main);
            btnRefresh.Click += async (_, _) => await LoadConns();
            _ = LoadConns();

            Grid.SetRow(bar, 0); Grid.SetRow(grid, 1);
            root.Children.Add(bar); root.Children.Add(grid);
            return root;
        }

        private static void ToggleHipsShield(bool enable, MainWindow main)
        {
            foreach (var w in _hipsWatchers) w.Dispose();
            _hipsWatchers.Clear();
            if (!enable) { main.LogConsole("[HIPS] Щит защиты паролей браузеров отключён."); return; }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] targets = { Path.Combine(local, @"BraveSoftware\Brave-Browser\User Data"), Path.Combine(local, @"Google\Chrome\User Data"), Path.Combine(local, @"Microsoft\Edge\User Data") };
            foreach (var dir in targets.Where(Directory.Exists))
            {
                var fsw = new FileSystemWatcher(dir) { IncludeSubdirectories = true, EnableRaisingEvents = true };
                fsw.Changed += (_, e) => { if (e.Name != null && (e.Name.Contains("Login Data") || e.Name.Contains("Cookies"))) main.Dispatcher.Invoke(() => main.LogConsole($"[HIPS] Обращение к хранилищу браузера: {e.Name}")); };
                _hipsWatchers.Add(fsw);
            }
            main.LogConsole("[HIPS] 🛡️ Щит активирован: базы паролей и куки браузеров под охраной.");
        }
    }
}
