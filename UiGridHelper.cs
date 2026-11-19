using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KillSwitch
{
    public static class UiGridHelper
    {
        public static DataGrid CreateGrid(Action<object>? onShiftClick = null, params (string Header, string Prop, double Width)[] cols)
        {
            var grid = new DataGrid
            {
                AutoGenerateColumns = false, IsReadOnly = true, MinRowHeight = 32,
                SelectionMode = DataGridSelectionMode.Single, SelectionUnit = DataGridSelectionUnit.FullRow,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#181818")),
                Foreground = Brushes.White,
                RowBackground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#202020")),
                AlternatingRowBackground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#252525")),
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HorizontalGridLinesBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2D2D2D")),
                BorderThickness = new Thickness(0)
            };

            var cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            cellStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(6, 6, 6, 6)));
            cellStyle.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            var cellSel = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            cellSel.Setters.Add(new Setter(Control.BackgroundProperty, new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D4ED8"))));
            cellSel.Setters.Add(new Setter(Control.ForegroundProperty, Brushes.White));
            cellStyle.Triggers.Add(cellSel);
            grid.CellStyle = cellStyle;

            var dotFactory = new FrameworkElementFactory(typeof(Ellipse));
            dotFactory.SetValue(FrameworkElement.WidthProperty, 12.0);
            dotFactory.SetValue(FrameworkElement.HeightProperty, 12.0);
            dotFactory.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding("TagColor"));
            dotFactory.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding("UserNote"));
            grid.Columns.Add(new DataGridTemplateColumn { Header = "🏷️", Width = 36, CellTemplate = new DataTemplate { VisualTree = dotFactory } });

            foreach (var c in cols)
                grid.Columns.Add(new DataGridTextColumn { Header = c.Header, Binding = new System.Windows.Data.Binding(c.Prop), Width = c.Width });

            grid.PreviewMouseLeftButtonDown += (_, e) =>
            {
                var dep = (DependencyObject)e.OriginalSource;
                while (dep != null && dep is not DataGridRow) dep = VisualTreeHelper.GetParent(dep);
                if (dep is DataGridRow row)
                {
                    row.IsSelected = true;
                    row.Focus();
                    if ((Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift && onShiftClick != null && row.Item != null)
                        onShiftClick(row.Item);
                }
            };

            grid.PreviewMouseRightButtonDown += (_, e) =>
            {
                var dep = (DependencyObject)e.OriginalSource;
                while (dep != null && dep is not DataGridRow) dep = VisualTreeHelper.GetParent(dep);
                if (dep is DataGridRow row) { row.IsSelected = true; row.Focus(); }
            };
            return grid;
        }
    }
}


