using System.Runtime.InteropServices;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace KillSwitch
{
    public static partial class HardwareInfoWindow
    {
        public static async void Show(MainWindow owner)
        {
            var win = new Window
            {
                Title = "💻 KILLSWITCH — Паспорт оборудования", Width = 860, Height = 640,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var btnCopy = new Button { Content = "📋 Копировать текст", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnShot = new Button { Content = "📸 Скриншот на Рабочий стол", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7), Margin = new Thickness(0, 0, 8, 0) };
            var btnIp = new Button { Content = "🌐 Показать внешний IP", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 7, 14, 7) };
            bar.Children.Add(btnCopy); bar.Children.Add(btnShot); bar.Children.Add(btnIp);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var panel = new StackPanel { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#181818")) };
            var txt = new TextBox { IsReadOnly = true, Background = Brushes.Transparent, Foreground = Brushes.White, BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas"), FontSize = 13.5, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(14), Text = "⏳ Чтение паспорта оборудования..." };
            panel.Children.Add(txt);
            scroll.Content = panel;

            btnCopy.Click += (_, _) => { Clipboard.SetText(txt.Text); owner.LogConsole("[HW] Паспорт скопирован."); };
            btnShot.Click += (_, _) =>
            {
                panel.Measure(new Size(820, double.PositiveInfinity)); panel.Arrange(new Rect(panel.DesiredSize));
                var rtb = new RenderTargetBitmap((int)Math.Max(1, panel.ActualWidth), (int)Math.Max(1, panel.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(panel);
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"Hardware_{DateTime.Now:HHmmss}.png");
                using var fs = new FileStream(file, FileMode.Create);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); enc.Save(fs);
                owner.LogConsole($"[SHOT] Скриншот сохранён: {file}");
            };

            btnIp.Click += async (_, _) =>
            {
                btnIp.IsEnabled = false;
                btnIp.Content = "⏳ Запрос IP...";
                string ip = await FetchPublicIpAsync();
                txt.AppendText($"\nВнешний IP-адрес:      {ip}");
                btnIp.Content = "✅ IP получен";
            };

            Grid.SetRow(bar, 0); Grid.SetRow(scroll, 1);
            root.Children.Add(bar); root.Children.Add(scroll);
            win.Content = root; win.Show();
            txt.Text = await Task.Run(() => BuildInstantReport());
        }
    }
}
namespace KillSwitch
{
    public static partial class HardwareInfoWindow
    {
        private static async Task<string> FetchPublicIpAsync()
        {
            string[] urls = { "https://ipify.org", "https://icanhazip.com", "https://ifconfig.me" };
            using var h = new HttpClient { Timeout = TimeSpan.FromSeconds(4) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
            foreach (var u in urls)
            {
                try
                {
                    string res = (await h.GetStringAsync(u)).Trim();
                    if (res.Length >= 7 && res.Length <= 45 && !res.Contains('<')) return res;
                }
                catch { }
            }
            return "Не удалось определить (проверьте интернет)";
        }

        private static string GetMonitorModelFromEdid()
        {
            try
            {
                using var disp = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\DISPLAY");
                if (disp == null) return "";
                foreach (var monId in disp.GetSubKeyNames())
                {
                    using var mKey = disp.OpenSubKey(monId);
                    if (mKey == null) continue;
                    foreach (var inst in mKey.GetSubKeyNames())
                    {
                        using var devParam = mKey.OpenSubKey($@"{inst}\Device Parameters");
                        if (devParam?.GetValue("EDID") is byte[] edid && edid.Length >= 126)
                        {
                            for (int i = 54; i <= 108; i += 18)
                            {
                                if (edid.ElementAt(i) == 0 && edid.ElementAt(i + 1) == 0 && edid.ElementAt(i + 3) == 0xFC)
                                {
                                    string name = Encoding.ASCII.GetString(edid, i + 5, 13).Trim('\0', '\n', '\r', ' ');
                                    if (!string.IsNullOrWhiteSpace(name)) return name;
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            return "";
        }

        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
        private static extern int CM_Locate_DevNodeW(out uint pdnDevInst, string pDeviceID, int ulFlags);

        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Get_DevNode_Status(out uint pulStatus, out uint pulProblemNumber, uint dnDevInst, int ulFlags);

        private static bool IsDeviceConnected(string instanceId)
        {
            if (CM_Locate_DevNodeW(out uint devInst, instanceId, 0) != 0) return false;
            return CM_Get_DevNode_Status(out uint status, out _, devInst, 0) == 0 && (status & 0x00000008) != 0;
        }

        private static List<string> GetPeripherals()
        {
            var list = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] branches = { "HID", "USB" };
            string[] skip = { "USB Root Hub", "Generic USB Hub", "Composite Device", "HID-compliant", "Input Device", "Составное USB", "Корневой USB", "Устройство ввода", "Host Controller" };
            foreach (var b in branches)
            {
                try
                {
                    using var rk = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Enum\{b}");
                    if (rk == null) continue;
                    foreach (var dev in rk.GetSubKeyNames())
                    {
                        using var dk = rk.OpenSubKey(dev);
                        if (dk == null) continue;
                        foreach (var inst in dk.GetSubKeyNames())
                        {
                            string fullId = $@"{b}\{dev}\{inst}";
                            if (!IsDeviceConnected(fullId)) continue;
                            using var ik = dk.OpenSubKey(inst);
                            string desc = ik?.GetValue("FriendlyName")?.ToString() ?? ik?.GetValue("DeviceDesc")?.ToString() ?? "";
                            if (desc.Contains(';')) desc = desc.Split(';').Last();
                            desc = desc.Trim();
                            if (desc.Length > 3 && !skip.Any(s => desc.Contains(s, StringComparison.OrdinalIgnoreCase)))
                                list.Add(desc);
                        }
                    }
                }
                catch { }
            }
            return list.ToList();
        }

        private static string Reg(string path, string val) { using var k = Registry.LocalMachine.OpenSubKey(path); return k?.GetValue(val)?.ToString()?.Trim() ?? "Не указано"; }

        private static string BuildInstantReport()
        {
            var sb = new StringBuilder();
            sb.AppendLine("=== ПАСПОРТ ОБОРУДОВАНИЯ КОМПЬЮТЕРА ===\n");
            sb.AppendLine($"Операционная система:  {Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName")} (Build {Reg(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild")})");
            sb.AppendLine($"Материнская плата:     {Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardManufacturer")} {Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct")} (BIOS: {Reg(@"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVersion")})");
            sb.AppendLine($"Процессор:             {Reg(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString")} ({Environment.ProcessorCount} потоков)");

            string gpu = "Не определено";
            using (var vKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}\0000"))
                if (vKey != null) gpu = $"{vKey.GetValue("DriverDesc")} (Драйвер: {vKey.GetValue("DriverVersion")})";
            sb.AppendLine($"Видеокарта:            {gpu}");

            string monModel = GetMonitorModelFromEdid();
            string monTitle = string.IsNullOrEmpty(monModel) ? "" : $"{monModel} — ";
            sb.AppendLine($"Монитор:               {monTitle}{SystemParameters.PrimaryScreenWidth} x {SystemParameters.PrimaryScreenHeight}");

            sb.AppendLine("\n--- ПЕРИФЕРИЯ (МЫШЬ, КЛАВИАТУРА, USB) ---");
            var periph = GetPeripherals();
            if (periph.Count == 0) sb.AppendLine("  Стандартные HID-устройства ввода");
            else foreach (var p in periph) sb.AppendLine($"  • {p}");

            sb.AppendLine("\n--- НАКОПИТЕЛИ И ТОМА ---");
            foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady))
                sb.AppendLine($"  Том {d.Name} Свободно: {Math.Round(d.AvailableFreeSpace / 1073741824.0, 1)} GB из {Math.Round(d.TotalSize / 1073741824.0, 1)} GB ({d.DriveFormat})");

            var up = TimeSpan.FromMilliseconds(Environment.TickCount64);
            sb.AppendLine($"\nАптайм системы:        {up.Days} дн. {up.Hours} ч. {up.Minutes} мин. {up.Seconds} сек.");
            return sb.ToString();
        }
    }
}

