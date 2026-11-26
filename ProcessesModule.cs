using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace KillSwitch
{
    public static partial class ProcessesModule
    {
        private static CancellationTokenSource? _cts;

        public static UIElement BuildView(MainWindow main)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topBar = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) };
            var btnScan = new Button { Content = "▶ СКАН ПРОЦЕССОВ", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnStop = new Button { Content = "⏹ СТОП", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#991B1B")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6), IsEnabled = false };
            var btnWatch = new Button { Content = "🎯 Отслеживать действия", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#B45309")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(12, 0, 0, 0) };
            var cbNetOnly = new CheckBox { Content = "🌐 Только с сетью", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38BDF8")), FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), IsChecked = false };
            var cbWinProc = new CheckBox { Content = "Процессы Windows", Foreground = Brushes.LightGray, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0), IsChecked = false };
            topBar.Children.Add(btnScan); topBar.Children.Add(btnStop); topBar.Children.Add(btnWatch); topBar.Children.Add(cbNetOnly); topBar.Children.Add(cbWinProc);

            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star), MinWidth = 260 });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.25, GridUnitType.Star), MinWidth = 280 });

            var splitter = new GridSplitter { Width = 6, HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E2E2E")), Cursor = Cursors.SizeWE, ToolTip = "Потяните влево или вправо для изменения ширины" };

            var grid = UiGridHelper.CreateGrid(it => { if (it is ProcItem x) HistoryWindow.ShowForApp(main, x.Name); },
                ("PID", "Pid", 58), ("Приложение / Детали процесса", "DisplayName", 250), ("ОЗУ", "RamMb", 72), ("Статус / Сеть", "Risk", 135));
            btnWatch.Click += (_, _) => { if (grid.SelectedItem is ProcItem x) { WatchlistStorage.AddWatchlist(x.Name); TagStorage.SetColor(x.Name, "#EF4444"); grid.Items.Refresh(); MinerHunterWindow.StartHunt(main); } };
            var ctx = new ContextMenu();
            var mClose = new MenuItem { Header = "⏹ Закрыть мягко" };
            var mKill = new MenuItem { Header = "💀 Убить принудительно (Дерево)" };
            var mFreeze = new MenuItem { Header = "❄️ Заморозить в памяти" };
            var mUnfreeze = new MenuItem { Header = "☀️ Разморозить" };
            var mBlock = new MenuItem { Header = "🚫 Отрубить интернет (Firewall)" };
            var mHist = new MenuItem { Header = "📜 Хронология событий (Shift+Клик)" };
            var mDump = new MenuItem { Header = "📄 Сохранить DevOps-отчёт на Рабочий стол" };
            ctx.Items.Add(TagMenuHelper.BuildTagSubMenu(() => (grid.SelectedItem as ProcItem)?.Name, () => grid.Items.Refresh()));
            ctx.Items.Add(new Separator()); ctx.Items.Add(mClose); ctx.Items.Add(mKill); ctx.Items.Add(mFreeze); ctx.Items.Add(mUnfreeze); ctx.Items.Add(mBlock);
            ctx.Items.Add(new Separator()); ctx.Items.Add(mHist); ctx.Items.Add(mDump);
            grid.ContextMenu = ctx;

            mClose.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) { try { Process.GetProcessById(p.Pid).CloseMainWindow(); } catch { } } };
            mKill.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) { try { Process.GetProcessById(p.Pid).Kill(true); main.LogConsole($"[KILL] {p.Name} уничтожен."); } catch (Exception ex) { main.LogConsole($"[ERR] {ex.Message}"); } } };
            mFreeze.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) ToggleFreeze(p.Pid, true, main); };
            mUnfreeze.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) ToggleFreeze(p.Pid, false, main); };
            mBlock.Click += (_, _) => { if (grid.SelectedItem is ProcItem p && System.IO.File.Exists(p.Path)) { Process.Start(new ProcessStartInfo("netsh", $"advfirewall firewall add rule name=\"BLOCK_{p.Name}\" dir=out action=block program=\"{p.Path}\"") { CreateNoWindow = true, UseShellExecute = false }); main.LogConsole($"[FW] Сеть закрыта для {p.Name}"); } };
            mHist.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) HistoryWindow.ShowForApp(main, p.Name); };
            mDump.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) main.LogConsole($"[DUMP] Сохранено: {ExportDevOpsReport(p)}"); };

            var rightBox = new Border { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#161616")), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E2E2E")), BorderThickness = new Thickness(1), Padding = new Thickness(12) };
            var rightScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            var rightStack = new StackPanel();

            var lblTitle = new TextBlock { Text = "Выберите процесс слева", FontSize = 15, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 6) };
            var roleBox = new TextBox { Text = "Пояснение роли, аргументов запуска и статуса.", IsReadOnly = true, MaxHeight = 95, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E1E1E")), Foreground = Brushes.Gold, BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333")), FontSize = 12, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(6), Margin = new Thickness(0, 0, 0, 6) };
            var lblPath = new TextBlock { Text = "Путь: — (ЛКМ: копировать | Shift+ЛКМ: папка)", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#93C5FD")), FontSize = 11, TextWrapping = TextWrapping.Wrap, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 0, 6) };
            var lblNet = new TextBlock { Text = "Соединения: —", Foreground = Brushes.LightGray, FontSize = 11, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };

            var traceBtns = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            var btnPing = new Button { Content = "📶 Пинг", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#047857")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(0, 0, 6, 4), ToolTip = "Пинг активного IP процесса (или 1.1.1.1)" };
            var btnTrace = new Button { Content = "📡 Трассировка", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E3A8A")), Foreground = Brushes.White, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 6, 4), IsEnabled = false };
            var btnCopyTrace = new Button { Content = "📋 Копировать", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 6, 4) };
            var btnShotTrace = new Button { Content = "📸 Скрин в буфер", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0F766E")), Foreground = Brushes.White, Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(0, 0, 0, 4) };
            traceBtns.Children.Add(btnPing); traceBtns.Children.Add(btnTrace); traceBtns.Children.Add(btnCopyTrace); traceBtns.Children.Add(btnShotTrace);

            var traceOut = new TextBox { MinHeight = 150, MaxHeight = 260, IsReadOnly = true, Background = Brushes.Black, Foreground = Brushes.LightGreen, FontFamily = new FontFamily("Consolas"), FontSize = 11, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            rightStack.Children.Add(lblTitle); rightStack.Children.Add(roleBox); rightStack.Children.Add(lblPath); rightStack.Children.Add(lblNet); rightStack.Children.Add(traceBtns); rightStack.Children.Add(traceOut);
            rightScroll.Content = rightStack;
            rightBox.Child = rightScroll;
            string currentPath = "";
            lblPath.MouseLeftButtonDown += (_, _) => { if (string.IsNullOrEmpty(currentPath) || !System.IO.File.Exists(currentPath)) return; if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift) Process.Start("explorer.exe", $"/select,\"{currentPath}\""); else { Clipboard.SetText(currentPath); main.LogConsole($"[COPY] Путь скопирован: {currentPath}"); } };
            btnCopyTrace.Click += (_, _) => { Clipboard.SetText($"{lblTitle.Text}\n{roleBox.Text}\n{lblPath.Text}\n{lblNet.Text}\n\n{traceOut.Text}"); main.LogConsole("[COPY] Текст досье скопирован."); };
            btnShotTrace.Click += (_, _) => { var snap = new StackPanel { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#121212")), Width = 620 }; snap.Children.Add(new TextBlock { Text = lblTitle.Text, FontSize = 16, FontWeight = FontWeights.Bold, Foreground = Brushes.Cyan, Margin = new Thickness(12, 12, 12, 4) }); snap.Children.Add(new TextBlock { Text = $"{roleBox.Text}\n{lblPath.Text}\n{lblNet.Text}", FontSize = 12, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 0, 12, 8) }); snap.Children.Add(new TextBlock { Text = traceOut.Text, FontFamily = new FontFamily("Consolas"), FontSize = 12, Foreground = Brushes.LightGreen, Margin = new Thickness(12, 0, 12, 12) }); snap.Measure(new Size(620, double.PositiveInfinity)); snap.Arrange(new Rect(snap.DesiredSize)); var rtb = new RenderTargetBitmap((int)snap.ActualWidth, (int)snap.ActualHeight, 96, 96, PixelFormats.Pbgra32); rtb.Render(snap); Clipboard.SetImage(rtb); main.LogConsole("[SHOT] Скриншот досье скопирован в буфер!"); };

            List<ProcItem> flatView = new(); List<ProcItem> groupedSource = new(); HashSet<string> expanded = new(StringComparer.OrdinalIgnoreCase);
            void RefreshTree()
            {
                flatView.Clear(); string q = main.SearchBox.Text.Trim().Trim(',');
                foreach (var g in groupedSource)
                {
                    bool isWin = g.Path.Contains(@"\Windows\", StringComparison.OrdinalIgnoreCase) || g.Path.StartsWith("Защищён");
                    if (cbWinProc.IsChecked != true && isWin) continue;
                    if (cbNetOnly.IsChecked == true && !g.HasNetwork) continue;
                    if (!string.IsNullOrEmpty(q) && !g.Name.Contains(q, StringComparison.OrdinalIgnoreCase) && !g.RoleExplain.Contains(q, StringComparison.OrdinalIgnoreCase)) continue;
                    bool exp = expanded.Contains(g.Name);
                    if (g.IsGroup) g.DisplayName = $"{(exp ? "▼" : "▶")} {g.Name}.exe [{g.Children.Count} проц.]";
                    flatView.Add(g);
                    if (g.IsGroup && exp) foreach (var ch in g.Children) { string shortRole = ch.RoleExplain.Length > 55 ? ch.RoleExplain.Substring(0, 55) + "..." : ch.RoleExplain; ch.DisplayName = $"    ↳ [{ch.Pid}] {shortRole}"; flatView.Add(ch); }
                }
                grid.ItemsSource = null; grid.ItemsSource = flatView;
            }

            grid.MouseDoubleClick += (_, _) => { if (grid.SelectedItem is ProcItem p && p.IsGroup) { if (!expanded.Remove(p.Name)) expanded.Add(p.Name); RefreshTree(); } };
            main.SearchBox.TextChanged += (_, _) => RefreshTree();
            cbWinProc.Checked += (_, _) => RefreshTree(); cbWinProc.Unchecked += (_, _) => RefreshTree();
            cbNetOnly.Checked += (_, _) => RefreshTree(); cbNetOnly.Unchecked += (_, _) => RefreshTree();
            btnScan.Click += async (_, _) => { _cts?.Cancel(); _cts = new CancellationTokenSource(); btnScan.IsEnabled = false; btnStop.IsEnabled = true; groupedSource = await Task.Run(() => ScanGroupedProcesses(_cts.Token)); RefreshTree(); btnScan.IsEnabled = true; btnStop.IsEnabled = false; main.LogConsole($"[PROC] Сгруппировано: {groupedSource.Count} (с сетью: {groupedSource.Count(x => x.HasNetwork)})"); };
            btnStop.Click += (_, _) => { _cts?.Cancel(); btnStop.IsEnabled = false; btnScan.IsEnabled = true; };

            string? activeIp = null;
            grid.SelectionChanged += (_, _) => { if (grid.SelectedItem is not ProcItem p) return; currentPath = p.Path; lblTitle.Text = $"{p.Name}.exe (PID: {p.Pid}) — {p.RamMb}"; roleBox.Text = $"{p.RoleExplain}\n{p.DetailedExplain}"; lblPath.Text = $"📂 Путь: {p.Path}  (ЛКМ: копировать | Shift+ЛКМ: папка)"; lblNet.Text = $"🌐 Соединения:\n{GetProcessConnection(p.Pid, out activeIp)}"; btnTrace.IsEnabled = !string.IsNullOrEmpty(activeIp); traceOut.Text = string.IsNullOrEmpty(activeIp) ? "Внешних IP у процесса нет (Пинг проверит канал до 1.1.1.1)." : $"Цель: {activeIp}"; };
            btnPing.Click += async (_, _) => { string target = string.IsNullOrEmpty(activeIp) ? "1.1.1.1" : activeIp; btnPing.IsEnabled = false; traceOut.Text = $"📶 Пинг до {target} (4 пакета)...\n"; await Task.Run(() => RunPingTest(target, l => main.Dispatcher.Invoke(() => { traceOut.AppendText(l + "\n"); traceOut.ScrollToEnd(); }))); btnPing.IsEnabled = true; };
            btnTrace.Click += async (_, _) => { if (string.IsNullOrEmpty(activeIp)) return; btnTrace.IsEnabled = false; traceOut.Text = $"📡 Трассировка до {activeIp}...\n"; string ip = activeIp; await Task.Run(() => RunTraceRoute(ip, l => main.Dispatcher.Invoke(() => { traceOut.AppendText(l + "\n"); traceOut.ScrollToEnd(); }))); btnTrace.IsEnabled = true; };

            Grid.SetColumn(grid, 0); Grid.SetColumn(splitter, 1); Grid.SetColumn(rightBox, 2);
            split.Children.Add(grid); split.Children.Add(splitter); split.Children.Add(rightBox);
            btnScan.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Grid.SetRow(topBar, 0); Grid.SetRow(split, 1);
            root.Children.Add(topBar); root.Children.Add(split);
            return root;
        }
    }
}
