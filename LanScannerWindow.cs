using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    public class LanDevice
    {
        public string Ip { get; set; } = "";
        public string PingMs { get; set; } = "";
        public string HostName { get; set; } = "";
        public string Mac { get; set; } = "";
        public string TagColor => "#22C55E";
        public string UserNote => $"{HostName} ({Ip})";
    }

    public static class LanScannerWindow
    {
        public static async void Show(MainWindow owner)
        {
            var win = new Window
            {
                Title = "📡 Сканер локальной сети (LAN) — Двойной клик: открыть файлы устройства",
                Width = 820, Height = 500, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };

            var root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var btnRescan = new Button { Content = "🔄 Обновить сеть", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 12, 0) };
            var lblStatus = new TextBlock { Text = "⏳ Сканирование подсети...", Foreground = Brushes.Gold, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            bar.Children.Add(btnRescan); bar.Children.Add(lblStatus);

            var grid = UiGridHelper.CreateGrid(null, ("IP-адрес", "Ip", 150), ("Пинг", "PingMs", 80), ("Имя устройства", "HostName", 240), ("MAC-адрес", "Mac", 170));

            var ctx = new ContextMenu();
            var mOpenSmb = new MenuItem { Header = "📂 Открыть общие папки в Проводнике (\\\\IP)" };
            var mOpenWeb = new MenuItem { Header = "🌐 Открыть веб-панель в браузере (http://IP)" };
            var mCopyIp = new MenuItem { Header = "📋 Скопировать IP-адрес" };
            ctx.Items.Add(mOpenSmb); ctx.Items.Add(mOpenWeb); ctx.Items.Add(new Separator()); ctx.Items.Add(mCopyIp);
            grid.ContextMenu = ctx;

            void OpenNetworkShare(LanDevice dev)
            {
                owner.LogConsole($"[LAN] Открытие сетевого доступа: \\\\{dev.Ip}");
                Process.Start(new ProcessStartInfo("explorer.exe", $"\\\\{dev.Ip}") { UseShellExecute = true });
            }

            grid.MouseDoubleClick += (_, _) => { if (grid.SelectedItem is LanDevice d) OpenNetworkShare(d); };
            mOpenSmb.Click += (_, _) => { if (grid.SelectedItem is LanDevice d) OpenNetworkShare(d); };
            mOpenWeb.Click += (_, _) => { if (grid.SelectedItem is LanDevice d) Process.Start(new ProcessStartInfo($"http://{d.Ip}") { UseShellExecute = true }); };
            mCopyIp.Click += (_, _) => { if (grid.SelectedItem is LanDevice d) Clipboard.SetText(d.Ip); };

            async Task Scan()
            {
                btnRescan.IsEnabled = false;
                lblStatus.Text = "⏳ Поиск активных устройств в сети...";
                var found = await Task.Run(async () =>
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
                        if (reply.Status != IPStatus.Success) return null;
                        string host = "Устройство в сети";
                        try { host = (await Dns.GetHostEntryAsync(target)).HostName; } catch { }
                        return new LanDevice { Ip = target, PingMs = $"{reply.RoundtripTime} мс", HostName = host };
                    });

                    var list = (await Task.WhenAll(tasks)).Where(x => x != null).Cast<LanDevice>().ToList();

                    // Подтягиваем MAC-адреса из ARP-таблицы
                    var arpPsi = new ProcessStartInfo("arp", "-a") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                    using var ap = Process.Start(arpPsi);
                    var arpLines = ap!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    foreach (var dev in list)
                    {
                        var match = arpLines.FirstOrDefault(l => l.Contains(dev.Ip + " "));
                        if (match != null)
                        {
                            var cols = match.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                            if (cols.Length >= 2) dev.Mac = cols.ElementAt(1).ToUpper();
                        }
                        if (string.IsNullOrEmpty(dev.Mac)) dev.Mac = "Локальный адаптер";
                    }
                    return list;
                });

                grid.ItemsSource = found;
                lblStatus.Text = $"✅ Найдено устройств: {found.Count} (Двойной клик — открыть папки)";
                btnRescan.IsEnabled = true;
            }

            btnRescan.Click += async (_, _) => await Scan();
            Grid.SetRow(bar, 0); Grid.SetRow(grid, 1);
            root.Children.Add(bar); root.Children.Add(grid);
            win.Content = root; win.Show();
            await Scan();
        }
    }
}
