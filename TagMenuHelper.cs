using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KillSwitch
{
    public static class TagMenuHelper
    {
        public static MenuItem BuildTagSubMenu(Func<string?> getAppName, Action onUpdated)
        {
            var root = new MenuItem { Header = "🏷️ Метка и Заметка" };

            // Горизонтальный ряд из 7 настоящих цветных кружков (как в macOS)
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 4, 4, 4) };
            var colors = new (string Tip, string Hex)[]
            {
                ("Красный (Враг / Угроза)", "#EF4444"),
                ("Оранжевый (Подозрение)", "#F97316"),
                ("Жёлтый (Следить)", "#EAB308"),
                ("Зелёный (Доверенный)", "#22C55E"),
                ("Голубой (Рабочий)", "#3B82F6"),
                ("Фиолетовый (Особый)", "#A855F7"),
                ("Серый (Нейтральный)", "#9CA3AF")
            };

            foreach (var c in colors)
            {
                var dot = new Ellipse
                {
                    Width = 18, Height = 18, Margin = new Thickness(4, 0, 4, 0),
                    Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c.Hex)),
                    Stroke = Brushes.White, StrokeThickness = 1, Cursor = Cursors.Hand, ToolTip = c.Tip
                };
                dot.MouseLeftButtonUp += (_, _) =>
                {
                    var name = getAppName();
                    if (!string.IsNullOrEmpty(name)) { TagStorage.SetColor(name, c.Hex); onUpdated(); }
                };
                row.Children.Add(dot);
            }

            var clearBtn = new TextBlock { Text = " ✕", Foreground = Brushes.LightGray, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 2, 0), Cursor = Cursors.Hand, ToolTip = "Снять метку" };
            clearBtn.MouseLeftButtonUp += (_, _) =>
            {
                var name = getAppName();
                if (!string.IsNullOrEmpty(name)) { TagStorage.SetColor(name, "Transparent"); onUpdated(); }
            };
            row.Children.Add(clearBtn);

            root.Items.Add(new MenuItem { Header = row, StaysOpenOnClick = false });
            root.Items.Add(new Separator());

            var mNote = new MenuItem { Header = "📝 Написать заметку к приложению..." };
            mNote.Click += (_, _) =>
            {
                var name = getAppName();
                if (string.IsNullOrEmpty(name)) return;
                var win = new Window { Title = $"Заметка: {name}", Width = 420, Height = 190, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1C1C1C")), WindowStartupLocation = WindowStartupLocation.CenterScreen };
                var sp = new StackPanel { Margin = new Thickness(14) };
                var tb = new TextBox { Text = TagStorage.Get(name).Note, Height = 65, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252525")), Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, Padding = new Thickness(6) };
                var btn = new Button { Content = "💾 Сохранить", Margin = new Thickness(0, 10, 0, 0), Padding = new Thickness(12, 5, 12, 5), Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8")), Foreground = Brushes.White };
                btn.Click += (_, _) => { TagStorage.SetNote(name, tb.Text.Trim()); win.Close(); onUpdated(); };
                sp.Children.Add(tb); sp.Children.Add(btn);
                win.Content = sp; win.ShowDialog();
            };
            root.Items.Add(mNote);
            return root;
        }
    }
}


