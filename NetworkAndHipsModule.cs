using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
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

        public static UIElement BuildView(MainWindow main)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            var btnNetScan = new Button { Content = "📡 Сканировать сеть", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnBtScan = new Button { Content = "🔵 Сканировать Bluetooth", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnRefresh = new Button { Content = "🔄 Соединения ПК", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 14, 0) };
            var btnHips = new Button { Content = _hipsActive ? "🛡️ HIPS-Щит: ВКЛ" : "🛡️ HIPS-Щит: ВЫКЛ", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_hipsActive ? "#16A34A" : "#7F1D1D")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7) };

            var btnDnsDpi = new Button { Content = "🌐 DNS и GoodbyeDPI", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6D28D9")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            btnDnsDpi.Click += (_, _) => DnsAndDpiWindow.Show(main);
            bar.Children.Add(btnDnsDpi); bar.Children.Add(btnNetScan); bar.Children.Add(btnBtScan); bar.Children.Add(btnRefresh); bar.Children.Add(btnHips);

            var grid = UiGridHelper.CreateGrid(null, ("PID", "Pid", 65), ("Процесс", "ProcName", 170), ("Протокол", "Proto", 80), ("Внешний адрес (Куда стучится)", "Remote", 250), ("Статус", "State", 130));
            var ctx = new ContextMenu();
            var mKill = new MenuItem { Header = "💀 Убить процесс" };
            var mBlock = new MenuItem { Header = "🚫 Заблокировать в Firewall" };
            ctx.Items.Add(mKill); ctx.Items.Add(mBlock);
            grid.ContextMenu = ctx;

            mKill.Click += (_, _) => { if (grid.SelectedItem is NetConnItem n) { try { Process.GetProcessById(n.Pid).Kill(true); main.LogConsole($"[KILL] {n.ProcName} уничтожен."); } catch { } } };
            mBlock.Click += (_, _) =>
            {
                if (grid.SelectedItem is not NetConnItem n) return;
                try
                {
                    string path = Process.GetProcessById(n.Pid).MainModule?.FileName ?? "";
                    if (File.Exists(path)) { Process.Start(new ProcessStartInfo("netsh", $"advfirewall firewall add rule name=\"BLOCK_{n.ProcName}\" dir=out action=block program=\"{path}\"") { CreateNoWindow = true, UseShellExecute = false }); main.LogConsole($"[FW] Заблокирован: {n.ProcName}"); }
                }
                catch { }
            };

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

            btnHips.Click += (_, _) =>
            {
                _hipsActive = !_hipsActive;
                btnHips.Content = _hipsActive ? "🛡️ HIPS-Щит: ВКЛ" : "🛡️ HIPS-Щит: ВЫКЛ";
                btnHips.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_hipsActive ? "#16A34A" : "#7F1D1D"));
                ToggleHipsShield(_hipsActive, main);
            };

            btnNetScan.Click += (_, _) => LanScannerWindow.Show(main);
            btnBtScan.Click += (_, _) => BluetoothWindow.Show(main);
            btnRefresh.Click += async (_, _) => await LoadConns();
            _ = LoadConns();

            Grid.SetRow(bar, 0); Grid.SetRow(grid, 1);
            root.Children.Add(bar); root.Children.Add(grid);
            return root;
        }
    }
}
namespace KillSwitch
{
    public static partial class NetworkAndHipsModule
    {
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
                fsw.Changed += (_, e) =>
                {
                    if (e.Name != null && (e.Name.Contains("Login Data") || e.Name.Contains("Cookies")))
                        main.Dispatcher.Invoke(() => main.LogConsole($"[HIPS] Обращение к хранилищу браузера: {e.Name}"));
                };
                _hipsWatchers.Add(fsw);
            }
            main.LogConsole("[HIPS] 🛡️ Щит активирован: базы паролей и куки браузеров под охраной.");
        }

        private static async void OpenLanScannerWindow(MainWindow owner)
        {
            var win = new Window { Title = "📡 Сканер локальной сети (LAN)", Width = 720, Height = 480, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")), Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner };
            var box = new TextBox { IsReadOnly = true, Background = Brushes.Black, Foreground = Brushes.LightGreen, FontFamily = new FontFamily("Consolas"), FontSize = 13, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Margin = new Thickness(12), Text = "⏳ Сканирование устройств в локальной сети...\n\n" };
            win.Content = box; win.Show();

            string result = await Task.Run(async () =>
            {
                string baseIp = "192.168.1.";
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up))
                {
                    var ip = ni.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address));
                    if (ip != null) { var p = ip.Address.ToString().Split('.'); baseIp = $"{p.ElementAt(0)}.{p.ElementAt(1)}.{p.ElementAt(2)}."; break; }
                }

                var tasks = Enumerable.Range(1, 254).Select(async i =>
                {
                    string target = baseIp + i;
                    using var ping = new Ping();
                    var reply = await ping.SendPingAsync(target, 350);
                    if (reply.Status == IPStatus.Success)
                    {
                        string host = "";
                        try { host = (await Dns.GetHostEntryAsync(target)).HostName; } catch { host = "Устройство в сети"; }
                        return $"✅ {target,-16} | {reply.RoundtripTime,3} мс | {host}";
                    }
                    return null;
                });

                var found = (await Task.WhenAll(tasks)).Where(x => x != null).ToList();
                return found.Count > 0 ? string.Join("\n", found) : "Активных устройств не найдено.";
            });

            box.AppendText(result);
        }

        private static async void OpenBluetoothWindow(MainWindow owner)
        {
            var win = new Window { Title = "🔵 Сканер Bluetooth-устройств", Width = 680, Height = 440, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")), Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner };
            var box = new TextBox { IsReadOnly = true, Background = Brushes.Black, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), FontFamily = new FontFamily("Consolas"), FontSize = 13, VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Margin = new Thickness(12), Text = "⏳ Поиск Bluetooth-адаптеров и сопряжённых устройств...\n\n" };
            win.Content = box; win.Show();

            string res = await Task.Run(() =>
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; Get-PnpDevice -Class Bluetooth | Select-Object Status,FriendlyName | Format-Table -AutoSize | Out-String\"") { RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8, UseShellExecute = false, CreateNoWindow = true };
                using var p = Process.Start(psi);
                return p!.StandardOutput.ReadToEnd().Trim();
            });

            box.AppendText(string.IsNullOrEmpty(res) ? "Bluetooth-устройства не обнаружены." : res);
        }
    }
}


