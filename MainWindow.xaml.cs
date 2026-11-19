using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WinForms = System.Windows.Forms;

namespace KillSwitch
{
    public partial class MainWindow : Window
    {
        private string _currentTab = "Radar";
        private WinForms.NotifyIcon? _trayIcon;
        private bool _forceExit = false;
        private bool _isCmdMode = false; public bool GlobalScanRequested { get; set; } = false;
        private TextBox? _bigOutBox;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
            Closing += MainWindow_Closing;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            SetupTrayIcon();
            bool isAdmin = AdminHelper.IsRunAsAdmin();
            if (isAdmin)
            {
                AdminBtn.Content = "🛡️ Админ: АКТИВЕН";
                AdminBtn.Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#16A34A"));
            }

            CbAutoStart.IsChecked = SettingsHelper.IsAutoStartEnabled();
            CbStartMin.IsChecked = SettingsHelper.GetStartMinimized();
            CbCloseTray.IsChecked = SettingsHelper.GetMinimizeOnClose();

            CbAutoStart.Checked += (_, _) => { SettingsHelper.SetAutoStart(true, CbStartMin.IsChecked == true); LogConsole("[CFG] Автозапуск включён."); };
            CbAutoStart.Unchecked += (_, _) => { SettingsHelper.SetAutoStart(false, false); LogConsole("[CFG] Автозапуск отключён."); };
            CbStartMin.Checked += (_, _) => { SettingsHelper.SetStartMinimized(true); LogConsole("[CFG] Старт в трей включён."); };
            CbStartMin.Unchecked += (_, _) => { SettingsHelper.SetStartMinimized(false); LogConsole("[CFG] Старт в трей отключён."); };
            CbCloseTray.Checked += (_, _) => { SettingsHelper.SetMinimizeOnClose(true); LogConsole("[CFG] Сворачивание по X включено."); };
            CbCloseTray.Unchecked += (_, _) => { SettingsHelper.SetMinimizeOnClose(false); LogConsole("[CFG] Закрытие по X обычное."); };

            var args = Environment.GetCommandLineArgs();
            var tabArg = args.FirstOrDefault(a => a.StartsWith("--tab="));
            if (tabArg != null) _currentTab = tabArg.Replace("--tab=", "");

            SwitchTab(_currentTab);
            LogConsole(isAdmin ? "[ADMIN] Права Администратора активны." : "[USER] Запущено без прав Администратора.");
            if (args.Contains("--minimized")) Hide();
        }
        private void SetupTrayIcon()
        {
            _trayIcon = new WinForms.NotifyIcon { Icon = SystemIcons.Shield, Text = "Interceptor Cockpit", Visible = true };
            var menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Открыть пульт", null, (_, _) => { Show(); WindowState = WindowState.Normal; Activate(); });
            menu.Items.Add("Выход", null, (_, _) => { _forceExit = true; _trayIcon.Visible = false; System.Windows.Application.Current.Shutdown(); });
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (_, _) => { Show(); WindowState = WindowState.Normal; Activate(); };
            Closed += (_, _) => { if (_trayIcon != null) _trayIcon.Visible = false; };
        }

        private void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (!_forceExit && SettingsHelper.GetMinimizeOnClose()) { e.Cancel = true; Hide(); }
        }

        private void AdminBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!AdminHelper.IsRunAsAdmin()) AdminHelper.RestartAsAdmin(_currentTab);
            else LogConsole("[ADMIN] Программа уже работает с правами Администратора.");
        }

        private void AlwaysAdmin_Changed(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            bool state = AlwaysAdminCheck.IsChecked == true;
            AdminHelper.SetAlwaysAdmin(state);
            if (state && !AdminHelper.IsRunAsAdmin())
            {
                if (MessageBox.Show("Перезапустить программу прямо сейчас с правами Администратора?", "Режим Администратора", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    AdminHelper.RestartAsAdmin(_currentTab);
            }
        }

        private void ClearSearchBtn_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); SearchBox.Focus(); }
        private void Link_Navigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{e.Uri.AbsoluteUri}\"") { UseShellExecute = true });
            e.Handled = true;
        }
        private void HelpBtn_Click(object sender, RoutedEventArgs e) => HelpWindow.Show(this);
        private void HardwareBtn_Click(object sender, RoutedEventArgs e) => HardwareInfoWindow.Show(this);
        private void SettingsBtn_Click(object sender, RoutedEventArgs e) => SettingsPopup.IsOpen = !SettingsPopup.IsOpen;
        private void SettingsBtn_MouseEnter(object sender, MouseEventArgs e) => SettingsPopup.IsOpen = true;
        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox) return;
            if (e.Key == Key.F1) { e.Handled = true; HelpWindow.Show(this); } else if (e.Key == Key.O) SettingsPopup.IsOpen = !SettingsPopup.IsOpen;
            else if (e.Key == Key.P) { _isCmdMode = false; ShellModeBtn.Content = "PS >"; OpenBigConsole_Click(sender, e); }
            else if (e.Key == Key.C) { _isCmdMode = true; ShellModeBtn.Content = "CMD >"; OpenBigConsole_Click(sender, e); }
            else if (e.Key == Key.Q) Close();
            else if (e.Key == Key.Space) { e.Handled = true; GlobalScanRequested = true; LogConsole("[GLOBAL] Запуск сквозного сканирования всех вкладок..."); SwitchTab(_currentTab); }
        }
        private void MinerHuntBtn_Click(object sender, RoutedEventArgs e) { LogConsole("[HUNTER] Запуск охоты на скрытых майнеров-крыс..."); SwitchTab("Processes"); }
        private void Nav_Click(object sender, RoutedEventArgs e) { if (sender is Button btn && btn.Tag is string tag) SwitchTab(tag); }
        public void OpenProcessWithFilter(string kw) { SearchBox.Text = kw; SwitchTab("Processes"); }
        public void SwitchTab(string tag, string filter = "")
        {
            _currentTab = tag;
            foreach (var child in NavPanel.Children)
            {
                if (child is Button b)
                {
                    bool active = b.Tag?.ToString() == tag;
                    b.Background = active ? new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#2D2D2D")) : System.Windows.Media.Brushes.Transparent;
                    b.Foreground = active ? new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#60CDFF")) : System.Windows.Media.Brushes.White;
                }
            }

            ContentHost.Children.Clear();
            if (tag == "Radar") { ContentHost.Children.Add(RadarModule.BuildView(this)); return; } if (tag == "Disks") { ContentHost.Children.Add(DiskAnalysisModule.BuildView(this)); return; } if (tag == "Installs") { ContentHost.Children.Add(InstallsModule.BuildView(this)); return; }
            if (tag == "Processes") { ContentHost.Children.Add(ProcessesModule.BuildView(this)); return; }
            if (tag == "Startup") { ContentHost.Children.Add(StartupAndTasksModule.BuildStartupView(this, filter)); return; }
            if (tag == "Tasks") { ContentHost.Children.Add(StartupAndTasksModule.BuildTasksView(this, filter)); return; } if (tag == "Network") { ContentHost.Children.Add(NetworkAndHipsModule.BuildView(this)); return; }

            ContentHost.Children.Add(new TextBlock { Text = $"Модуль [{tag}] готов к подключению на следующем шаге...", FontSize = 18, Foreground = System.Windows.Media.Brushes.Gray, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center });
        }

        private void ShellModeBtn_Click(object sender, RoutedEventArgs e)
        {
            _isCmdMode = !_isCmdMode;
            ShellModeBtn.Content = _isCmdMode ? "CMD >" : "PS >";
            ShellModeBtn.Foreground = _isCmdMode ? System.Windows.Media.Brushes.Orange : new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#60CDFF"));
        }

        private void OpenBigConsole_Click(object sender, RoutedEventArgs e)
        {
            var win = new Window { Title = "Монитор терминала", Width = 880, Height = 560, Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#121212")), WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = this };
            var g = new Grid { Margin = new Thickness(12) };
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(110) });
            _bigOutBox = new TextBox { IsReadOnly = true, Background = System.Windows.Media.Brushes.Black, Foreground = System.Windows.Media.Brushes.LightGreen, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 13, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Text = ConsoleOutput.Text };
            var bigIn = new TextBox { AcceptsReturn = true, Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#1E1E1E")), Foreground = System.Windows.Media.Brushes.White, FontFamily = new System.Windows.Media.FontFamily("Consolas"), FontSize = 13, Margin = new Thickness(0, 8, 0, 0) };
            bigIn.KeyDown += async (_, args) => { if (args.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control) { string s = bigIn.Text.Trim(); bigIn.Clear(); if (!string.IsNullOrEmpty(s)) await ExecuteShellCommand(s); } };
            Grid.SetRow(_bigOutBox, 0); Grid.SetRow(bigIn, 1); g.Children.Add(_bigOutBox); g.Children.Add(bigIn);
            win.Content = g; win.Closed += (_, _) => _bigOutBox = null; win.Show();
        }

        public void LogConsole(string text)
        {
            if (_bigOutBox != null) { _bigOutBox.AppendText(Environment.NewLine + text); _bigOutBox.ScrollToEnd(); }
            var lines = ConsoleOutput.Text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries).ToList();
            lines.Add(text);
            if (lines.Count > 3) lines = lines.Skip(lines.Count - 3).ToList();
            ConsoleOutput.Text = string.Join(Environment.NewLine, lines);
        }

        private async void ConsoleInput_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter && !string.IsNullOrWhiteSpace(ConsoleInput.Text)) { string c = ConsoleInput.Text.Trim(); ConsoleInput.Clear(); await ExecuteShellCommand(c); } }

        private async Task ExecuteShellCommand(string cmd)
        {
            LogConsole($"{(_isCmdMode ? "CMD >" : "PS >")} {cmd}");
            string output = await Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(_isCmdMode ? "cmd.exe" : "powershell.exe", _isCmdMode ? $"/c \"{cmd}\"" : $"-NoProfile -Command \"{cmd}\"") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
                    using var p = Process.Start(psi);
                    string res = p!.StandardOutput.ReadToEnd().Trim();
                    string err = p.StandardError.ReadToEnd().Trim();
                    return string.IsNullOrEmpty(res) ? (string.IsNullOrEmpty(err) ? "[OK]" : $"[ERR] {err}") : res;
                }
                catch (Exception ex) { return $"[ERR] {ex.Message}"; }
            });
            foreach (var line in output.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)) LogConsole(line);
        }
    }
}














