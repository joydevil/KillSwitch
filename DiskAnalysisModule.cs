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

namespace KillSwitch
{
    public class DiskEntry
    {
        public string Name { get; set; } = "";
        public string FullPath { get; set; } = "";
        public long SizeBytes { get; set; }
        public string SizeStr { get; set; } = "";
        public bool IsDir { get; set; }
        public string TagColor => IsDir ? "#3B82F6" : "#22C55E";
        public string UserNote => FullPath;
    }

    public static class DiskAnalysisModule
    {
        public static UIElement BuildView(MainWindow main)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 12) };
            var cbDrive = new ComboBox { Width = 105, Height = 32, FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            foreach (var d in DriveInfo.GetDrives().Where(x => x.IsReady)) cbDrive.Items.Add(d.Name);
            cbDrive.SelectedIndex = 0;

            var btnScan = new Button { Content = "▶ СКАН ДИСКА", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#166534")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(0, 0, 8, 0) };
            var btnBack = new Button { Content = "⬅ Назад", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 6, 0) };
            var btnFwd = new Button { Content = "➡ Вперёд", Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 14, 0) };
            var lblStatus = new TextBlock { Text = "", Foreground = Brushes.Gold, FontWeight = FontWeights.Bold, FontSize = 13, VerticalAlignment = VerticalAlignment.Center };

            top.Children.Add(cbDrive); top.Children.Add(btnScan); top.Children.Add(btnBack); top.Children.Add(btnFwd); top.Children.Add(lblStatus);

            var split = new Grid();
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });
            split.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.35, GridUnitType.Star) });

            var grid = UiGridHelper.CreateGrid(null, ("Папка / Файл", "Name", 340), ("Размер", "SizeStr", 120));
            var mapPanel = new WrapPanel { Margin = new Thickness(12, 0, 0, 0) };
            var mapScroll = new ScrollViewer { Content = mapPanel, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#141414")) };

            var backStack = new Stack<string>();
            var fwdStack = new Stack<string>();
            string currentPath = cbDrive.SelectedItem?.ToString() ?? "C:\\";
            var blockMap = new Dictionary<string, Border>();

            string FormatSize(long b) => b >= 1073741824 ? $"{Math.Round(b / 1073741824.0, 2)} ГБ" : (b >= 1048576 ? $"{Math.Round(b / 1048576.0, 1)} МБ" : $"{Math.Round(b / 1024.0, 0)} КБ");

            long GetDirSizeSafe(string path)
            {
                long total = 0;
                try
                {
                    foreach (var f in Directory.EnumerateFiles(path)) try { total += new FileInfo(f).Length; } catch { }
                    foreach (var d in Directory.EnumerateDirectories(path)) total += GetDirSizeSafe(d);
                }
                catch { }
                return total;
            }

            async Task NavigateTo(string dirPath, bool recordHistory = true)
            {
                if (recordHistory && !string.IsNullOrEmpty(currentPath) && currentPath != dirPath)
                {
                    backStack.Push(currentPath);
                    fwdStack.Clear();
                }
                currentPath = dirPath;
                btnScan.IsEnabled = false;
                lblStatus.Text = $"⏳ Идёт сканирование: {dirPath} ...";
                main.LogConsole($"[DISK] Сканирование каталога: {dirPath}");

                var items = await Task.Run(() =>
                {
                    var res = new List<DiskEntry>();
                    try
                    {
                        foreach (var d in Directory.GetDirectories(dirPath))
                        {
                            long sz = GetDirSizeSafe(d);
                            res.Add(new DiskEntry { Name = "📁 " + Path.GetFileName(d), FullPath = d, SizeBytes = sz, SizeStr = FormatSize(sz), IsDir = true });
                        }
                        foreach (var f in Directory.GetFiles(dirPath))
                        {
                            long sz = new FileInfo(f).Length;
                            res.Add(new DiskEntry { Name = "📄 " + Path.GetFileName(f), FullPath = f, SizeBytes = sz, SizeStr = FormatSize(sz), IsDir = false });
                        }
                    }
                    catch { }
                    return res.OrderByDescending(x => x.SizeBytes).Take(80).ToList();
                });

                grid.ItemsSource = items;
                mapPanel.Children.Clear();
                blockMap.Clear();
                long max = Math.Max(1, items.FirstOrDefault()?.SizeBytes ?? 1);
                string[] palette = { "#1D4ED8", "#0F766E", "#B45309", "#6D28D9", "#BE123C", "#15803D" };
                int idx = 0;

                foreach (var it in items.Take(30))
                {
                    double ratio = Math.Max(0.16, (double)it.SizeBytes / max);
                    var box = new Border
                    {
                        Width = 115 + ratio * 190, Height = 58 + ratio * 58, Margin = new Thickness(4), Padding = new Thickness(7),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(palette[idx++ % palette.Length])),
                        BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(5), Cursor = Cursors.Hand
                    };
                    var sp = new StackPanel();
                    sp.Children.Add(new TextBlock { Text = it.Name, Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis });
                    sp.Children.Add(new TextBlock { Text = it.SizeStr, Foreground = Brushes.LightYellow, FontSize = 11 });
                    box.Child = sp;

                    box.MouseLeftButtonDown += async (_, e) =>
                    {
                        grid.SelectedItem = it;
                        grid.ScrollIntoView(it);
                        if (e.ClickCount == 2)
                        {
                            if (it.IsDir) await NavigateTo(it.FullPath);
                            else Process.Start(new ProcessStartInfo(it.FullPath) { UseShellExecute = true });
                        }
                    };

                    blockMap[it.FullPath] = box;
                    mapPanel.Children.Add(box);
                }

                lblStatus.Text = $"✅ Готово: {dirPath}";
                btnScan.IsEnabled = true;
            }

            grid.SelectionChanged += (_, _) =>
            {
                foreach (var b in blockMap.Values) b.BorderBrush = Brushes.Transparent;
                if (grid.SelectedItem is DiskEntry d && blockMap.TryGetValue(d.FullPath, out var target)) target.BorderBrush = Brushes.White;
            };

            grid.MouseDoubleClick += async (_, _) =>
            {
                if (grid.SelectedItem is DiskEntry d)
                {
                    if (d.IsDir) await NavigateTo(d.FullPath);
                    else Process.Start(new ProcessStartInfo(d.FullPath) { UseShellExecute = true });
                }
            };

            // Поддержка боковых кнопок мыши (Вперёд / Назад под большой палец)
            root.PreviewMouseDown += async (_, e) =>
            {
                if (e.ChangedButton == MouseButton.XButton1 && backStack.Count > 0)
                {
                    fwdStack.Push(currentPath);
                    await NavigateTo(backStack.Pop(), false);
                }
                else if (e.ChangedButton == MouseButton.XButton2 && fwdStack.Count > 0)
                {
                    backStack.Push(currentPath);
                    await NavigateTo(fwdStack.Pop(), false);
                }
            };

            btnBack.Click += async (_, _) => { if (backStack.Count > 0) { fwdStack.Push(currentPath); await NavigateTo(backStack.Pop(), false); } };
            btnFwd.Click += async (_, _) => { if (fwdStack.Count > 0) { backStack.Push(currentPath); await NavigateTo(fwdStack.Pop(), false); } };
            btnScan.Click += async (_, _) => await NavigateTo(cbDrive.SelectedItem?.ToString() ?? "C:\\");
            

            Grid.SetColumn(grid, 0); Grid.SetColumn(mapScroll, 1);
            split.Children.Add(grid); split.Children.Add(mapScroll);
            Grid.SetRow(top, 0); Grid.SetRow(split, 1);
            root.Children.Add(top); root.Children.Add(split);
            return root;
        }
    }
}


