using System.Linq;
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace KillSwitch
{
    public static class TaskEditorWindow
    {
        public static void Show(Window owner, StartupItem? existing, Action<string> log)
        {
            var win = new Window
            {
                Title = existing == null ? "⚡ Новая задача планировщика" : $"⚡ Свойства задачи: {existing.Name}",
                Width = 580, Height = 450, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1C1C1C")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };

            var root = new Grid { Margin = new Thickness(14) };
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var tabs = new TabControl { Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#222222")), BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#383838")) };

            TextBox MakeBox(string val = "", bool ro = false) => new TextBox
            {
                Text = val, IsReadOnly = ro, Height = 32, FontSize = 13, Padding = new Thickness(8, 0, 8, 0),
                VerticalContentAlignment = VerticalAlignment.Center, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2A2A2A")),
                Foreground = Brushes.White, BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#444444"))
            };

            // 1. Вкладка ОБЩИЕ
            var spGen = new StackPanel { Margin = new Thickness(12) };
            spGen.Children.Add(new TextBlock { Text = "Имя задачи * (обязательно):", Foreground = Brushes.LightGray, Margin = new Thickness(0, 0, 0, 4) });
            var tbName = MakeBox(existing?.Name ?? "", existing != null);
            spGen.Children.Add(tbName);
            spGen.Children.Add(new TextBlock { Text = "Описание (для чего нужна задача):", Foreground = Brushes.LightGray, Margin = new Thickness(0, 10, 0, 4) });
            var tbDesc = MakeBox(existing?.Location ?? "");
            spGen.Children.Add(tbDesc);
            var cbHighest = new CheckBox { Content = "Выполнять с наивысшими правами (От имени Администратора)", Foreground = Brushes.White, IsChecked = true, Margin = new Thickness(0, 14, 0, 0) };
            spGen.Children.Add(cbHighest);
            tabs.Items.Add(new TabItem { Header = "Общие", Content = spGen });

            // 2. Вкладка ТРИГГЕРЫ
            var spTrig = new StackPanel { Margin = new Thickness(12) };
            spTrig.Children.Add(new TextBlock { Text = "Условие запуска (Триггер):", Foreground = Brushes.LightGray, Margin = new Thickness(0, 0, 0, 6) });
            var cbTrig = new ComboBox { Height = 32, FontSize = 13, SelectedIndex = 0 };
            cbTrig.Items.Add("ONLOGON — При входе пользователя в Windows");
            cbTrig.Items.Add("ONSTART — При запуске системы (включении ПК)");
            cbTrig.Items.Add("NETCONNECT — При подключении к Интернету (Событие сети)");
            cbTrig.Items.Add("ONBROWSER — При открытии браузера (Brave / Chrome / Edge)");
            cbTrig.Items.Add("ONHIPS — При попытке доступа к базе паролей (Щит HIPS)");
            cbTrig.Items.Add("DAILY — Ежедневно в указанное время");
            cbTrig.Items.Add("MINUTE — Каждую минуту (постоянный контроль)");
            cbTrig.Items.Add("ONIDLE — При простое компьютера");
            spTrig.Children.Add(cbTrig);

            spTrig.Children.Add(new TextBlock { Text = "Время старта (ЧЧ:мм, например 09:00):", Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 4) });
            var tbTime = MakeBox("09:00");
            spTrig.Children.Add(tbTime);
            tabs.Items.Add(new TabItem { Header = "Триггеры", Content = spTrig });

            // 3. Вкладка ДЕЙСТВИЯ
            var spAct = new StackPanel { Margin = new Thickness(12) };
            spAct.Children.Add(new TextBlock { Text = "Программа или скрипт * (обязательно):", Foreground = Brushes.LightGray, Margin = new Thickness(0, 0, 0, 4) });
            var rowExe = new Grid();
            rowExe.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowExe.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tbExe = MakeBox(existing?.Command ?? "");
            var btnBrowse = new Button { Content = "📁 Обзор...", Height = 32, Padding = new Thickness(12, 0, 12, 0), Margin = new Thickness(8, 0, 0, 0), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#334155")), Foreground = Brushes.White };
            btnBrowse.Click += (_, _) =>
            {
                var dlg = new OpenFileDialog { Filter = "Исполняемые (*.exe;*.bat;*.cmd;*.ps1)|*.exe;*.bat;*.cmd;*.ps1|Все файлы (*.*)|*.*" };
                if (dlg.ShowDialog() == true) tbExe.Text = dlg.FileName;
            };
            Grid.SetColumn(tbExe, 0); Grid.SetColumn(btnBrowse, 1);
            rowExe.Children.Add(tbExe); rowExe.Children.Add(btnBrowse);
            spAct.Children.Add(rowExe);

            spAct.Children.Add(new TextBlock { Text = "Аргументы запуска (необязательно, например --minimized):", Foreground = Brushes.LightGray, Margin = new Thickness(0, 12, 0, 4) });
            var tbArgs = MakeBox("");
            spAct.Children.Add(tbArgs);
            tabs.Items.Add(new TabItem { Header = "Действия", Content = spAct });

            // 4. Вкладка УСЛОВИЯ И ПАРАМЕТРЫ
            var spCond = new StackPanel { Margin = new Thickness(12) };
            spCond.Children.Add(new CheckBox { Content = "Запускать задачу только при питании от электросети", Foreground = Brushes.White, Margin = new Thickness(0, 4, 0, 10) });
            spCond.Children.Add(new CheckBox { Content = "Останавливать задачу, если она выполняется дольше 1 часа", Foreground = Brushes.White, IsChecked = true, Margin = new Thickness(0, 0, 0, 10) });
            spCond.Children.Add(new CheckBox { Content = "Разрешить запуск задачи по требованию (вручную)", Foreground = Brushes.White, IsChecked = true, Margin = new Thickness(0, 0, 0, 10) });
            tabs.Items.Add(new TabItem { Header = "Условия и Параметры", Content = spCond });

            // Нижняя панель сохранения
            var bot = new Grid { Margin = new Thickness(0, 12, 0, 0) };
            var lblErr = new TextBlock { Foreground = Brushes.Coral, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            var btnSave = new Button { Content = "💾 Сохранить задачу", HorizontalAlignment = HorizontalAlignment.Right, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#16A34A")), Foreground = Brushes.White, FontWeight = FontWeights.Bold, Padding = new Thickness(16, 8, 16, 8) };
            bot.Children.Add(btnSave); bot.Children.Add(lblErr);

            btnSave.Click += (_, _) =>
            {
                tbName.BorderBrush = string.IsNullOrWhiteSpace(tbName.Text) ? Brushes.Red : Brushes.Gray;
                tbExe.BorderBrush = string.IsNullOrWhiteSpace(tbExe.Text) ? Brushes.Red : Brushes.Gray;
                if (string.IsNullOrWhiteSpace(tbName.Text) || string.IsNullOrWhiteSpace(tbExe.Text))
                {
                    lblErr.Text = "⚠️ Заполните Имя задачи и Путь к файлу!";
                    return;
                }
                string sched = cbTrig.SelectedItem?.ToString()?.Split(' ').First() ?? "ONLOGON";
                string rl = cbHighest.IsChecked == true ? "/RL HIGHEST" : "";
                string tr = string.IsNullOrWhiteSpace(tbArgs.Text) ? $"\\\"{tbExe.Text.Trim()}\\\"" : $"\\\"{tbExe.Text.Trim()}\\\" {tbArgs.Text.Trim()}";
                string stArg = (sched == "DAILY" || sched == "HOURLY") ? $"/ST {tbTime.Text.Trim()}" : "";
                if (sched == "NETCONNECT") { sched = "ONEVENT"; stArg = "/EC Microsoft-Windows-NetworkProfile/Operational /MO *[System[EventID=10000]]"; }
                else if (sched == "ONBROWSER" || sched == "ONHIPS") { sched = "MINUTE"; stArg = "/MO 1"; }
                Process.Start(new ProcessStartInfo("schtasks", $"/Create /TN \"{tbName.Text.Trim()}\" /TR \"{tr}\" /SC {sched} {stArg} {rl} /F") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit();
                log($"[TASK] Задача '{tbName.Text.Trim()}' сохранена ({sched}).");
                win.Close();
            };

            Grid.SetRow(tabs, 0); Grid.SetRow(bot, 1);
            root.Children.Add(tabs); root.Children.Add(bot);
            win.Content = root; win.ShowDialog();
        }
    }
}




