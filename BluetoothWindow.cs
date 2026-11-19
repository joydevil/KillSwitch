using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillSwitch
{
    public class BtDevice
    {
        public string Name { get; set; } = "";
        public string StateLabel { get; set; } = "";
        public string InstanceId { get; set; } = "";
        public string TagColor => StateLabel.Contains("Подключено") ? "#22C55E" : "#3B82F6";
        public string UserNote => InstanceId;
    }

    public static class BluetoothWindow
    {
        public static async void Show(MainWindow owner)
        {
            var win = new Window
            {
                Title = "🔵 Менеджер Bluetooth-устройств", Width = 800, Height = 480,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };

            var root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var btnScan = new Button { Content = "🔄 Обновить список", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnPairNew = new Button { Content = "➕ Подключить новое устройство", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnSendFile = new Button { Content = "📤 Отправить файлы по Bluetooth", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(12, 6, 12, 6) };
            bar.Children.Add(btnScan); bar.Children.Add(btnPairNew); bar.Children.Add(btnSendFile);

            var grid = UiGridHelper.CreateGrid(null, ("Устройство", "Name", 300), ("Статус подключения", "StateLabel", 230));

            var ctx = new ContextMenu();
            var mSend = new MenuItem { Header = "📤 Отправить файлы на это устройство..." };
            var mConn = new MenuItem { Header = "🔗 Подключить / Переподключить" };
            ctx.Items.Add(mSend); ctx.Items.Add(mConn);
            grid.ContextMenu = ctx;

            void LaunchFileTransfer()
            {
                owner.LogConsole("[BT] Открыт мастер передачи файлов по Bluetooth (fsquirt)...");
                try { Process.Start(new ProcessStartInfo("fsquirt.exe") { UseShellExecute = true }); }
                catch { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); }
            }

            void LaunchPairWizard()
            {
                owner.LogConsole("[BT] Запуск поиска и сопряжения нового Bluetooth-устройства...");
                try { Process.Start(new ProcessStartInfo("DevicePairingWizard.exe") { UseShellExecute = true }); }
                catch { Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); }
            }

            mSend.Click += (_, _) => LaunchFileTransfer();
            btnSendFile.Click += (_, _) => LaunchFileTransfer();
            btnPairNew.Click += (_, _) => LaunchPairWizard();
            mConn.Click += (_, _) => Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });
            grid.MouseDoubleClick += (_, _) => LaunchFileTransfer();

            async Task ScanBt()
            {
                btnScan.IsEnabled = false;
                var items = await Task.Run(() =>
                {
                    var res = new List<BtDevice>();
                    string ps = "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; Get-PnpDevice -Class Bluetooth | Where-Object { $_.FriendlyName -notlike '*Adapter*' -and $_.FriendlyName -notlike '*Enumerator*' -and $_.FriendlyName -notlike '*Protocol*' } | Select-Object Status,FriendlyName,InstanceId | ConvertTo-Csv -NoTypeInformation";
                    var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{ps}\"") { RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8, UseShellExecute = false, CreateNoWindow = true };
                    using var p = Process.Start(psi);
                    foreach (var line in p!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Skip(1))
                    {
                        var cols = line.Split(',').Select(c => c.Trim('"')).ToArray();
                        if (cols.Length >= 3)
                        {
                            string st = cols.ElementAt(0) == "OK" ? "🟢 Подключено и активно" : "💾 Сохранено (Сопряжено, не в сети)";
                            res.Add(new BtDevice { Name = cols.ElementAt(1), StateLabel = st, InstanceId = cols.ElementAt(2) });
                        }
                    }
                    return res;
                });
                grid.ItemsSource = items;
                btnScan.IsEnabled = true;
            }

            btnScan.Click += async (_, _) => await ScanBt();
            Grid.SetRow(bar, 0); Grid.SetRow(grid, 1);
            root.Children.Add(bar); root.Children.Add(grid);
            win.Content = root; win.Show();
            await ScanBt();
        }
    }
}
