using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace GridSketch;

public partial class MainWindow
{
    private void OpenGridAxisSizes(SceneObject grid)
    {
        CommitPropertyEdit();
        RequireEditable(grid);
        var dialog = new Window { Title = "行・列ごとのサイズ", Owner = this, Width = 430, Height = 560,
            MinWidth = 360, MinHeight = 300, WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var root = new DockPanel { Margin = new Thickness(16) };
        dialog.Content = root;
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
        var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80 };
        var cancel = new Button { Content = "キャンセル", IsCancel = true, MinWidth = 90, Margin = new Thickness(8, 0, 0, 0) };
        buttons.Children.Add(ok); buttons.Children.Add(cancel);
        var tabs = new TabControl(); root.Children.Add(tabs);
        List<(int Index, CheckBox Toggle, TextBox Value)> Axis(string title, int count, double basic, Dictionary<int, double> values)
        {
            var panel = new DockPanel { Margin = new Thickness(8) };
            var reset = new Button { Content = "すべて基本サイズに戻す", Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(reset, Dock.Bottom); panel.Children.Add(reset);
            var description = new TextBlock { Text = $"基本サイズ：{basic:g} px　／　個別指定：12～2048 px", Margin = new Thickness(0, 0, 0, 8), TextWrapping = TextWrapping.Wrap };
            DockPanel.SetDock(description, Dock.Top); panel.Children.Add(description);
            var list = new StackPanel(); panel.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var entries = new List<(int, CheckBox, TextBox)>();
            for (int i = 0; i < count; i++)
            {
                var row = new Grid { Margin = new Thickness(0, 3, 8, 3) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.Children.Add(new TextBlock { Text = $"{i + 1}{(title == "列の幅" ? "列" : "行")}", VerticalAlignment = VerticalAlignment.Center });
                var toggle = new CheckBox { Content = "個別指定", IsChecked = values.ContainsKey(i), VerticalAlignment = VerticalAlignment.Center };
                var value = new TextBox { Text = values.GetValueOrDefault(i, basic).ToString("g", CultureInfo.CurrentCulture), IsEnabled = values.ContainsKey(i) };
                Grid.SetColumn(toggle, 1); Grid.SetColumn(value, 2); row.Children.Add(toggle); row.Children.Add(value);
                toggle.Checked += (_, _) => value.IsEnabled = true;
                toggle.Unchecked += (_, _) => { value.IsEnabled = false; value.Text = basic.ToString("g", CultureInfo.CurrentCulture); };
                entries.Add((i, toggle, value)); list.Children.Add(row);
            }
            reset.Click += (_, _) => { foreach (var entry in entries) entry.Item2.IsChecked = false; };
            tabs.Items.Add(new TabItem { Header = title, Content = panel });
            return entries;
        }
        var columns = Axis("列の幅", grid.Columns, grid.CellSize, grid.ColumnWidths);
        var rows = Axis("行の高さ", grid.Rows, grid.CellHeight, grid.RowHeights);
        Dictionary<int, double> Read(List<(int Index, CheckBox Toggle, TextBox Value)> entries)
            => entries.Where(e => e.Toggle.IsChecked == true).ToDictionary(e => e.Index, e => double.Parse(e.Value.Text, CultureInfo.CurrentCulture));
        ok.Click += (_, _) => Try(() =>
        {
            var widths = Read(columns); var heights = Read(rows);
            var trial = SceneDocument.Restore(document.Snapshot());
            trial.SetGridAxisSizes(trial.Find(grid.Id)!, widths, heights); trial.Validate();
            Change(() => document.SetGridAxisSizes(grid, widths, heights));
            dialog.DialogResult = true;
        });
        dialog.ShowDialog();
    }
}
