using System;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillSwitch
{
    public static class HistoryWindow
    {
        public static async void ShowForApp(Window owner, string appKeyword)
        {
            var win = new Window
            {
                Title = $"📜 Хронология действий: {appKeyword}", Width = 860, Height = 520,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#121212")),
                WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };
            var box = new TextBox
            {
                IsReadOnly = true, Background = Brushes.Black, Foreground = Brushes.LightGreen,
                FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12),
                Text = $"[SCAN] Сбор хронологии событий Windows для '{appKeyword}'...\n"
            };
            win.Content = box;
            win.Show();

            string log = await Task.Run(() =>
            {
                string ps = $"[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; Get-WinEvent -LogName Application,System -MaxEvents 1500 -ErrorAction SilentlyContinue | Where-Object {{ $_.Message -like '*{appKeyword}*' }} | Select-Object -First 30 TimeCreated,LogName,Id,Message | Format-List | Out-String -Width 140";
                var psi = new ProcessStartInfo("powershell.exe", $"-NoProfile -Command \"{ps}\"")
                {
                    RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8, UseShellExecute = false, CreateNoWindow = true
                };
                using var p = Process.Start(psi);
                return p!.StandardOutput.ReadToEnd().Trim();
            });

            box.AppendText(string.IsNullOrEmpty(log) ? "\n[INFO] Записей в системных журналах не найдено." : "\n" + log);
        }
    }
}


