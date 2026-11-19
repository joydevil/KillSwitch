using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KillSwitch
{
    public static class HelpWindow
    {
        public static void Show(Window owner)
        {
            var win = new Window
            {
                Title = "⚡ KILLSWITCH — Шпаргалка по управлению", Width = 620, Height = 490,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1C1C1C")),
                Foreground = Brushes.White, WindowStartupLocation = WindowStartupLocation.CenterOwner, Owner = owner
            };
            var sp = new StackPanel { Margin = new Thickness(18) };
            sp.Children.Add(new TextBlock { Text = "⚡ ГОРЯЧИЕ КЛАВИШИ И УПРАВЛЕНИЕ МЫШЬЮ", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#60CDFF")), Margin = new Thickness(0, 0, 0, 14) });

            string helpText =
                "⌨️ КЛАВИАТУРА (работает в любой вкладке, когда курсор не в поле ввода):\n" +
                "  • [F1] или клик по логотипу KILLSWITCH — открыть эту шпаргалку\n" +
                "  • [Пробел] — запустить глобальное сканирование всех вкладок\n" +
                "  • [P] — открыть большой монитор терминала PowerShell (Админ)\n" +
                "  • [C] — открыть большой монитор командной строки CMD (Админ)\n" +
                "  • [O] — открыть быстрые настройки (трей, автозапуск)\n" +
                "  • [Q] — свернуть в трей или закрыть окно (по настройке)\n\n" +
                "🖱️ КОМБИНАЦИИ МЫШИ В ТАБЛИЦАХ:\n" +
                "  • [ЛКМ] по строке — выделить объект и открыть досье справа\n" +
                "  • [ПКМ] по строке — меню DevOps, 7 цветных меток и заметки\n" +
                "  • [Shift + ЛКМ] по строке — открыть окно хронологии событий Windows\n" +
                "  • [Shift + ЛКМ] по пути файла справа — открыть папку в Проводнике\n" +
                "  • [Двойной клик] в Процессах — развернуть вкладки/плагины группы\n" +
                "  • [Двойной клик] в Автозапуске — включить / отключить запись\n" +
                "  • [Двойной клик] в Планировщике — открыть редактор и перезапуск\n" +
                "  • [Двойной клик] в Анализе дисков — провалиться внутрь папки";

            sp.Children.Add(new TextBlock { Text = helpText, FontSize = 13, Foreground = Brushes.LightGray, LineHeight = 21, TextWrapping = TextWrapping.Wrap });
            win.Content = sp;
            win.ShowDialog();
        }
    }
}


