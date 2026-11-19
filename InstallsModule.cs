using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillSwitch
{
    public class InstalledItem
    {
        public string Name { get; set; } = "";
        public string Publisher { get; set; } = "";
        public string InstallDateStr { get; set; } = "";
        public DateTime ParsedDate { get; set; }
        public string UninstallCmd { get; set; } = "";
        public string RiskNote { get; set; } = "Норма";
        public string TagColor => TagStorage.Get(Name).ColorHex;
        public string UserNote => TagStorage.Get(Name).Note;
    }

    public static partial class InstallsModule
    {
        private static CancellationTokenSource? _cts;

        public static UIElement BuildView(MainWindow main)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            var btnRecent = new Button { Content = "🚨 НАЙТИ СВЕЖАК ЗА (мин):", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B91C1C")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 6, 0) };
            var tbMins = new TextBox { Text = "30", Width = 50, Height = 30, FontSize = 13, Padding = new Thickness(6, 2, 6, 2), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252525")), Foreground = Brushes.White, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };

            var btnStart = new Button { Content = "▶ ВСЕ УСТАНОВКИ", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnStop = new Button { Content = "⏹ СТОП", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), IsEnabled = false };

            var btnWatch = new Button { Content = "🎯 Отслеживать действия", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(10, 0, 0, 0) };
            
            topBar.Children.Add(btnRecent); topBar.Children.Add(tbMins); topBar.Children.Add(btnStart); topBar.Children.Add(btnStop); topBar.Children.Add(btnWatch);

            var grid = UiGridHelper.CreateGrid(it => { if (it is InstalledItem x) HistoryWindow.ShowForApp(main, x.Name.Split(' ').First()); },
                ("Программа / Папка", "Name", 240), ("Издатель / Путь на диске", "Publisher", 260), ("Время", "InstallDateStr", 120), ("Статус", "RiskNote", 170));

            btnWatch.Click += (_, _) => { if (grid.SelectedItem is InstalledItem x) { string k = x.Name.Split(' ').First(); WatchlistStorage.AddWatchlist(k); TagStorage.SetColor(x.Name, "#EF4444"); grid.Items.Refresh(); MinerHunterWindow.StartHunt(main); } };
            var ctx = new ContextMenu();
            ctx.Items.Add(TagMenuHelper.BuildTagSubMenu(() => (grid.SelectedItem as InstalledItem)?.Name, () => grid.Items.Refresh()));
            ctx.Items.Add(new Separator());
            var mNuke = new MenuItem { Header = "💀 УБИТЬ И СНЕСТИ СО ВСЕМИ МОНАТКАМИ (Под ноль)" };
            var mToProc = new MenuItem { Header = "⚙️ Найти и открыть в Процессах" };
            var mToStart = new MenuItem { Header = "🚀 Проверить в Автозапуске" };
            var mToTasks = new MenuItem { Header = "⏰ Проверить в Планировщике задач" };
            var mHist = new MenuItem { Header = "📜 Хронология событий (Shift+Клик)" };
            ctx.Items.Add(mNuke); ctx.Items.Add(new Separator()); ctx.Items.Add(mToProc); ctx.Items.Add(mToStart); ctx.Items.Add(mToTasks); ctx.Items.Add(mHist);
            grid.ContextMenu = ctx;

            string GetKey(InstalledItem it) => it.Name.Split(' ').First();
            mNuke.Click += async (_, _) => { if (grid.SelectedItem is InstalledItem it) { main.LogConsole($"[NUKE] Экстренное уничтожение '{it.Name}'..."); await Task.Run(() => PurgeProgram(it, main)); } };
            mToProc.Click += (_, _) => { if (grid.SelectedItem is InstalledItem it) main.OpenProcessWithFilter(GetKey(it)); };
            mToStart.Click += (_, _) => { if (grid.SelectedItem is InstalledItem it) main.SwitchTab("Startup", GetKey(it)); };
            mToTasks.Click += (_, _) => { if (grid.SelectedItem is InstalledItem it) main.SwitchTab("Tasks", GetKey(it)); };
            mHist.Click += (_, _) => { if (grid.SelectedItem is InstalledItem it) HistoryWindow.ShowForApp(main, GetKey(it)); };

            List<InstalledItem> allItems = new();
            main.SearchBox.TextChanged += (_, _) => { string q = main.SearchBox.Text.Trim(); grid.ItemsSource = string.IsNullOrEmpty(q) ? allItems : allItems.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList(); };

            btnRecent.Click += async (_, _) =>
            {
                _cts?.Cancel(); _cts = new CancellationTokenSource();
                int mins = int.TryParse(tbMins.Text, out int m) && m > 0 ? m : 30;
                main.LogConsole($"[SCAN] Поиск всего, что появилось на диске за последние {mins} мин...");
                allItems = await Task.Run(() => ScanRecentDrops(mins, _cts.Token));
                grid.ItemsSource = allItems;
                main.LogConsole($"[SCAN] Найдено свежих объектов: {allItems.Count}.");
            };

            btnStart.Click += async (_, _) => { _cts?.Cancel(); _cts = new CancellationTokenSource(); btnStart.IsEnabled = false; btnStop.IsEnabled = true; allItems = await Task.Run(() => ScanInstalls(80, "", "", _cts.Token)); grid.ItemsSource = allItems; btnStart.IsEnabled = true; btnStop.IsEnabled = false; main.LogConsole($"[SCAN] Загружено программ: {allItems.Count}"); };
            btnStop.Click += (_, _) => { _cts?.Cancel(); btnStop.IsEnabled = false; btnStart.IsEnabled = true; };

            btnStart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Grid.SetRow(topBar, 0); Grid.SetRow(grid, 1);
            root.Children.Add(topBar); root.Children.Add(grid);
            return root;
        }
    }
}




