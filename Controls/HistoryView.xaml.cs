using SnapAnchor.Models;
using SnapAnchor.Windows;
using SnapAnchor.Services;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace SnapAnchor.Controls;

public partial class HistoryView : UserControl
{
    public event EventHandler? RepeatLastRequested;
    internal event EventHandler? ViewAllRequested;
    private readonly System.Windows.Threading.DispatcherTimer _feedback = new() { Interval = TimeSpan.FromSeconds(2) };
    private readonly HashSet<string> _contextPreviewIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly HistoryThumbnailCache _thumbnails = new();
    private readonly System.Windows.Threading.DispatcherTimer _searchTimer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private CancellationTokenSource? _reloadCancellation;
    private readonly Dictionary<string, string> _searchIndex = new();
    private long _indexedRevision = -1;
    private bool _indexedDeleted;
    private bool RecentOnly => _workspaceMode && string.IsNullOrWhiteSpace(SearchBox.Text);
    private int PageSize => RecentOnly ? 6 : 60;
    private bool _workspaceMode;
    private bool _configuring;
    private bool _embedded;
    private string? _selectedId;
    private Window HostWindow => Window.GetWindow(this);
    public static readonly DependencyProperty CardWidthProperty = DependencyProperty.Register(nameof(CardWidth), typeof(double), typeof(HistoryView), new PropertyMetadata(230d));
    public double CardWidth { get => (double)GetValue(CardWidthProperty); private set => SetValue(CardWidthProperty, value); }

    internal void ConfigureWorkspace(bool workspace)
    {
        var keepQuery = _workspaceMode && !workspace;
        _workspaceMode = workspace;
        _embedded = true;
        _configuring = true;
        if (!keepQuery) SearchBox.Clear();
        FavoriteOnlyBox.IsChecked = false;
        ShowRecycleBox.IsChecked = false;
        foreach (var box in new[] { SourceFilterBox, TypeFilterBox, DateFilterBox }) box.SelectedValue = "All";
        _configuring = false;
        HeadingText.Visibility = Visibility.Collapsed;
        ViewAllButton.Visibility = workspace ? Visibility.Visible : Visibility.Collapsed;
        LibraryOptions.Visibility = FavoriteOnlyBox.Visibility = FilterToggle.Visibility = workspace ? Visibility.Collapsed : Visibility.Visible;
        UpdateGalleryHeading();
        FilterToggle.IsChecked = false;
        if (IsLoaded) Reload();
    }
    private void UpdateGalleryHeading()
    {
        RecentHeading.Visibility = RecentOnly ? Visibility.Visible : Visibility.Collapsed;
        SummaryText.Visibility = RecentOnly ? Visibility.Collapsed : Visibility.Visible;
        if (RecentOnly) PaginationPanel.Visibility = Visibility.Collapsed;
    }

    private void ViewAll_Click(object sender, RoutedEventArgs e) => ViewAllRequested?.Invoke(this, EventArgs.Empty);
    internal void FocusSearch() { SearchBox.Focus(); SearchBox.SelectAll(); }
    private void ClearSearch_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); FocusSearch(); }

    private void History_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.E && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            if (!e.IsRepeat) ExportSelected();
        }
        else if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) FocusSearch();
        else if (e.Key == Key.Escape && SearchBox.IsKeyboardFocusWithin && SearchBox.Text.Length > 0)
            SearchBox.Clear();
        else if (HistoryList.IsKeyboardFocusWithin && HistoryList.SelectedItem is HistoryViewItem { ActiveVisibility: Visibility.Visible } item)
        {
            if (e.Key == Key.Space && Keyboard.Modifiers == ModifierKeys.None && e.OriginalSource is not Button)
            {
                if (!e.IsRepeat) ShowImages(HistoryList.SelectedItems.Cast<HistoryViewItem>());
            }
            else if (HistoryList.SelectedItems.Count > 1) return;
            else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) Copy_Click(CopySelected, e);
            else if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && _records.TryGetValue(item.Id, out var record)) OpenCapture(record);
            else return;
        }
        else return;
        e.Handled = true;
    }

    internal void Refresh() { if (IsLoaded) BeginReload(false); }

    private void HistoryList_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        MultiHint.Visibility = e.NewSize.Width > 600 ? Visibility.Visible : Visibility.Collapsed;
        var available = Math.Max(160, e.NewSize.Width - 20);
        var columns = Math.Max(1, (int)((available + 14) / 238));
        CardWidth = Math.Max(140, Math.Floor(available / columns) - 14);
    }
    private void HistoryList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var selected = HistoryList.SelectedItem as HistoryViewItem;
        _selectedId = selected?.Id;
        SelectedActions.IsEnabled = selected is not null;
        var multiple = HistoryList.SelectedItems.Count > 1 && selected?.ActiveVisibility == Visibility.Visible;
        CombineButton.Visibility = multiple ? Visibility.Visible : Visibility.Collapsed;
        SelectedActions.Visibility = multiple ? Visibility.Collapsed : Visibility.Visible;
        _feedback.Stop();
        RestoreSelectionLabel();
    }
    private void OpenLibraryMenu_Click(object sender, RoutedEventArgs e) => OpenMenu((Button)sender, null);
    private void OpenItemMenu_Click(object sender, RoutedEventArgs e) => OpenMenu((Button)sender, HistoryList.SelectedItem);
    private static void OpenMenu(Button button, object? item)
    {
        if (button.ContextMenu is not { } menu) return;
        menu.DataContext = item;
        menu.PlacementTarget = button;
        menu.IsOpen = true;
    }
    private int _page;
    private int _pageCount = 1;
    private readonly Dictionary<string, CaptureRecord> _records = new();

    public HistoryView()
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        if (SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast)
        {
            var style = new Style(typeof(ListBoxItem), HistoryList.ItemContainerStyle);
            style.Setters.Add(new Setter(TagProperty, "Animate"));
            HistoryList.ItemContainerStyle = style;
        }
        var settings = SettingsService.Load();
        LocalizationService.Apply(this, settings.UiLanguage);
        AccessibilityService.Apply(this);
        _feedback.Tick += (_, _) => { _feedback.Stop(); RestoreSelectionLabel(); };
        _searchTimer.Tick += async (_, _) => { _searchTimer.Stop(); await ReloadAsync(true, reuseIndex: true); };
        Unloaded += (_, _) => { _feedback.Stop(); _searchTimer.Stop(); _reloadCancellation?.Cancel(); };
        Loaded += (_, _) =>
        {
            Reload();
            if (_embedded) return;
            Dispatcher.BeginInvoke(() =>
            {
                SearchBox.Focus();
                Keyboard.Focus(SearchBox);
            }, System.Windows.Threading.DispatcherPriority.Input);
        };
    }

    private void Reload() => BeginReload(resetPage: true);

    private async void BeginReload(bool resetPage) => await ReloadAsync(resetPage);

    internal async Task ReloadAsync(bool resetPage, bool reuseIndex = false)
    {
        _searchTimer.Stop();
        _reloadCancellation?.Cancel();
        var cancellation = _reloadCancellation = new CancellationTokenSource();
        if (resetPage) _page = 0;
        try
        {
            var showDeleted = ShowRecycleBox.IsChecked == true;
            var revision = HistoryService.Revision;
            bool reuse = reuseIndex && _indexedRevision == revision && showDeleted == _indexedDeleted;
            IReadOnlyList<CaptureRecord> loaded = reuse ? _records.Values.ToArray()
                : await Task.Run(() => HistoryService.List(includeDeleted: showDeleted), cancellation.Token);
            if (cancellation.IsCancellationRequested) return;
            var records = loaded
                .Where(record => record.IsDeleted == showDeleted)
                // Favorites first, then newest — keeps power-user pins easy to re-open.
                .OrderByDescending(record => !_workspaceMode && record.IsFavorite)
                .ThenByDescending(record => record.CreatedAt)
                .ToList();
            if (!reuse)
            {
                _indexedRevision = revision;
                _indexedDeleted = showDeleted;
                _searchIndex.Clear();
            }
            _records.Clear();
            foreach (var record in records) _records[record.Id] = record;
            _contextPreviewIds.RemoveWhere(id => !_records.TryGetValue(id, out var record) || !record.HasContext);
            var filtered = records.Where(MatchesFilters).ToList();
            UpdateGalleryHeading();
            _pageCount = RecentOnly ? 1 : Math.Max(1, (filtered.Count + PageSize - 1) / PageSize);
            PaginationPanel.Visibility = _pageCount > 1 ? Visibility.Visible : Visibility.Collapsed;
            _page = Math.Clamp(_page, 0, _pageCount - 1);
            var page = filtered.Skip(_page * PageSize).Take(PageSize).ToList();
            var view = page.Select(record => new HistoryViewItem
            {
                Id = record.Id,
                SizeLabel = record.IsRecording
                    ? $"{record.Width} x {record.Height} - {record.MediaKind} {TimeSpan.FromMilliseconds(record.DurationMilliseconds):mm\\:ss}"
                    : $"{record.Width} x {record.Height}",
                TimeLabel = record.CreatedAt.ToString("MMM d  HH:mm:ss"),
                SourceLabel = SourceLabel(record),
                RecognitionLabel = RecognitionLabel(record),
                CanRecognize = !record.IsRecording,
                EditLabel = L(record.IsRecording ? "Open" : "Edit"),
                ContextLabel = L(_contextPreviewIds.Contains(record.Id) ? "Show result" : "Show context"),
                ContextVisibility = record.HasContext ? Visibility.Visible : Visibility.Collapsed,
                Title = string.IsNullOrWhiteSpace(record.Title) ? SourceLabel(record) : record.Title,
                FavoriteGlyph = record.IsFavorite ? "★" : "",
                ActiveVisibility = record.IsDeleted ? Visibility.Collapsed : Visibility.Visible,
                DeletedVisibility = record.IsDeleted ? Visibility.Visible : Visibility.Collapsed
            }).ToList();
            var selectedId = _selectedId;
            HistoryList.ItemsSource = view;
            if (resetPage && view.Count > 0) HistoryList.ScrollIntoView(view[0]);
            HistoryList.SelectedItem = view.FirstOrDefault(item => item.Id == selectedId) ?? view.FirstOrDefault();
            EmptyState.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            PreviousPageButton.IsEnabled = _page > 0;
            NextPageButton.IsEnabled = _page + 1 < _pageCount;
            PageText.Text = $"{_page + 1} / {_pageCount}";
            SummaryText.Text = filtered.Count == records.Count
                ? records.Count == 1 ? L("1 saved item") : LocalizationService.Format("{0} saved items", records.Count)
                : LocalizationService.Format("{0} of {1} saved items", filtered.Count, records.Count);
            var remaining = Enumerable.Range(0, page.Count).ToList();
            while (remaining.Count > 0)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                var chosen = remaining.FindIndex(i =>
                {
                    if (HistoryList.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement card || !card.IsArrangeValid) return false;
                    var y = card.TranslatePoint(new Point(), HistoryList).Y;
                    return y < HistoryList.ActualHeight && y + card.ActualHeight > 0;
                });
                var at = Math.Max(0, chosen);
                var index = remaining[at];
                remaining.RemoveAt(at);
                var record = page[index];
                var context = _contextPreviewIds.Contains(record.Id);
                var image = await Task.Run(() => _thumbnails.Load(record, context), cancellation.Token);
                if (cancellation.IsCancellationRequested) return;
                view[index].Thumbnail = image;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (ReferenceEquals(_reloadCancellation, cancellation))
            {
                RecentHeading.Visibility = Visibility.Collapsed;
                SummaryText.Visibility = Visibility.Visible;
                SummaryText.Text = ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_reloadCancellation, cancellation)) _reloadCancellation = null;
            cancellation.Dispose();
        }
    }

    private void PreviousPage_Click(object sender, RoutedEventArgs e) { if (_page > 0) { _page--; BeginReload(false); } }
    private void NextPage_Click(object sender, RoutedEventArgs e) { if (_page + 1 < _pageCount) { _page++; BeginReload(false); } }

    private bool MatchesFilters(CaptureRecord record)
    {
        var source = SourceKind(record);
        var sourceFilter = SelectedTag(SourceFilterBox);
        if (!sourceFilter.Equals("All", StringComparison.OrdinalIgnoreCase) && !source.Equals(sourceFilter, StringComparison.OrdinalIgnoreCase)) return false;

        var typeFilter = SelectedTag(TypeFilterBox);
        if (typeFilter switch
        {
            "Images" => record.IsRecording,
            "Recordings" => !record.IsRecording,
            "OCR" => string.IsNullOrWhiteSpace(record.RecognizedText) && string.IsNullOrWhiteSpace(record.BarcodeText),
            "Annotated" => !record.HasEditableAnnotations,
            "Context" => !record.HasContext,
            _ => false
        }) return false;

        var earliest = SelectedTag(DateFilterBox) switch
        {
            "Today" => DateTime.Today,
            "7" => DateTime.Now.AddDays(-7),
            "30" => DateTime.Now.AddDays(-30),
            _ => DateTime.MinValue
        };
        if (record.CreatedAt < earliest) return false;
        if (FavoriteOnlyBox.IsChecked == true && !record.IsFavorite) return false;

        var query = SearchBox.Text.Trim();
        if (query.Length == 0) return true;
        if (!_searchIndex.TryGetValue(record.Id, out var searchable))
            _searchIndex[record.Id] = searchable = string.Join(' ', record.Id, record.Title, string.Join(' ', record.Tags), source, record.Width, record.Height,
            record.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"), record.RecognizedText, record.BarcodeText, record.BarcodeFormat, record.MediaKind);
        return searchable.Contains(query, StringComparison.CurrentCultureIgnoreCase);
    }

    private static string SelectedTag(ComboBox box) => box.SelectedValue as string ?? "All";

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (ClearSearch is not null) ClearSearch.Visibility = SearchBox.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (IsLoaded && !_configuring) { _reloadCancellation?.Cancel(); _searchTimer.Stop(); _searchTimer.Start(); }
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded && !_configuring) Reload();
    }

    private BitmapSource PreviewImage(CaptureRecord record, int decodeWidth = 0)
        => _contextPreviewIds.Contains(record.Id)
            ? (decodeWidth > 0 ? HistoryService.LoadContextPreview(record, decodeWidth) : HistoryService.LoadContextImage(record)) ?? HistoryService.LoadImage(record, decodeWidth)
            : HistoryService.LoadImage(record, decodeWidth);

    private void ToggleContext_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { HasContext: true } record) return;
        if (!_contextPreviewIds.Add(record.Id)) _contextPreviewIds.Remove(record.Id);
        BeginReload(false);
    }

    private void Copy_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        try
        {
            if (record.IsRecording && HistoryService.MediaPath(record) is { } mediaPath)
                ClipboardWriter.SetFileDropList(new StringCollection { mediaPath });
            else
                ClipboardWriter.SetImage(PreviewImage(record));
            SelectionText.Text = L("Copied");
            SelectionText.SetResourceReference(TextBlock.ForegroundProperty, "SuccessBrush");
        }
        catch (Exception ex)
        {
            DiagnosticsService.Log("history-copy", "Cannot copy capture.", ex);
            SelectionText.Text = L("Could not copy capture");
            SelectionText.SetResourceReference(TextBlock.ForegroundProperty, "DangerBrush");
        }
        _feedback.Stop();
        _feedback.Start();
    }

    private void RestoreSelectionLabel()
    {
        SelectionText.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
        SelectionText.Text = CombineButton.Visibility == Visibility.Visible
            ? LocalizationService.Format("{0} selected", HistoryList.SelectedItems.Count)
            : (HistoryList.SelectedItem as HistoryViewItem)?.Title ?? L("Select a capture");
    }

    private void Pin_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        var showingContext = _contextPreviewIds.Contains(record.Id);
        new PinnedImageWindow(PreviewImage(record), historyRecordId: showingContext ? null : record.Id).Show();
    }

    private void Edit_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        if (record.IsRecording && HistoryService.MediaPath(record) is { } mediaPath)
            Process.Start(new ProcessStartInfo(mediaPath) { UseShellExecute = true });
        else
            new PinnedImageWindow(HistoryService.LoadImage(record), startEditing: true, historyRecordId: record.Id).Show();
    }

    private void Recognize_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record || record.IsRecording) return;
        var pin = new PinnedImageWindow(HistoryService.LoadImage(record), historyRecordId: record.Id);
        pin.Show();
        pin.BeginRecognitionMode();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        if (MessageBox.Show(HostWindow, L("Move this item to the recycle bin?"), L("SnapAnchor History"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        HistoryService.Delete(record.Id);
        Reload();
    }

    private void Favorite_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        HistoryService.UpdateMetadata(record.Id, favorite: !record.IsFavorite);
        Reload();
    }

    private void Rename_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        var title = TextPromptWindow.Ask(HostWindow, L("Rename history item"), L("Name"), record.Title);
        if (title is null) return;
        var tagsText = TextPromptWindow.Ask(HostWindow, L("Organize history item"), L("Tags (comma separated)"), string.Join(", ", record.Tags));
        if (tagsText is null) return;
        var tags = tagsText.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        HistoryService.UpdateMetadata(record.Id, title: title, tags: tags);
        Reload();
    }

    private void Restore_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        HistoryService.Restore(record.Id);
        Reload();
    }

    private void DeleteForever_Click(object sender, RoutedEventArgs e)
    {
        if (RecordFrom(sender) is not { } record) return;
        if (MessageBox.Show(HostWindow, L("Permanently delete this item and its files?"), L("SnapAnchor History"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        HistoryService.DeletePermanently(record.Id);
        Reload();
    }

    private void EmptyRecycle_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(HostWindow, L("Permanently delete every item in the recycle bin?"), L("SnapAnchor History"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        HistoryService.EmptyRecycleBin();
        Reload();
    }

    private async void LoadHoverPreview(object sender, RoutedEventArgs e)
    {
        if (sender is not Image { DataContext: HistoryViewItem item } image || !_records.TryGetValue(item.Id, out var record)) return;
        var context = _contextPreviewIds.Contains(item.Id);
        try
        {
            var preview = await Task.Run(() => _thumbnails.Load(record, context, 700, 490));
            if (preview != null && image.IsLoaded && image.DataContext == item)
                image.SetCurrentValue(Image.SourceProperty, preview);
        }
        catch (Exception ex) { DiagnosticsService.Log("preview", "Cannot load hover preview", ex); }
    }

    private void ClearHoverPreview(object sender, RoutedEventArgs e)
    {
        if (sender is Image image) image.GetBindingExpression(Image.SourceProperty)?.UpdateTarget();
    }

    private void Thumbnail_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragOrigin = null;
        if (Keyboard.Modifiers != ModifierKeys.None || RecordFrom(sender) is not { IsDeleted: false } record) return;
        if (e.ClickCount == 2) OpenCapture(record);
        else if (e.ClickCount == 1) _dragOrigin = (record.Id, e.GetPosition(this));
    }

    private (string Id, Point Position)? _dragOrigin;

    private void EndDrag(object sender, MouseButtonEventArgs e) => _dragOrigin = null;

    private void Thumbnail_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) { _dragOrigin = null; return; }
        if (_dragOrigin is not { } start || !_records.TryGetValue(start.Id, out var record) || record.IsDeleted) return;
        var delta = e.GetPosition(this) - start.Position;
        if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
        _dragOrigin = null;
        if (_contextPreviewIds.Contains(record.Id)) return;
        var path = record.IsRecording ? HistoryService.MediaPath(record) : System.IO.Path.Combine(HistoryService.HistoryDirectory, record.FileName);
        if (path is null || !System.IO.File.Exists(path)) return;
        try
        {
            var data = new DataObject();
            data.SetFileDropList(new StringCollection { path });
            if (!record.IsRecording) data.SetImage(HistoryService.LoadImage(record));
            DragDrop.DoDragDrop((DependencyObject)sender, data, DragDropEffects.Copy);
        }
        catch (Exception ex) { DiagnosticsService.Log("history-drag", "Cannot drag capture", ex); }
    }

    private void MultiHint_Click(object sender, RoutedEventArgs e)
    {
        if (CombineButton.Visibility == Visibility.Visible) Combine_Click(sender, e);
        else
        {
            SelectionText.Text = L("Ctrl-click images to compare or join them");
            _feedback.Stop();
            _feedback.Start();
            HistoryList.Focus();
        }
    }

    internal void ScanSelected()
    {
        if (HistoryList.SelectedItem is HistoryViewItem { ActiveVisibility: Visibility.Visible, CanRecognize: true } item)
            Recognize_Click(new Button { Tag = item.Id }, new RoutedEventArgs());
        else SelectionText.Text = L("Select an image first");
    }

    internal void ExportSelected()
    {
        if (HistoryList.SelectedItems.Count > 0) ShowImages(HistoryList.SelectedItems.Cast<HistoryViewItem>(), true);
        else SelectionText.Text = L("Select an image first");
    }

    private void Export_Click(object sender, RoutedEventArgs e) => ExportSelected();
    private void Combine_Click(object sender, RoutedEventArgs e) => ShowImages(HistoryList.SelectedItems.Cast<HistoryViewItem>());
    private void Preview_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is HistoryViewItem item) ShowImages([item]);
    }

    private bool _openingImages;
    private async void ShowImages(IEnumerable<HistoryViewItem> items, bool export = false)
    {
        if (_openingImages) return;
        _openingImages = true;
        try
        {
            var records = items.Select(item => _records[item.Id]).ToList();
            if (records.Count == 0) return;
            if (!export && records.Count == 1 && records[0].IsRecording) { OpenCapture(records[0]); return; }
            if (records.Any(r => r.IsRecording || r.IsDeleted) || records.Sum(r => (long)r.Width * r.Height) > 40000000)
            {
                MessageBox.Show(HostWindow, L("Choose still images totalling at most 40 megapixels."));
                return;
            }
            Cursor = Cursors.Wait;
            var images = await Task.Run(() => records.Select(record => HistoryService.LoadImage(record)).ToArray());
            if (!IsVisible) return;
            Cursor = null;
            if (export) new ExportWindow(images) { Owner = HostWindow }.ShowDialog();
            else new ImageToolsWindow(images) { Owner = HostWindow }.ShowDialog();
        }
        catch (Exception ex) { if (IsVisible) MessageBox.Show(HostWindow, ex.Message); }
        finally { Cursor = null; _openingImages = false; }
    }

    private void OpenCapture(CaptureRecord record)
    {
        if (record.IsRecording && HistoryService.MediaPath(record) is { } mediaPath)
            Process.Start(new ProcessStartInfo(mediaPath) { UseShellExecute = true });
        else
        {
            var showingContext = _contextPreviewIds.Contains(record.Id);
            new PinnedImageWindow(PreviewImage(record), historyRecordId: showingContext ? null : record.Id).Show();
        }
    }

    private void Repeat_Click(object sender, RoutedEventArgs e) => RepeatLastRequested?.Invoke(this, EventArgs.Empty);

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        System.IO.Directory.CreateDirectory(HistoryService.HistoryDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{HistoryService.HistoryDirectory}\"") { UseShellExecute = true });
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(HostWindow, L("Move every active item to the recycle bin?"), L("SnapAnchor History"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        HistoryService.Clear();
        _contextPreviewIds.Clear();
        Reload();
    }

    private CaptureRecord? RecordFrom(object sender)
    {
        var id = sender switch
        {
            FrameworkElement { Tag: string value } => value,
            _ => null
        };
        return id is not null && _records.TryGetValue(id, out var record) ? record : null;
    }

    private static string RecognitionLabel(CaptureRecord record)
    {
        var labels = new List<string>();
        if (!string.IsNullOrWhiteSpace(record.RecognizedText)) labels.Add(L("OCR text"));
        if (!string.IsNullOrWhiteSpace(record.BarcodeText)) labels.Add(string.IsNullOrWhiteSpace(record.BarcodeFormat) ? L("Code") : record.BarcodeFormat);
        if (record.HasEditableAnnotations) labels.Add(L("Editable layers"));
        if (record.IsRecording) labels.Add(LocalizationService.Format("{0} recording · {1} frames", record.MediaKind, record.FrameCount));
        return string.Join(" · ", labels);
    }

    private static string SourceLabel(CaptureRecord record) => L(SourceKind(record));

    private static string SourceKind(CaptureRecord record)
    {
        if (!string.IsNullOrWhiteSpace(record.SourceKind)) return record.SourceKind;
        if (record.IsRecording) return "Recording";
        if (!string.IsNullOrWhiteSpace(record.RecognizedText) || !string.IsNullOrWhiteSpace(record.BarcodeText)) return "OCR";
        if (record.HasEditableAnnotations) return "Edited";
        return "Capture";
    }

    private static string L(string value) => LocalizationService.Current(value);

    private sealed class HistoryViewItem : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;
        private BitmapSource? _thumbnail;
        public string Id { get; init; } = string.Empty;
        public BitmapSource? Thumbnail
        {
            get => _thumbnail;
            set { _thumbnail = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Thumbnail))); }
        }
        public string SizeLabel { get; init; } = string.Empty;
        public string TimeLabel { get; init; } = string.Empty;
        public string SourceLabel { get; init; } = string.Empty;
        public string RecognitionLabel { get; init; } = string.Empty;
        public bool CanRecognize { get; init; }
        public string EditLabel { get; init; } = "Edit";
        public string ContextLabel { get; init; } = "Show context";
        public Visibility ContextVisibility { get; init; }
        public string Title { get; init; } = string.Empty;
        public string FavoriteGlyph { get; init; } = "☆";
        public Visibility ActiveVisibility { get; init; } = Visibility.Visible;
        public Visibility DeletedVisibility { get; init; } = Visibility.Collapsed;
    }
}
