using SnapAnchor.Services;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace SnapAnchor.Windows;

public partial class CommandWindow : Window
{
    private readonly List<(string Label, Action Run)> _commands;
    private List<(string Label, Action Run)> _matches = [];
    private Action? _selected;
    internal CommandWindow(List<(string Label, Action Run)> commands)
    {
        _commands = commands;
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        DpiLayoutService.Attach(this);
        Refresh();
        Loaded += (_, _) => Query.Focus();
    }

    internal static void Choose(Window owner, List<(string Label, Action Run)> commands)
    {
        var dialog = new CommandWindow(commands) { Owner = owner };
        if (dialog.ShowDialog() == true) dialog._selected?.Invoke();
    }

    private void Filter(object sender, TextChangedEventArgs e) => Refresh();
    private void Refresh()
    {
        if (Results == null) return;
        var tokens = Query.Text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        _matches = _commands.Where(c => tokens.All(t => c.Label.Contains(t, StringComparison.CurrentCultureIgnoreCase))).ToList();
        Results.ItemsSource = _matches.Select(c => c.Label).ToList();
        Results.SelectedIndex = _matches.Count > 0 ? 0 : -1;
    }

    private void Select_Click(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is DependencyObject source && ItemsControl.ContainerFromElement(Results, source) is ListBoxItem) Run();
    }

    private void Run()
    {
        if (Results.SelectedIndex < 0) return;
        _selected = _matches[Results.SelectedIndex].Run;
        DialogResult = true;
    }

    private void KeyPressed(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
        else if (e.Key == Key.Enter) Run();
        else if (e.Key is Key.Down or Key.Up && _matches.Count > 0)
        {
            Results.SelectedIndex = (Results.SelectedIndex + (e.Key == Key.Down ? 1 : -1) + _matches.Count) % _matches.Count;
            Results.ScrollIntoView(Results.SelectedItem);
        }
        else return;
        e.Handled = true;
    }
}
