using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace KillSwitch
{
    public class ThreatTarget
    {
        public string Time { get; set; } = "";
        public int Pid { get; set; }
        public string Name { get; set; } = "";
        public string Reason { get; set; } = "";
        public string FilePath { get; set; } = "";
        public string TagColor => "#EF4444";
        public string UserNote => FilePath;
    }

    public static class MinerHunterWindow
    {
        public static void StartHunt(MainWindow main)
        {
            var win = new Window
            {
                Title = "🎯 KILLSWITCH — Трекер действий и Карантин", Width = 940, Height = 580,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#161616")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = main
            };

            var root = new Grid { Margin = new Thickness(12) };
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.2, GridUnitType.Star) });

            var bar = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            var btnFreeze = new Button { Content = "❄️ Заморозить", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 6, 0) };
            var btnKill = new Button { Content = "💀 Убить", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#991B1B")), Foreground = Brushes.White, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 6, 0) };
            var btnQuar = new Button { Content = "🔒 В КАРАНТИН", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 14, 0) };
            var btnCopy = new Button { Content = "📋 Копировать текст", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 6, 0) };
            var btnShot = new Button { Content = "📸 Скриншот на Рабочий стол", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, Padding = new Thickness(10, 6, 10, 6) };
            bar.Children.Add(btnFreeze); bar.Children.Add(btnKill); bar.Children.Add(btnQuar); bar.Children.Add(btnCopy); bar.Children.Add(btnShot);

            var targets = new ObservableCollection<ThreatTarget>();
            var grid = UiGridHelper.CreateGrid(null, ("Время", "Time", 80), ("PID", "Pid", 60), ("Объект под прицелом", "Name", 170), ("Статус / Причина", "Reason", 220), ("Путь на диске", "FilePath", 310));
            grid.ItemsSource = targets;

            var ctx = new ContextMenu();
            var mSaveAct = new MenuItem { Header = "📄 Сохранить отчёт активности на Рабочий стол" };
            ctx.Items.Add(mSaveAct);
            grid.ContextMenu = ctx;

            var feed = new TextBox
            {
                IsReadOnly = true, Background = Brushes.Black, Foreground = Brushes.LightGreen,
                FontFamily = new FontFamily("Consolas"), FontSize = 12, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible, Margin = new Thickness(0, 10, 0, 0)
            };

            var activityHistory = new List<string>();
            void LogFeed(string msg)
            {
                string line = $"[{DateTime.Now:HH:mm:ss}] {msg}";
                activityHistory.Add(line);
                feed.AppendText(line + "\n");
                feed.ScrollToEnd();
            }

            mSaveAct.Click += (_, _) =>
            {
                string name = (grid.SelectedItem as ThreatTarget)?.Name ?? "AllTargets";
                var related = activityHistory.Where(l => name == "AllTargets" || l.Contains(name.Replace(".exe", ""), StringComparison.OrdinalIgnoreCase)).ToList();
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"Activity_{name}_{DateTime.Now:HHmmss}.txt");
                File.WriteAllLines(file, related.Count > 0 ? related : activityHistory);
                LogFeed($"📄 Отчёт активности сохранён: {file}");
            };

            btnCopy.Click += (_, _) => { Clipboard.SetText(feed.Text); LogFeed("📋 Весь лог активности скопирован в буфер."); };
            btnShot.Click += (_, _) =>
            {
                var rtb = new RenderTargetBitmap((int)Math.Max(1, root.ActualWidth), (int)Math.Max(1, root.ActualHeight), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(root);
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), $"Tracker_{DateTime.Now:HHmmss}.png");
                using var fs = new FileStream(file, FileMode.Create);
                var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb)); enc.Save(fs);
                LogFeed($"📸 Скриншот трекера сохранён на Рабочий стол: {file}");
            };

            btnFreeze.Click += (_, _) => { if (grid.SelectedItem is ThreatTarget t && t.Pid > 0) { ProcessesModule.ToggleFreeze(t.Pid, true, main); LogFeed($"❄️ {t.Name} заморожен."); } };
            btnKill.Click += (_, _) => { if (grid.SelectedItem is ThreatTarget t && t.Pid > 0) { try { Process.GetProcessById(t.Pid).Kill(true); LogFeed($"💀 {t.Name} уничтожен."); } catch { } } };
            btnQuar.Click += (_, _) =>
            {
                if (grid.SelectedItem is not ThreatTarget t || !File.Exists(t.FilePath)) return;
                try { if (t.Pid > 0) Process.GetProcessById(t.Pid).Kill(true); Directory.CreateDirectory(@"C:\KillSwitch_Quarantine"); string d = Path.Combine(@"C:\KillSwitch_Quarantine", $"{Path.GetFileName(t.FilePath)}_{DateTime.Now:HHmmss}.quarantine"); File.Move(t.FilePath, d); LogFeed($"🔒 В карантине: {d}"); } catch (Exception ex) { LogFeed($"Ошибка: {ex.Message}"); }
            };

            var watchedList = WatchlistStorage.GetWatchedAll();
            LogFeed(watchedList.Count > 0 ? $"🎯 Под прицелом ({watchedList.Count}): {string.Join(", ", watchedList)}" : "🎯 Монитор активности запущен. Добавьте объекты через «🎯 Отслеживать действия».");

            foreach (var wName in watchedList)
            {
                var pr = Process.GetProcesses().FirstOrDefault(p => p.ProcessName.Contains(wName, StringComparison.OrdinalIgnoreCase));
                string pPath = "Ожидает запуска";
                if (pr != null) { try { pPath = pr.MainModule?.FileName ?? "Активен"; } catch { pPath = "Активен"; } }
                targets.Add(new ThreatTarget { Time = DateTime.Now.ToString("HH:mm:ss"), Pid = pr?.Id ?? 0, Name = wName, Reason = pr != null ? "🎯 АКТИВЕН ПОД ПРИЦЕЛОМ" : "👁️ В списке слежения", FilePath = pPath });
            }

            // Живой перехват создания и изменения файлов на диске
            var watchers = new List<FileSystemWatcher>();
            string[] watchPaths = { Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData) };
            foreach (var wp in watchPaths.Where(Directory.Exists).Distinct())
            {
                try
                {
                    var fsw = new FileSystemWatcher(wp) { IncludeSubdirectories = true, EnableRaisingEvents = true };
                    void OnFileEvent(string act, string fullPath)
                    {
                        if (fullPath.Contains("KillSwitch", StringComparison.OrdinalIgnoreCase)) return;
                        var hit = WatchlistStorage.GetWatchedAll().FirstOrDefault(w => fullPath.Contains(w, StringComparison.OrdinalIgnoreCase));
                        if (hit != null) win.Dispatcher.Invoke(() => LogFeed($"[FILE {act}] ({hit}) -> {fullPath}"));
                    }
                    fsw.Created += (_, e) => OnFileEvent("СОЗДАН", e.FullPath);
                    fsw.Changed += (_, e) => OnFileEvent("ИЗМЕНЁН", e.FullPath);
                    fsw.Deleted += (_, e) => OnFileEvent("УДАЛЁН", e.FullPath);
                    watchers.Add(fsw);
                }
                catch { }
            }

            win.Closed += (_, _) => { foreach (var w in watchers) w.Dispose(); };
            Grid.SetRow(bar, 0); Grid.SetRow(grid, 1); Grid.SetRow(feed, 2);
            root.Children.Add(bar); root.Children.Add(grid); root.Children.Add(feed);
            win.Content = root; win.Show();
        }
    }
}
