using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace KillSwitch
{
    public static partial class StartupAndTasksModule
    {
        private static List<StartupItem> ScanStartup()
        {
            var list = new List<StartupItem>();
            using var appKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            void Read(RegistryKey rk, string sub, string loc)
            {
                using var k = rk.OpenSubKey(sub);
                if (k == null) return;
                foreach (var name in k.GetValueNames())
                {
                    string st = "Активен";
                    if (appKey?.GetValue(name) is byte[] b && b.Length > 0 && b.First() == 3)
                        st = "⏸ Отключён в системе";
                    list.Add(new StartupItem { Name = name, Command = k.GetValue(name)?.ToString() ?? "", Location = loc, Status = st });
                }
            }
            Read(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "HKCU\\Run");
            Read(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "HKLM\\Run");
            return list;
        }

        private static void SetApproved(string name, bool enable)
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
            k.SetValue(name, enable ? new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } : new byte[] { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
        }

        private static void DelRun(StartupItem s)
        {
            var rk = s.Location.StartsWith("HKCU") ? Registry.CurrentUser : Registry.LocalMachine;
            using var k = rk.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            k?.DeleteValue(s.Name, false);
        }
        public static UIElement BuildTasksView(MainWindow main, string filter = "")
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topBar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var btnScan = new Button { Content = "▶ СКАН ПЛАНИРОВЩИКА", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnNew = new Button { Content = "➕ Новая задача", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6) };
            var btnWatch = new Button { Content = "🎯 Отслеживать действия", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(8, 0, 0, 0) };
            
            topBar.Children.Add(btnScan); topBar.Children.Add(btnNew); topBar.Children.Add(btnWatch);

            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.6, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.1, GridUnitType.Star) });

            var grid = UiGridHelper.CreateGrid(it => { if (it is StartupItem x) HistoryWindow.ShowForApp(main, x.Name.Split(' ').First()); },
                ("Задача", "Name", 240), ("Запускаемый файл", "Command", 230), ("Статус", "Status", 110));

            var rightBox = new Border { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#161616")), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E2E2E")), BorderThickness = new Thickness(1), Margin = new Thickness(12, 0, 0, 0), Padding = new Thickness(12) };
            var rStack = new StackPanel();
            var lblTitle = new TextBlock { Text = "Выберите задачу слева", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), Margin = new Thickness(0, 0, 0, 8) };
            var lblDesc = new TextBlock { Text = "Подробное описание задачи, триггер запуска и последнее время срабатывания.", Foreground = Brushes.LightGray, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
            var btnRestart = new Button { Content = "🔄 Перезапустить задачу сейчас", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, Padding = new Thickness(10, 6, 10, 6), IsEnabled = false };
            rStack.Children.Add(lblTitle); rStack.Children.Add(lblDesc); rStack.Children.Add(btnRestart);
            rightBox.Child = rStack;

            btnWatch.Click += (_, _) => { if (grid.SelectedItem is StartupItem x) { string k = x.Name.Split(' ').First(); WatchlistStorage.AddWatchlist(k); TagStorage.SetColor(x.Name, "#EF4444"); grid.Items.Refresh(); MinerHunterWindow.StartHunt(main); } };
            var ctx = new ContextMenu();
            ctx.Items.Add(TagMenuHelper.BuildTagSubMenu(() => (grid.SelectedItem as StartupItem)?.Name, () => grid.Items.Refresh()));
            var mRun = new MenuItem { Header = "🔄 Перезапустить задачу" };
            var mDis = new MenuItem { Header = "⏸ Отключить задачу" };
            var mDel = new MenuItem { Header = "🔥 Удалить задачу навсегда" };
            ctx.Items.Add(new Separator()); ctx.Items.Add(mRun); ctx.Items.Add(mDis); ctx.Items.Add(mDel);
            grid.ContextMenu = ctx;
            void OpenTaskEditor(StartupItem? existing)
            {
                var win = new Window { Title = existing == null ? "➕ Создание задачи" : $"✏️ Задача: {existing.Name}", Width = 540, Height = 360, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1C1C1C")), WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = main };
                var sp = new StackPanel { Margin = new Thickness(16) };
                sp.Children.Add(new TextBlock { Text = "Имя задачи * (например: MyGuardCheck)", Foreground = Brushes.LightGray, Margin = new Thickness(0, 0, 0, 4) });
                var tbName = new TextBox { Text = existing?.Name ?? "", IsReadOnly = existing != null, Height = 28, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252525")), Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) };
                sp.Children.Add(tbName);

                sp.Children.Add(new TextBlock { Text = "Путь к программе или скрипту * (например: C:\\Tools\\app.exe)", Foreground = Brushes.LightGray, Margin = new Thickness(0, 0, 0, 4) });
                var tbExe = new TextBox { Text = existing?.Command ?? "", Height = 28, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252525")), Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) };
                sp.Children.Add(tbExe);

                sp.Children.Add(new TextBlock { Text = "Расписание * (ONLOGON — при входе | DAILY — ежедневно | MINUTE — каждую минуту)", Foreground = Brushes.LightGray, Margin = new Thickness(0, 0, 0, 4) });
                var tbSched = new TextBox { Text = "ONLOGON", Height = 28, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252525")), Foreground = Brushes.White, Margin = new Thickness(0, 0, 0, 10) };
                sp.Children.Add(tbSched);

                var lblErr = new TextBlock { Foreground = Brushes.Coral, FontSize = 12, Margin = new Thickness(0, 0, 0, 10) };
                sp.Children.Add(lblErr);

                var btnSave = new Button { Content = "💾 Сохранить задачу", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6) };
                btnSave.Click += (_, _) =>
                {
                    tbName.BorderBrush = string.IsNullOrWhiteSpace(tbName.Text) ? Brushes.Red : Brushes.Gray;
                    tbExe.BorderBrush = string.IsNullOrWhiteSpace(tbExe.Text) ? Brushes.Red : Brushes.Gray;
                    if (string.IsNullOrWhiteSpace(tbName.Text) || string.IsNullOrWhiteSpace(tbExe.Text)) { lblErr.Text = "⚠️ Заполните обязательные поля, подсвеченные красным!"; return; }
                    Process.Start(new ProcessStartInfo("schtasks", $"/Create /TN \"{tbName.Text.Trim()}\" /TR \"\\\"{tbExe.Text.Trim()}\\\"\" /SC {tbSched.Text.Trim()} /F") { CreateNoWindow = true, UseShellExecute = false });
                    main.LogConsole($"[TASK] Сохранена задача: {tbName.Text.Trim()}");
                    win.Close();
                };
                sp.Children.Add(btnSave);
                win.Content = sp; win.ShowDialog();
            }

            List<StartupItem> allTasks = new();
            void ApplyTaskFilter()
            {
                string q = !string.IsNullOrEmpty(filter) ? filter : main.SearchBox.Text.Trim();
                grid.ItemsSource = string.IsNullOrEmpty(q) ? allTasks : allTasks.Where(x => x.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || x.Command.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            main.SearchBox.TextChanged += (_, _) => { filter = ""; ApplyTaskFilter(); };

            async Task Load()
            {
                var items = await Task.Run(() =>
                {
                    var res = new List<StartupItem>();
                    var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -Command \"Get-ScheduledTask | Select-Object TaskName,State,@{N='Act';E={$_.Actions.Execute}},Description | ConvertTo-Csv -NoTypeInformation\"") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true };
                    using var p = Process.Start(psi);
                    foreach (var l in p!.StandardOutput.ReadToEnd().Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Skip(1))
                    {
                        var cols = l.Split(',').Select(x => x.Trim('"')).ToArray();
                        if (cols.Length >= 4) res.Add(new StartupItem { Name = cols.ElementAt(0), Status = cols.ElementAt(1), Command = cols.ElementAt(2), Location = cols.ElementAt(3) });
                    }
                    return res;
                });
                allTasks = items;
                ApplyTaskFilter();
                main.LogConsole($"[TASK] Задач загружено: {allTasks.Count}");
            }

            grid.SelectionChanged += (_, _) =>
            {
                if (grid.SelectedItem is not StartupItem t) return;
                lblTitle.Text = t.Name;
                lblDesc.Text = $"Статус: {t.Status}\nКоманда: {t.Command}\nОписание: {(string.IsNullOrWhiteSpace(t.Location) ? "Системная или пользовательская задача без описания." : t.Location)}";
                btnRestart.IsEnabled = true;
            };

            btnRestart.Click += (_, _) => { if (grid.SelectedItem is StartupItem t) { Process.Start(new ProcessStartInfo("schtasks", $"/End /TN \"{t.Name}\"") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(); Process.Start(new ProcessStartInfo("schtasks", $"/Run /TN \"{t.Name}\"") { CreateNoWindow = true, UseShellExecute = false }); main.LogConsole($"[TASK] Перезапущена: {t.Name}"); } };
            mRun.Click += (_, _) => btnRestart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            mDis.Click += async (_, _) => { if (grid.SelectedItem is StartupItem t) { Process.Start(new ProcessStartInfo("schtasks", $"/Change /TN \"{t.Name}\" /Disable") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(); await Load(); } };
            mDel.Click += async (_, _) => { if (grid.SelectedItem is StartupItem t) { Process.Start(new ProcessStartInfo("schtasks", $"/Delete /TN \"{t.Name}\" /F") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(); await Load(); } };
            grid.MouseDoubleClick += (_, _) => { if (grid.SelectedItem is StartupItem t) TaskEditorWindow.Show(main, t, main.LogConsole); };
            btnNew.Click += async (_, _) => { TaskEditorWindow.Show(main, null, main.LogConsole); await Load(); };
            btnScan.Click += async (_, _) => await Load();
            _ = Load();

            Grid.SetColumn(grid, 0); Grid.SetColumn(rightBox, 1);
            split.Children.Add(grid); split.Children.Add(rightBox);
            Grid.SetRow(topBar, 0); Grid.SetRow(split, 1);
            root.Children.Add(topBar); root.Children.Add(split);
            return root;
        }
    }
}






