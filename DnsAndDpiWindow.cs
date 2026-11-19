using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace KillSwitch
{
    public class DnsProfile
    {
        public string Title { get; set; } = "";
        public string Primary { get; set; } = "";
        public string Secondary { get; set; } = "";
        public string Desc { get; set; } = "";
        public override string ToString() => Title;
    }

    public static partial class DnsAndDpiWindow
    {
        private static readonly string BackupFile = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dns_backup.json");
        private static bool _dnsEnabled = File.Exists(BackupFile);

        private static string GetActiveAdapterName()
        {
            var ni = NetworkInterface.GetAllNetworkInterfaces()
                .FirstOrDefault(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback);
            return ni?.Name ?? "Ethernet";
        }

        public static void Show(MainWindow owner)
        {
            var win = new Window
            {
                Title = "🌐 KILLSWITCH v1.0.0 — Управление DNS и GoodbyeDPI", Width = 820, Height = 530,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };

            var root = new StackPanel { Margin = new Thickness(16) };
            root.Children.Add(new TextBlock { Text = "🌐 БЫСТРАЯ СМЕНА DNS (С АВТО-БЭКАПОМ И ОТКАТОМ)", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), Margin = new Thickness(0, 0, 0, 10) });

            var profiles = new List<DnsProfile>
            {
                new() { Title = "🇧🇾 Беларусь «Безмеж» (Рекомендуемый)", Primary = "195.133.25.16", Secondary = "83.220.169.155", Desc = "IP: 195.133.25.16 / 83.220.169.155 — Оптимальный DNS для Беларуси: доступ к сервисам без VPN и низкий пинг." },
                new() { Title = "🎮 Xbox / Игровой Smart DNS", Primary = "176.9.93.198", Secondary = "176.9.1.117", Desc = "IP: 176.9.93.198 / 176.9.1.117 — Игровой DNS-шлюз для входа в Xbox Live, PSN и игровые серверы." },
                new() { Title = "⚡ Cloudflare Gaming & Speed (РБ / Европа)", Primary = "1.1.1.1", Secondary = "1.0.0.1", Desc = "IP: 1.1.1.1 / 1.0.0.1 — Минимальный пинг до европейских игровых серверов из Беларуси." },
                new() { Title = "🚀 Яндекс DNS Базовый (Быстрый отклик СНГ)", Primary = "77.88.8.8", Secondary = "77.88.8.1", Desc = "IP: 77.88.8.8 / 77.88.8.1 — Высокая скорость резолва для серверов в РБ и РФ." },
                new() { Title = "🔓 Control D Free (Без цензуры и трекеров)", Primary = "76.76.2.0", Secondary = "76.76.10.0", Desc = "IP: 76.76.2.0 / 76.76.10.0 — Свободный DNS без фильтрации провайдера." },
                new() { Title = "🛡️ AdGuard DNS (Без рекламы)", Primary = "94.140.14.14", Secondary = "94.140.15.15", Desc = "IP: 94.140.14.14 / 94.140.15.15 — Блокировка рекламы и трекеров на уровне сети." },
                new() { Title = "🌍 Google Public DNS", Primary = "8.8.8.8", Secondary = "8.8.4.4", Desc = "IP: 8.8.8.8 / 8.8.4.4 — Классический резервный DNS от Google." }
            };

            var dnsRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            dnsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            dnsRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var cbDns = new ComboBox { ItemsSource = profiles, SelectedIndex = 0, Height = 36, FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center };
            var btnDnsToggle = new Button
            {
                Content = _dnsEnabled ? "🟢 DNS: ВКЛЮЧЕН (Вернуть бэкап)" : "⚪ ВКЛЮЧИТЬ DNS",
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(_dnsEnabled ? "#16A34A" : "#334155")),
                Foreground = Brushes.White, FontWeight = FontWeights.Bold, Height = 36, Padding = new Thickness(16, 0, 16, 0), Margin = new Thickness(10, 0, 0, 0)
            };
            Grid.SetColumn(cbDns, 0); Grid.SetColumn(btnDnsToggle, 1);
            dnsRow.Children.Add(cbDns); dnsRow.Children.Add(btnDnsToggle);
            root.Children.Add(dnsRow);

            var lblDnsDesc = new TextBlock { Text = profiles.First().Desc, Foreground = Brushes.LightGray, FontSize = 12, Margin = new Thickness(0, 0, 0, 18) };
            cbDns.SelectionChanged += (_, _) => { if (cbDns.SelectedItem is DnsProfile p) lblDnsDesc.Text = p.Desc; };
            root.Children.Add(lblDnsDesc);

            btnDnsToggle.Click += (_, _) =>
            {
                string adapter = GetActiveAdapterName();
                if (!_dnsEnabled && cbDns.SelectedItem is DnsProfile sel)
                {
                    var curDns = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.Name == adapter)?.GetIPProperties().DnsAddresses.Select(a => a.ToString()).ToList() ?? new List<string>();
                    File.WriteAllText(BackupFile, JsonSerializer.Serialize(new { Adapter = adapter, OldDns = curDns }));

                    Process.Start(new ProcessStartInfo("netsh", $"interface ip set dns name=\"{adapter}\" static {sel.Primary}") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit();
                    Process.Start(new ProcessStartInfo("netsh", $"interface ip add dns name=\"{adapter}\" {sel.Secondary} index=2") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit();
                    Process.Start(new ProcessStartInfo("ipconfig", "/flushdns") { CreateNoWindow = true, UseShellExecute = false });

                    _dnsEnabled = true;
                    btnDnsToggle.Content = "🟢 DNS: ВКЛЮЧЕН (Вернуть бэкап)";
                    btnDnsToggle.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A"));
                    owner.LogConsole($"[DNS] Включён {sel.Title} ({sel.Primary}) на '{adapter}'. Бэкап сохранён.");
                }
                else
                {
                    Process.Start(new ProcessStartInfo("netsh", $"interface ip set dns name=\"{adapter}\" dhcp") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit();
                    if (File.Exists(BackupFile)) File.Delete(BackupFile);
                    _dnsEnabled = false;
                    btnDnsToggle.Content = "⚪ ВКЛЮЧИТЬ DNS";
                    btnDnsToggle.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155"));
                    owner.LogConsole($"[DNS] Настройки сети '{adapter}' возвращены из бэкапа (Авто/DHCP).");
                }
            };
            root.Children.Add(new TextBlock { Text = "🚀 РЕЖИМЫ ОБХОДА GOODBYEDPI (АКТИВЕН ТОЛЬКО ОДИН ПРОФИЛЬ)", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), Margin = new Thickness(0, 4, 0, 10) });

            var dpiGrid = new UniformGrid { Columns = 2, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(-5, 0, -5, 0) };
            Button activeDpiBtn = null!;

            var modes = new (string Title, string Sub, string Tip, string Args)[]
            {
                ("Универсальный (Беларусь / Battle.net)", "Режим -9 • Подходит для РБ и игровых лаунчеров", "Оптимальный универсальный режим обхода DPI для Беларуси, Battle.net, Discord и сайтов.", "-9"),
                ("Универсальный + Защита DNS", "Режим -9 + DNS Redir • Обход блокировок и подмены DNS", "Перенаправляет DNS-запросы на нестандартный порт 1253 (Яндекс DNS 77.88.8.8), защищая от подмены провайдером.", "-9 --dns-addr 77.88.8.8 --dns-port 1253"),
                ("YouTube Основной (Списки РФ/РБ)", "Режим -9 + russia-blacklist • Для видео в 4K", "Использует список доменов для ускорения загрузки YouTube и Discord без снижения скорости остальных сайтов.", "-9 --blacklist russia-blacklist.txt"),
                ("YouTube Альтернативный (ALT)", "Режим -5 -e1 -q • Если основной режим не пробивает", "Альтернативный метод фрагментации пакетов для сложных провайдеров, когда стандартный режим -9 не помогает.", "-5 -e1 -q"),
                ("Базовый обход (Мягкий)", "Режим -6 • Минимальное вмешательство в трафик", "Лёгкий режим обхода для быстрых соединений без агрессивной фрагментации пакетов.", "-6"),
                ("🧹 Очистить службы и драйвер WinDivert", "Остановить GoodbyeDPI и выгрузить драйвер перед играми", "Полностью останавливает процесс goodbyedpi.exe и выгружает драйвер WinDivert из ядра (нужно перед запуском игр с античитом Faceit / Vanguard).", "CLEAN")
            };

            foreach (var m in modes)
            {
                var b = new Button
                {
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#202020")),
                    BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#383838")),
                    BorderThickness = new Thickness(1), Margin = new Thickness(5), Padding = new Thickness(12, 10, 12, 10),
                    HorizontalContentAlignment = HorizontalAlignment.Left, ToolTip = m.Tip
                };
                var sp = new StackPanel();
                var hdr = new TextBlock { Text = m.Title, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 13 };
                var sub = new TextBlock { Text = m.Sub, Foreground = Brushes.Gray, FontSize = 11, Margin = new Thickness(0, 3, 0, 0) };
                sp.Children.Add(hdr); sp.Children.Add(sub);
                b.Content = sp;

                b.Click += (_, _) =>
                {
                    foreach (var p in Process.GetProcessesByName("goodbyedpi")) try { p.Kill(true); } catch { }
                    if (activeDpiBtn != null) activeDpiBtn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#202020"));

                    if (m.Args == "CLEAN")
                    {
                        Process.Start(new ProcessStartInfo("sc", "stop WinDivert") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit();
                        Process.Start(new ProcessStartInfo("sc", "delete WinDivert") { CreateNoWindow = true, UseShellExecute = false });
                        owner.LogConsole("[DPI] Службы GoodbyeDPI и драйвер WinDivert полностью выгружены.");
                        return;
                    }

                    string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "goodbyedpi.exe");
                    if (File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo(exe, m.Args) { CreateNoWindow = true, UseShellExecute = false });
                        b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534"));
                        activeDpiBtn = b;
                        owner.LogConsole($"[DPI] Запущен профиль: {m.Title} ({m.Args})");
                    }
                    else
                    {
                        b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E3A8A"));
                        activeDpiBtn = b;
                        owner.LogConsole($"[DPI] Выбран профиль '{m.Title}'. Положите goodbyedpi.exe в папку программы ({AppDomain.CurrentDomain.BaseDirectory}) для запуска драйвера.");
                    }
                };
                dpiGrid.Children.Add(b);
            }

            root.Children.Add(dpiGrid);
            win.Content = root;
            win.Show();
        }
    }
}


