using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace KillSwitch
{
    public class StartupItem
    {
        public string Name { get; set; } = "";
        public string Command { get; set; } = "";
        public string Location { get; set; } = "";
        public string Status { get; set; } = "";
        public string TagColor => TagStorage.Get(Name).ColorHex;
        public string UserNote => TagStorage.Get(Name).Note;
    }

    public static partial class StartupAndTasksModule
    {
        public static UIElement BuildStartupView(MainWindow main, string filter = "")
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var btnScan = new Button { Content = "▶ СКАН АВТОЗАПУСКА", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnAdd = new Button { Content = "➕ Добавить программу", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6) };
            var btnWatch = new Button { Content = "🎯 Отслеживать действия", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0) };
            
            topBar.Children.Add(btnScan); topBar.Children.Add(btnAdd); topBar.Children.Add(btnWatch);

            var grid = UiGridHelper.CreateGrid(it => { if (it is StartupItem x) HistoryWindow.ShowForApp(main, x.Name.Split(' ').First()); },
                ("Имя записи", "Name", 240), ("Команда / Путь", "Command", 320), ("Раздел", "Location", 120), ("Статус", "Status", 160));

            btnWatch.Click += (_, _) => { if (grid.SelectedItem is StartupItem x) { string k = x.Name.Split(' ').First(); WatchlistStorage.AddWatchlist(k); TagStorage.SetColor(x.Name, "#EF4444"); grid.Items.Refresh(); MinerHunterWindow.StartHunt(main); } };
            var ctx = new ContextMenu();
            ctx.Items.Add(TagMenuHelper.BuildTagSubMenu(() => (grid.SelectedItem as StartupItem)?.Name, () => grid.Items.Refresh()));
            var mDel = new MenuItem { Header = "🔥 Удалить из реестра навсегда" };
            var mToProc = new MenuItem { Header = "⚙️ Найти в Процессах" };
            ctx.Items.Add(new Separator()); ctx.Items.Add(mDel); ctx.Items.Add(mToProc);
            grid.ContextMenu = ctx;

            List<StartupItem> allStartup = new();
            void ApplyStartupFilter()
            {
                string q = !string.IsNullOrEmpty(filter) ? filter : main.SearchBox.Text.Trim();
                grid.ItemsSource = string.IsNullOrEmpty(q) ? allStartup : allStartup.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Command.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            main.SearchBox.TextChanged += (_, _) => { filter = ""; ApplyStartupFilter(); };

            async Task Load()
            {
                allStartup = await Task.Run(() => ScanStartup());
                ApplyStartupFilter();
                main.LogConsole($"[STARTUP] Найдено записей: {allStartup.Count}");
            }

            btnAdd.Click += async (_, _) =>
            {
                var dlg = new OpenFileDialog { Filter = "Программы (*.exe;*.bat;*.cmd)|*.exe;*.bat;*.cmd|Все файлы (*.*)|*.*", Title = "Выберите файл для добавления в автозапуск" };
                if (dlg.ShowDialog() == true)
                {
                    string name = Path.GetFileNameWithoutExtension(dlg.FileName);
                    using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
                    k.SetValue(name, $"\"{dlg.FileName}\"");
                    main.LogConsole($"[STARTUP] Добавлено в автозапуск: {name}");
                    await Load();
                }
            };

            grid.MouseDoubleClick += async (_, _) =>
            {
                if (grid.SelectedItem is not StartupItem s) return;
                if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift)
                {
                    string cleanPath = s.Command.Trim('"').Split(new[] { ".exe" }, StringSplitOptions.None).First() + ".exe";
                    if (File.Exists(cleanPath)) Process.Start("explorer.exe", $"/select,\"{cleanPath}\"");
                    return;
                }
                bool nextState = s.Status.Contains("Отключён");
                SetApproved(s.Name, nextState);
                main.LogConsole($"[STARTUP] {s.Name} -> {(nextState ? "Включён" : "Отключён")}");
                await Load();
            };

            mDel.Click += async (_, _) => { if (grid.SelectedItem is StartupItem s) { DelRun(s); await Load(); } };
            mToProc.Click += (_, _) => { if (grid.SelectedItem is StartupItem s) main.OpenProcessWithFilter(s.Name.Split(' ').First()); };
            btnScan.Click += async (_, _) => await Load();
            _ = Load();

            Grid.SetRow(topBar, 0); Grid.SetRow(grid, 1);
            root.Children.Add(topBar); root.Children.Add(grid);
            return root;
        }
    }
}





