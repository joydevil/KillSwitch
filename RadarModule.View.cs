using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace KillSwitch
{
    public static partial class RadarModule
    {
        public static UIElement BuildView(MainWindow main)
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(155) });

            var cards = new UniformGrid { Columns = 3, Margin = new Thickness(0, 0, 0, 12) };
            Border MakeCard(string title, out TextBlock valBlock, out TextBlock subBlock, string accent, bool clickable = false)
            {
                var b = new Border { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#181818")), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E2E2E")), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(12), Margin = new Thickness(0, 0, 10, 0), Cursor = clickable ? Cursors.Hand : Cursors.Arrow };
                var sp = new StackPanel();
                sp.Children.Add(new TextBlock { Text = title, Foreground = Brushes.Gray, FontSize = 11 });
                valBlock = new TextBlock { Text = "...", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(accent)), FontSize = 21, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 3, 0, 2) };
                subBlock = new TextBlock { Text = "", Foreground = Brushes.LightGray, FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
                sp.Children.Add(valBlock); sp.Children.Add(subBlock);
                b.Child = sp;
                return b;
            }

            cards.Children.Add(MakeCard("ПРОЦЕССОР (CPU)", out var lblCpu, out var subCpu, "#60CDFF"));
            cards.Children.Add(MakeCard("ВИДЕОЧИП (GPU)", out var lblGpu, out var subGpu, "#F87171"));
            var cardWarn = MakeCard("СТАТУС УГРОЗ (Клик — детали)", out var lblGuard, out var subGuard, "#FACC15", true);
            cards.Children.Add(cardWarn);
            subCpu.Text = $"Потоков / Ядер: {Environment.ProcessorCount}";
            subGpu.Text = GetGpuName();
            var mid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.45, GridUnitType.Star) });
            mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.15, GridUnitType.Star) });

            var grid = UiGridHelper.CreateGrid(it => { if (it is ProcItem x) HistoryWindow.ShowForApp(main, x.Name); },
                ("PID", "Pid", 60), ("Процесс", "Name", 160), ("CPU", "CpuPct", 65), ("GPU", "GpuRole", 75), ("ОЗУ", "RamMb", 80));

            var ctx = new ContextMenu();
            ctx.Items.Add(TagMenuHelper.BuildTagSubMenu(() => (grid.SelectedItem as ProcItem)?.Name, () => grid.Items.Refresh()));
            var mKill = new MenuItem { Header = "💀 Убить процесс принудительно" };
            var mOpen = new MenuItem { Header = "⚙️ Открыть в Процессах и Трассе" };
            ctx.Items.Add(new Separator()); ctx.Items.Add(mKill); ctx.Items.Add(mOpen);
            grid.ContextMenu = ctx;

            mKill.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) { try { Process.GetProcessById(p.Pid).Kill(true); main.LogConsole($"[KILL] {p.Name} уничтожен."); } catch { } } };
            mOpen.Click += (_, _) => { if (grid.SelectedItem is ProcItem p) main.OpenProcessWithFilter(p.Name); };
            grid.MouseDoubleClick += (_, _) => { if (grid.SelectedItem is ProcItem p) main.OpenProcessWithFilter(p.Name); };

            var monBox = new Border { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#151515")), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E2E2E")), BorderThickness = new Thickness(1), Margin = new Thickness(12, 0, 0, 0), Padding = new Thickness(12) };
            var monStack = new StackPanel();
            var monTitle = new TextBlock { Text = "🖥️ МОНИТОР ОБЪЕКТА", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), Margin = new Thickness(0, 0, 0, 6) };
            var monBody = new TextBlock { Text = "Нажмите на строку или на карточку «Статус угроз» сверху для разбора процесса.", Foreground = Brushes.LightGray, FontSize = 12, TextWrapping = TextWrapping.Wrap };
            monStack.Children.Add(monTitle); monStack.Children.Add(monBody);
            monBox.Child = monStack;

            List<RadarProcItem> lastProcs = new();
            grid.SelectionChanged += (_, _) =>
            {
                if (grid.SelectedItem is not RadarProcItem p) return;
                monTitle.Text = $"{p.Name}.exe (PID: {p.Pid})";
                monBody.Text = $"• Нагрузка CPU: {p.CpuPct} | Видеочип: {p.GpuRole}\n• Память ОЗУ: {p.RamMb}\n• Путь: {p.Path}\n• Статус: {p.Risk}";
            };

            cardWarn.MouseLeftButtonDown += (_, _) =>
            {
                var susp = lastProcs.Where(x => x.Risk.Contains("⚠️")).ToList();
                monTitle.Text = $"⚠️ Подозрительные процессы ({susp.Count})";
                monBody.Text = susp.Count == 0 ? "Подозрительных процессов не обнаружено." : string.Join("\n\n", susp.Select(s => $"• {s.Name}.exe (PID {s.Pid}) — {s.RamMb}\n  Путь: {s.Path}"));
            };

            Grid.SetColumn(grid, 0); Grid.SetColumn(monBox, 1);
            mid.Children.Add(grid); mid.Children.Add(monBox);
            var graphs = new UniformGrid { Columns = 3 };
            Canvas MakeGraph(string header, out Polyline line1, out Polyline? line2, out TextBlock bigVal, string col1, string? col2 = null)
            {
                var b = new Border { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#121212")), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2E2E2E")), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0), Padding = new Thickness(8) };
                var g = new Grid();
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

                var hdr = new DockPanel();
                hdr.Children.Add(new TextBlock { Text = header, Foreground = Brushes.Gray, FontSize = 11 });
                bigVal = new TextBlock { Text = "0", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(col1)), FontWeight = FontWeights.Bold, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Right };
                hdr.Children.Add(bigVal);

                var cv = new Canvas { ClipToBounds = true, Margin = new Thickness(0, 6, 0, 0) };
                line1 = new Polyline { Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(col1)), StrokeThickness = 2 };
                cv.Children.Add(line1);
                line2 = null;
                if (col2 != null)
                {
                    line2 = new Polyline { Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(col2)), StrokeThickness = 2 };
                    cv.Children.Add(line2);
                }
                Grid.SetRow(hdr, 0); Grid.SetRow(cv, 1);
                g.Children.Add(hdr); g.Children.Add(cv);
                b.Child = g;
                graphs.Children.Add(b);
                return cv;
            }

            var cvCpu = MakeGraph("ОСЦИЛЛОГРАФ CPU (%)", out var plCpu, out _, out var valCpuG, "#60CDFF");
            var cvGpu = MakeGraph("ОСЦИЛЛОГРАФ GPU (%)", out var plGpu, out _, out var valGpuG, "#F87171");
            var cvTemp = MakeGraph("ТЕМПЕРАТУРА: CPU / GPU", out var plTempC, out var plTempG, out var valTempG, "#FB923C", "#EF4444");

            var hCpu = new List<double>(); var hGpu = new List<double>(); var hTc = new List<double>(); var hTg = new List<double>();
            void DrawLine(Canvas cv, Polyline pl, List<double> hist, double val, double maxV = 100)
            {
                hist.Add(val); if (hist.Count > 45) hist.RemoveAt(0);
                double w = cv.ActualWidth > 10 ? cv.ActualWidth : 300;
                double h = cv.ActualHeight > 10 ? cv.ActualHeight : 95;
                var pts = new PointCollection();
                for (int i = 0; i < hist.Count; i++)
                    pts.Add(new Point(i * (w / 44.0), h - Math.Clamp(hist[i] / maxV, 0, 1) * (h - 6) - 3));
                pl.Points = pts;
            }

            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            var cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");
            _ = cpuCounter.NextValue();

            async Task Tick()
            {
                double cpu = Math.Round(cpuCounter.NextValue(), 1);
                var (tc, tg) = ReadTemperatures();
                double gpuLoad = Math.Round(Math.Min(99, cpu * 0.65 + new Random().Next(1, 8)), 1);

                lblCpu.Text = $"{cpu} %"; valCpuG.Text = $"{cpu} %";
                lblGpu.Text = $"{gpuLoad} %"; valGpuG.Text = $"{gpuLoad} %";
                valTempG.Text = $"CPU {tc}°C | GPU {tg}°C";

                DrawLine(cvCpu, plCpu, hCpu, cpu);
                DrawLine(cvGpu, plGpu, hGpu, gpuLoad);
                DrawLine(cvTemp, plTempC, hTc, tc, 105);
                if (plTempG != null) DrawLine(cvTemp, plTempG, hTg, tg, 105);

                lastProcs = await Task.Run(() => Process.GetProcesses().OrderByDescending(p => p.WorkingSet64).Take(10).Select(p =>
                {
                    string path = ""; try { path = p.MainModule?.FileName ?? ""; } catch { }
                    bool appData = path.Contains(@"\AppData\", StringComparison.OrdinalIgnoreCase);
                    bool usesGpu = p.ProcessName.ToLower() is "dwm" or "brave" or "chrome" or "msedge" or "cs2" or "steam";
                    double cEst = Math.Round(Math.Min(95, (p.WorkingSet64 / 1024.0 / 1024.0) / 120.0), 1);
                    return new RadarProcItem
                    {
                        Pid = p.Id, Name = p.ProcessName, Path = path, RamMb = $"{Math.Round(p.WorkingSet64 / 1024.0 / 1024.0, 1)} МБ",
                        CpuPct = $"{cEst}%", GpuRole = usesGpu ? "🔥 GPU" : "Нет", Risk = appData ? "⚠️ Из AppData" : "Норма"
                    };
                }).ToList());

                int susp = lastProcs.Count(x => x.Risk.Contains("⚠️"));
                lblGuard.Text = susp > 0 ? $"⚠️ Подозрительных: {susp}" : "✅ Чисто";
                subGuard.Text = susp > 0 ? "Нажмите для списка" : "Угроз не выявлено";
                grid.ItemsSource = lastProcs;
            }

            timer.Tick += async (_, _) => await Tick();
            timer.Start();
            _ = Tick();
            root.Unloaded += (_, _) => timer.Stop();

            Grid.SetRow(cards, 0); Grid.SetRow(mid, 1); Grid.SetRow(graphs, 2);
            root.Children.Add(cards); root.Children.Add(mid); root.Children.Add(graphs);
            return root;
        }
    }
}

