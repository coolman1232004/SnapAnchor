using System.Windows;
using System.IO;
using System.Windows.Controls;
using Forms = System.Windows.Forms;
using SnapAnchor.Services;
using SnapAnchor.Windows;

namespace SnapAnchor.Controls;

public partial class PreferencesView : UserControl
{
    private readonly AppSettings _settings;
    public event EventHandler? SettingsApplied;
    internal event EventHandler? Completed;
    internal event EventHandler? Cancelled;
    private Window HostWindow => Window.GetWindow(this);
    internal bool HasUnsavedChanges { get; private set; }
    private readonly Dictionary<Grid, GridLength> _labelWidths = new();

    public PreferencesView(AppSettings settings)
    {
        ApplicationThemeService.EnsureResources(this);
        InitializeComponent();
        _settings = settings;
        CaptureHotkeyBox.ItemsSource = HotkeyOptions.All;
        CopyHotkeyBox.ItemsSource = HotkeyOptions.All;
        CustomHotkeyBox.ItemsSource = HotkeyOptions.All;
        DrawingHotkeyBox.ItemsSource = HotkeyOptions.All;
        PasteHotkeyBox.ItemsSource = HotkeyOptions.All;
        TogglePinsHotkeyBox.ItemsSource = HotkeyOptions.All;
        RecordingHotkeyBox.ItemsSource = HotkeyOptions.All;
        ColorMagnifierHotkeyBox.ItemsSource = HotkeyOptions.All;
        RecordingInputDeviceBox.ItemsSource = AdvancedRecordingSession.InputDevices();
        RecordingOutputDeviceBox.ItemsSource = AdvancedRecordingSession.OutputDevices();
        var runningApps = CaptureExclusionService.RunningApps();
        RunningAppsBox.ItemsSource = runningApps;
        HotkeyRunningAppsBox.ItemsSource = runningApps;
        if (RunningAppsBox.Items.Count > 0) RunningAppsBox.SelectedIndex = 0;
        if (HotkeyRunningAppsBox.Items.Count > 0) HotkeyRunningAppsBox.SelectedIndex = 0;
        foreach (var box in Hotkeys) box.SelectionChanged += (_, _) => ValidateHotkeys();
        LoadValues(_settings);
        BorderWidthBox.TextChanged += (_, _) => UpdateDemo();
        BorderColorBox.ValueChanged += (_, _) => UpdateDemo();
        MaskColorBox.ValueChanged += (_, _) => UpdateDemo();
        UpdateDemo();
        LocalizationService.Apply(this, _settings.UiLanguage);
        AccessibilityService.Apply(this);
        SizeChanged += (_, _) => UpdateToolbarLayout();
        Tabs.SelectionChanged += (_, e) => { if (e.OriginalSource == Tabs) RevealMatch(); };
        ToolbarSettingsGrid.SizeChanged += (_, _) => UpdateToolbarLayout();
        SizeChanged += (_, _) => UpdateFormLayout();
        foreach (var field in new[] { BorderColorBox, MaskColorBox, OutputBorderColorBox, OutputShadowColorBox })
            field.ValueChanged += (_, _) => HasUnsavedChanges = true;
        AddHandler(TextBox.TextChangedEvent, new TextChangedEventHandler((_, args) =>
        {
            // Color fields raise ValueChanged for the saved value. Their inner text
            // bindings also initialize when an unvisited settings tab is measured.
            if (args.OriginalSource is TextBox box && box != FindSetting && box.Name != "ValueBox") HasUnsavedChanges = true;
        }));
        AddHandler(ComboBox.SelectionChangedEvent, new SelectionChangedEventHandler((_, args) => { if (args.OriginalSource is ComboBox) HasUnsavedChanges = true; }));
        AddHandler(CheckBox.CheckedEvent, new RoutedEventHandler((_, args) => { if (args.OriginalSource is CheckBox) HasUnsavedChanges = true; }));
        AddHandler(CheckBox.UncheckedEvent, new RoutedEventHandler((_, args) => { if (args.OriginalSource is CheckBox) HasUnsavedChanges = true; }));
        AddHandler(Slider.ValueChangedEvent, new RoutedPropertyChangedEventHandler<double>((_, _) => HasUnsavedChanges = true));
    }

    private void LoadValues(AppSettings values)
    {
        AppearanceBox.SelectedValue = ApplicationThemeService.Normalize(values.AppearanceMode);
        RunOnStartupBox.IsChecked = values.RunOnStartup;
        UiLanguageBox.SelectedValue = LocalizationService.Normalize(values.UiLanguage);
        CheckUpdatesOnStartupBox.IsChecked = values.CheckUpdatesOnStartup;
        CheckUpdatesDailyBox.IsChecked = values.CheckUpdatesDaily;
        RunAsAdministratorBox.IsChecked = values.RunAsAdministrator;
        AutoBackupBox.IsChecked = values.AutoBackup;
        KeepResponsiveBox.IsChecked = values.KeepResponsive;
        BorderWidthBox.Text = values.CaptureBorderWidth.ToString();
        BorderColorBox.Text = values.CaptureBorderColor;
        MaskColorBox.Text = values.CaptureMaskColor;
        CrossLinesBox.IsChecked = values.ShowCrossLines;
        ShowSizeBox.IsChecked = values.ShowCaptureSize;
        ShowElementDetectionBox.IsChecked = values.ShowElementDetection != false;
        DetectUiElementsBox.IsChecked = values.DetectUiElements;
        ShowCaptureHintsBox.IsChecked = values.ShowCaptureHints;
        EnableColorMagnifierBox.IsChecked = values.EnableColorMagnifier;
        HdrColorCorrectionBox.IsChecked = values.CorrectHdrColors;
        PreferDxgiCaptureBox.IsChecked = values.PreferDxgiCapture;
        ExcludeSnapAnchorBox.IsChecked = values.ExcludeSnapAnchorFromCapture;
        ExcludedAppsList.ItemsSource = values.CaptureExcludedProcesses.ToList();
        HotkeyExcludedAppsList.ItemsSource = values.HotkeyExcludedProcesses.ToList();
        ScrollToEndBox.IsChecked = values.ScrollCaptureMaxFrames == 0;
        ScrollFramesBox.Text = (values.ScrollCaptureMaxFrames == 0 ? 12 : values.ScrollCaptureMaxFrames).ToString();
        ScrollDelayBox.Text = values.ScrollCaptureDelayMs.ToString();
        ScrollClicksBox.Text = values.ScrollCaptureWheelClicks.ToString();
        RecordingFormatBox.SelectedValue = values.RecordingFormat;
        RecordingModeBox.SelectedValue = values.RecordingCaptureMode;
        RecordingQualityBox.SelectedValue = values.RecordingQuality;
        RecordingFpsBox.Text = values.RecordingFrameRate.ToString();
        RecordingCountdownBox.Text = values.RecordingCountdownSeconds.ToString();
        RecordingDurationBox.Text = values.RecordingMaxDurationSeconds.ToString();
        RecordingWidthBox.Text = values.RecordingMaxWidth.ToString();
        RecordingCursorBox.IsChecked = values.RecordingIncludeCursor;
        RecordingClickBox.IsChecked = values.RecordingHighlightClicks;
        RecordingSystemAudioBox.IsChecked = values.RecordingSystemAudio;
        RecordingMicrophoneBox.IsChecked = values.RecordingMicrophone;
        RecordingInputDeviceBox.SelectedValue = values.RecordingInputDevice;
        RecordingOutputDeviceBox.SelectedValue = values.RecordingOutputDevice;
        RecordingFolderBox.Text = values.RecordingFolder;
        PinShadowBox.IsChecked = values.PinWindowShadow;
        PinTextSelectableDefaultBox.IsChecked = values.PinTextSelectableByDefault;
        PinOpacityBox.Text = values.PinDefaultOpacity.ToString();
        PinMaxSizeBox.Text = values.PinMaxWindowSize.ToString();
        ThumbnailSizeBox.Text = values.FastThumbnailSize.ToString();
        PinGroupsBox.Text = string.Join(", ", values.PinGroups);
        PinBackgroundBox.SelectedValue = values.DefaultPinBackground;
        DesktopGroupsBox.IsChecked = values.PinGroupsFollowVirtualDesktops;
        SaveContextBox.IsChecked = values.SaveCaptureContext;
        HistoryLimitBox.Text = values.HistoryLimit.ToString();
        FileNameBox.Text = values.OutputFileName;
        OutputFormatBox.SelectedValue = values.OutputFormat;
        if (OutputFormatBox.SelectedIndex < 0) OutputFormatBox.SelectedIndex = 0;
        ImageQualitySlider.Value = values.ImageQuality;
        ImageQualityText.Text = values.ImageQuality.ToString();
        OutputBorderWidthBox.Text = values.OutputBorderWidth.ToString();
        OutputBorderColorBox.Text = values.OutputBorderColor;
        OutputShadowBox.IsChecked = values.OutputIncludeShadow;
        OutputShadowSizeBox.Text = values.OutputShadowSize.ToString();
        OutputShadowColorBox.Text = values.OutputShadowColor;
        QuickFolderBox.Text = values.QuickSaveFolder;
        SaveNotificationBox.IsChecked = values.ShowSaveNotification;
        AutoSaveBox.IsChecked = values.AutoSave;
        AutoFolderBox.Text = values.AutoSaveFolder;
        CaptureHotkeyBox.SelectedValue = values.CaptureHotkey;
        CopyHotkeyBox.SelectedValue = values.CaptureAndCopyHotkey;
        CustomHotkeyBox.SelectedValue = values.CustomCaptureHotkey;
        DrawingHotkeyBox.SelectedValue = values.DrawingHotkey;
        PasteHotkeyBox.SelectedValue = values.PasteHotkey;
        TogglePinsHotkeyBox.SelectedValue = values.TogglePinsHotkey;
        RecordingHotkeyBox.SelectedValue = values.RecordingHotkey;
        ColorMagnifierHotkeyBox.SelectedValue = values.ColorMagnifierHotkey;
        if (ColorMagnifierHotkeyBox.SelectedIndex < 0) ColorMagnifierHotkeyBox.SelectedValue = "CtrlShiftC";
        OcrLanguageBox.SelectedValue = values.OcrLanguage;
        OcrOrientationBox.IsChecked = values.OcrDetectOrientation;
        IndexBox.IsChecked = values.IndexNewCaptures;
        AutoShadeBox.IsChecked = values.AutoShadePins;
        HaloBox.IsChecked = values.RecordingPointerHalo;
        ModifiersBox.IsChecked = values.RecordingModifiers;
        if (OcrLanguageBox.SelectedIndex < 0) OcrLanguageBox.SelectedIndex = 3;
        ShowAllCaptureToolsBox.IsChecked = values.ShowAllCaptureTools;
        ToolbarSizeBox.SelectedValue = ToolbarThemeService.Normalize(values.ToolbarSizeMode);
        VersionText.Text = LocalizationService.Format("Version {0}", DiagnosticsService.Version);
        EditionText.Text = LocalizationService.Format("Edition: {0}",
            LocalizationService.Current(UpdateService.IsPortableInstallation() ? "portable copy" : "installed copy"));
        PopulateCaptureToolbar(values.CaptureToolbarOrder, values.CaptureToolbarEnabled);
        PopulateToolbar(values.AnnotationToolbarOrder, values.AnnotationToolbarEnabled);
    }

    private void PopulateCaptureToolbar(IEnumerable<string>? order, IEnumerable<string>? enabled) =>
        PopulateToolbarList(CaptureToolbarToolsList, CaptureToolbarCatalog.NormalizeOrder(order),
            CaptureToolbarCatalog.NormalizeEnabled(enabled), CaptureToolbarCatalog.All);

    private void PopulateToolbar(IEnumerable<string>? order, IEnumerable<string>? enabled) =>
        PopulateToolbarList(ToolbarToolsList, AnnotationToolbarCatalog.NormalizeOrder(order),
            AnnotationToolbarCatalog.NormalizeEnabled(enabled), AnnotationToolbarCatalog.All);

    private static void PopulateToolbarList(ListBox target, IEnumerable<string> order, IEnumerable<string> enabled,
        IEnumerable<AnnotationToolbarDefinition> availableDefinitions)
    {
        var enabledTools = enabled.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var definitions = availableDefinitions.ToDictionary(item => item.Key, StringComparer.OrdinalIgnoreCase);
        target.Items.Clear();
        foreach (var key in order)
        {
            if (!definitions.TryGetValue(key, out var definition)) continue;
            var checkBox = new CheckBox
            {
                Content = definition.Label,
                IsChecked = enabledTools.Contains(key),
                Tag = key,
                VerticalAlignment = VerticalAlignment.Center,
                Padding = new Thickness(2, 0, 0, 0)
            };
            var item = new ListBoxItem
            {
                Content = checkBox,
                Tag = key,
                MinHeight = 30,
                Padding = new Thickness(7, 3, 7, 3),
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            checkBox.Click += (_, _) => item.IsSelected = true;
            target.Items.Add(item);
        }
        if (target.Items.Count > 0) target.SelectedIndex = 0;
    }

    private void MoveToolbarUp_Click(object sender, RoutedEventArgs e) => MoveToolbarItem(-1);
    private void MoveToolbarDown_Click(object sender, RoutedEventArgs e) => MoveToolbarItem(1);
    private void MoveCaptureToolbarUp_Click(object sender, RoutedEventArgs e) => HasUnsavedChanges |= MoveToolbarItem(CaptureToolbarToolsList, -1);
    private void MoveCaptureToolbarDown_Click(object sender, RoutedEventArgs e) => HasUnsavedChanges |= MoveToolbarItem(CaptureToolbarToolsList, 1);

    private void MoveToolbarItem(int offset) => HasUnsavedChanges |= MoveToolbarItem(ToolbarToolsList, offset);

    private static bool MoveToolbarItem(ListBox list, int offset)
    {
        var index = list.SelectedIndex;
        var target = index + offset;
        if (index < 0 || target < 0 || target >= list.Items.Count) return false;
        var item = list.Items[index];
        list.Items.RemoveAt(index);
        list.Items.Insert(target, item);
        list.SelectedIndex = target;
        list.ScrollIntoView(item);
        if (item is ListBoxItem row) row.Focus();
        return true;
    }

    private void EnableAllToolbar_Click(object sender, RoutedEventArgs e)
        => EnableAllToolbarItems(ToolbarToolsList);

    private void EnableAllCaptureToolbar_Click(object sender, RoutedEventArgs e)
        => EnableAllToolbarItems(CaptureToolbarToolsList);

    private static void EnableAllToolbarItems(ListBox list)
    {
        foreach (var item in list.Items.OfType<ListBoxItem>())
            if (item.Content is CheckBox checkBox) checkBox.IsChecked = true;
    }

    private void ResetToolbar_Click(object sender, RoutedEventArgs e)
    {
        HasUnsavedChanges = true;
        var defaults = new AppSettings();
        PopulateToolbar(defaults.AnnotationToolbarOrder, defaults.AnnotationToolbarEnabled);
    }

    private void ResetCaptureToolbar_Click(object sender, RoutedEventArgs e)
    {
        HasUnsavedChanges = true;
        var defaults = new AppSettings();
        PopulateCaptureToolbar(defaults.CaptureToolbarOrder, defaults.CaptureToolbarEnabled);
    }

    private ComboBox[] Hotkeys => [CaptureHotkeyBox, CopyHotkeyBox, CustomHotkeyBox, DrawingHotkeyBox,
        PasteHotkeyBox, TogglePinsHotkeyBox, RecordingHotkeyBox, ColorMagnifierHotkeyBox];

    private bool ValidateHotkeys()
    {
        var conflict = Hotkeys.Select(box => box.SelectedItem).OfType<HotkeyDefinition>()
            .Where(k => k.VirtualKey != 0).GroupBy(k => (k.Modifiers, k.VirtualKey)).FirstOrDefault(g => g.Count() > 1);
        HotkeyWarning.Visibility = conflict is null ? Visibility.Collapsed : Visibility.Visible;
        HotkeyWarning.Text = conflict is null ? "" : LocalizationService.Format("Choose a different shortcut. {0} is assigned twice.", conflict.First().DisplayName);
        return conflict is null;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!ValidateHotkeys())
        {
            FindSetting.Clear();
            Tabs.SelectedIndex = 7;
            HotkeyWarning.BringIntoView();
            MessageBox.Show(HostWindow, HotkeyWarning.Text, LocalizationService.Current("Shortcut conflict"));
            return;
        }
        foreach (var field in new[] { BorderColorBox, MaskColorBox, OutputBorderColorBox, OutputShadowColorBox })
            if (!ColorField.TryParse(field.Text, out _))
            {
                MessageBox.Show(HostWindow, LocalizationService.Current("Enter a valid color, such as #FF0067C0."), "SnapAnchor", MessageBoxButton.OK, MessageBoxImage.Information);
                field.FocusValue();
                return;
            }
        var previousLanguage = LocalizationService.Normalize(_settings.UiLanguage);
        _settings.AppearanceMode = ApplicationThemeService.Normalize(AppearanceBox.SelectedValue as string);
        _settings.RunOnStartup = RunOnStartupBox.IsChecked == true;
        _settings.UiLanguage = LocalizationService.Normalize(UiLanguageBox.SelectedValue as string);
        _settings.CheckUpdatesOnStartup = CheckUpdatesOnStartupBox.IsChecked == true;
        _settings.CheckUpdatesDaily = CheckUpdatesDailyBox.IsChecked == true;
        _settings.RunAsAdministrator = RunAsAdministratorBox.IsChecked == true;
        _settings.AutoBackup = AutoBackupBox.IsChecked == true;
        _settings.KeepResponsive = KeepResponsiveBox.IsChecked == true;
        _settings.CaptureBorderWidth = Parse(BorderWidthBox.Text, 1, 12, 2);
        _settings.CaptureBorderColor = BorderColorBox.Text.Trim();
        _settings.CaptureMaskColor = MaskColorBox.Text.Trim();
        _settings.ShowCrossLines = CrossLinesBox.IsChecked == true;
        _settings.ShowCaptureSize = ShowSizeBox.IsChecked == true;
        _settings.ShowElementDetection = ShowElementDetectionBox.IsChecked == true;
        _settings.DetectUiElements = DetectUiElementsBox.IsChecked == true;
        _settings.ShowCaptureHints = ShowCaptureHintsBox.IsChecked == true;
        _settings.EnableColorMagnifier = EnableColorMagnifierBox.IsChecked == true;
        _settings.ShowColorSampler = _settings.EnableColorMagnifier;
        _settings.CorrectHdrColors = HdrColorCorrectionBox.IsChecked == true;
        _settings.PreferDxgiCapture = PreferDxgiCaptureBox.IsChecked == true;
        _settings.ExcludeSnapAnchorFromCapture = ExcludeSnapAnchorBox.IsChecked == true;
        _settings.CaptureExcludedProcesses = ExcludedAppsList.Items.Cast<string>()
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _settings.HotkeyExcludedProcesses = HotkeyExclusionService.Normalize(HotkeyExcludedAppsList.Items.Cast<string>());
        _settings.ScrollCaptureMaxFrames = ScrollToEndBox.IsChecked == true ? 0 :
            Parse(ScrollFramesBox.Text, 2, ScrollingCaptureService.FrameLimit, 12);
        _settings.ScrollCaptureDelayMs = Parse(ScrollDelayBox.Text, 150, 3000, 450);
        _settings.ScrollCaptureWheelClicks = Parse(ScrollClicksBox.Text, 1, 20, 5);
        _settings.RecordingFormat = RecordingFormatBox.SelectedValue as string ?? "MP4";
        _settings.RecordingCaptureMode = RecordingModeBox.SelectedValue as string ?? "Region";
        _settings.RecordingQuality = RecordingQualityBox.SelectedValue as string ?? "High";
        _settings.RecordingFrameRate = Parse(RecordingFpsBox.Text, 2, 20, 8);
        _settings.RecordingCountdownSeconds = Parse(RecordingCountdownBox.Text, 0, 10, 3);
        _settings.RecordingMaxDurationSeconds = Parse(RecordingDurationBox.Text, 5, 600, 60);
        _settings.RecordingMaxWidth = Parse(RecordingWidthBox.Text, 320, 1920, 960);
        _settings.RecordingIncludeCursor = RecordingCursorBox.IsChecked == true;
        _settings.RecordingHighlightClicks = RecordingClickBox.IsChecked == true;
        _settings.RecordingSystemAudio = RecordingSystemAudioBox.IsChecked == true;
        _settings.RecordingMicrophone = RecordingMicrophoneBox.IsChecked == true;
        _settings.RecordingInputDevice = RecordingInputDeviceBox.SelectedValue as string ?? string.Empty;
        _settings.RecordingOutputDevice = RecordingOutputDeviceBox.SelectedValue as string ?? string.Empty;
        _settings.RecordingFolder = string.IsNullOrWhiteSpace(RecordingFolderBox.Text) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "SnapAnchor") : RecordingFolderBox.Text.Trim();
        _settings.PinWindowShadow = PinShadowBox.IsChecked == true;
        _settings.PinTextSelectableByDefault = PinTextSelectableDefaultBox.IsChecked == true;
        _settings.PinDefaultOpacity = Parse(PinOpacityBox.Text, 15, 100, 100);
        _settings.PinMaxWindowSize = Parse(PinMaxSizeBox.Text, 500, 50000, 12000);
        _settings.FastThumbnailSize = Parse(ThumbnailSizeBox.Text, 20, 500, 50);
        _settings.PinGroups = PinGroupsBox.Text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (_settings.PinGroups.Count == 0) _settings.PinGroups.Add("Default");
        if (!_settings.PinGroups.Contains(_settings.CurrentPinGroup, StringComparer.OrdinalIgnoreCase))
            _settings.CurrentPinGroup = _settings.PinGroups[0];
        _settings.DefaultPinBackground = PinBackgroundBox.SelectedValue as string ?? "Transparent";
        _settings.PinGroupsFollowVirtualDesktops = DesktopGroupsBox.IsChecked == true;
        _settings.HistoryLimit = Parse(HistoryLimitBox.Text, 10, 5000, 200);
        _settings.OutputFormat = OutputFormatBox.SelectedValue as string ?? "PNG";
        _settings.ImageQuality = Math.Clamp((int)Math.Round(ImageQualitySlider.Value), 30, 100);
        _settings.OutputBorderWidth = Parse(OutputBorderWidthBox.Text, 0, 32, 0);
        _settings.OutputBorderColor = OutputBorderColorBox.Text.Trim();
        _settings.OutputIncludeShadow = OutputShadowBox.IsChecked == true;
        _settings.OutputShadowSize = Parse(OutputShadowSizeBox.Text, 1, 64, 12);
        _settings.OutputShadowColor = OutputShadowColorBox.Text.Trim();
        var imageExtension = _settings.OutputFormat switch { "JPEG" => ".jpg", "WEBP" => ".webp", _ => ".png" };
        _settings.OutputFileName = Path.ChangeExtension(
            string.IsNullOrWhiteSpace(FileNameBox.Text) ? "SnapAnchor_$yyyy-MM-dd_HH-mm-ss" : FileNameBox.Text.Trim(),
            imageExtension);
        _settings.QuickSaveFolder = QuickFolderBox.Text.Trim();
        _settings.ShowSaveNotification = SaveNotificationBox.IsChecked == true;
        _settings.AutoSave = AutoSaveBox.IsChecked == true;
        _settings.AutoSaveFolder = AutoFolderBox.Text.Trim();
        _settings.CaptureHotkey = Selected(CaptureHotkeyBox, "F1");
        _settings.CaptureAndCopyHotkey = Selected(CopyHotkeyBox, "CtrlF1");
        _settings.CustomCaptureHotkey = Selected(CustomHotkeyBox, "ShiftF1");
        _settings.DrawingHotkey = Selected(DrawingHotkeyBox, "CtrlShiftD");
        _settings.PasteHotkey = Selected(PasteHotkeyBox, "F3");
        _settings.TogglePinsHotkey = Selected(TogglePinsHotkeyBox, "ShiftF3");
        _settings.RecordingHotkey = Selected(RecordingHotkeyBox, "CtrlShiftR");
        _settings.ColorMagnifierHotkey = Selected(ColorMagnifierHotkeyBox, "CtrlShiftC");
        _settings.OcrLanguage = OcrLanguageBox.SelectedValue as string ?? "eng+chi_sim+chi_tra";
        _settings.OcrDetectOrientation = OcrOrientationBox.IsChecked == true;
        _settings.IndexNewCaptures = IndexBox.IsChecked == true;
        _settings.AutoShadePins = AutoShadeBox.IsChecked == true;
        _settings.RecordingPointerHalo = HaloBox.IsChecked == true;
        _settings.RecordingModifiers = ModifiersBox.IsChecked == true;
        _settings.SaveCaptureContext = SaveContextBox.IsChecked == true;
        _settings.ShowAllCaptureTools = ShowAllCaptureToolsBox.IsChecked == true;
        _settings.ToolbarSizeMode = ToolbarThemeService.Normalize(ToolbarSizeBox.SelectedValue as string);
        _settings.UpdateFeedUrl = AppSettings.DefaultUpdateFeedUrl;
        _settings.AnnotationToolbarOrder = AnnotationToolbarCatalog.NormalizeOrder(
            ToolbarToolsList.Items.OfType<ListBoxItem>().Select(item => item.Tag as string ?? string.Empty));
        _settings.AnnotationToolbarEnabled = AnnotationToolbarCatalog.NormalizeEnabled(
            ToolbarToolsList.Items.OfType<ListBoxItem>()
                .Where(item => item.Content is CheckBox { IsChecked: true })
                .Select(item => item.Tag as string ?? string.Empty));
        _settings.CaptureToolbarOrder = CaptureToolbarCatalog.NormalizeOrder(
            CaptureToolbarToolsList.Items.OfType<ListBoxItem>().Select(item => item.Tag as string ?? string.Empty));
        _settings.CaptureToolbarEnabled = CaptureToolbarCatalog.NormalizeEnabled(
            CaptureToolbarToolsList.Items.OfType<ListBoxItem>()
                .Where(item => item.Content is CheckBox { IsChecked: true })
                .Select(item => item.Tag as string ?? string.Empty));
        SettingsService.Save(_settings);
        ToolbarThemeService.Apply(_settings.ToolbarSizeMode);
        ApplicationThemeService.Apply(_settings.AppearanceMode);
        HistoryService.EnforceLimit(_settings.HistoryLimit);
        HasUnsavedChanges = false;
        SettingsApplied?.Invoke(this, EventArgs.Empty);
        var restartRequested = false;
        if (!previousLanguage.Equals(_settings.UiLanguage, StringComparison.Ordinal))
            restartRequested = LanguageRestartWindow.Ask(HostWindow, _settings.UiLanguage);
        Completed?.Invoke(this, EventArgs.Empty);
        if (restartRequested) Dispatcher.BeginInvoke(() => _ = RestartService.RestartApplicationAsync());
    }

    private void BrowseQuick_Click(object sender, RoutedEventArgs e) => BrowseInto(QuickFolderBox);

    private void ImageQualitySlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (ImageQualityText is not null) ImageQualityText.Text = Math.Round(e.NewValue).ToString();
    }

    private void BrowseAuto_Click(object sender, RoutedEventArgs e) => BrowseInto(AutoFolderBox);
    private void BrowseRecording_Click(object sender, RoutedEventArgs e) => BrowseInto(RecordingFolderBox);

    private void OpenDiagnostics_Click(object sender, RoutedEventArgs e) => DiagnosticsService.OpenFolder();

    private void CopyDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        try { ClipboardWriter.SetText(DiagnosticsService.Summary()); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "SnapAnchor"); return; }
        MessageBox.Show(HostWindow, LocalizationService.Current("The diagnostic summary was copied."), LocalizationService.Current("SnapAnchor diagnostics"), MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void CopyVersion_Click(object sender, RoutedEventArgs e)
    {
        try { ClipboardWriter.SetText(DiagnosticsService.ProductSummary(UpdateService.IsPortableInstallation())); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "SnapAnchor"); return; }
        MessageBox.Show(HostWindow, LocalizationService.Current("Version information copied."), "SnapAnchor",
            MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        var button = sender as Button;
        if (button != null) button.IsEnabled = false;
        try
        {
            if (await UpdateWorkflowService.CheckAndRunAsync(HostWindow, AppSettings.DefaultUpdateFeedUrl, automatic: false))
                Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            UpdateWorkflowService.ShowFailure(HostWindow, ex);
        }
        finally
        {
            if (button != null) button.IsEnabled = true;
        }
    }

    private void GitHubLink_RequestNavigate(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
    {
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void AddExcludedApp_Click(object sender, RoutedEventArgs e)
    {
        if (RunningAppsBox.SelectedValue is not string processName || string.IsNullOrWhiteSpace(processName)) return;
        HasUnsavedChanges = true;
        var names = ExcludedAppsList.Items.Cast<string>().Append(processName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        ExcludedAppsList.ItemsSource = names;
        ExcludedAppsList.SelectedItem = processName;
    }

    private void RemoveExcludedApp_Click(object sender, RoutedEventArgs e)
    {
        if (ExcludedAppsList.SelectedItem is not string selected) return;
        HasUnsavedChanges = true;
        ExcludedAppsList.ItemsSource = ExcludedAppsList.Items.Cast<string>()
            .Where(name => !name.Equals(selected, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private void AddHotkeyExcludedApp_Click(object sender, RoutedEventArgs e)
    {
        if (HotkeyRunningAppsBox.SelectedValue is not string processName || string.IsNullOrWhiteSpace(processName)) return;
        HasUnsavedChanges = true;
        var names = HotkeyExclusionService.Normalize(HotkeyExcludedAppsList.Items.Cast<string>().Append(processName));
        HotkeyExcludedAppsList.ItemsSource = names;
        HotkeyExcludedAppsList.SelectedItem = processName;
    }

    private void RemoveHotkeyExcludedApp_Click(object sender, RoutedEventArgs e)
    {
        if (HotkeyExcludedAppsList.SelectedItem is not string selected) return;
        HasUnsavedChanges = true;
        HotkeyExcludedAppsList.ItemsSource = HotkeyExcludedAppsList.Items.Cast<string>()
            .Where(name => !name.Equals(selected, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    private static void BrowseInto(System.Windows.Controls.TextBox target)
    {
        using var dialog = new Forms.FolderBrowserDialog { InitialDirectory = target.Text, UseDescriptionForTitle = true, Description = LocalizationService.Current("Choose a SnapAnchor output folder") };
        if (dialog.ShowDialog() == Forms.DialogResult.OK) target.Text = dialog.SelectedPath;
    }

    private static int Parse(string text, int minimum, int maximum, int fallback) =>
        int.TryParse(text, out var value) ? Math.Clamp(value, minimum, maximum) : fallback;

    private static string Selected(System.Windows.Controls.ComboBox box, string fallback) => box.SelectedValue as string ?? fallback;
    internal bool ConfirmDiscardChanges() => !HasUnsavedChanges || MessageBox.Show(HostWindow,
        LocalizationService.Current("Discard unsaved settings changes?"), "SnapAnchor", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private void UpdateDemo()
    {
        BorderDemo.BorderThickness = new Thickness(Parse(BorderWidthBox.Text, 1, 12, 2));
        if (ColorField.TryParse(BorderColorBox.Text, out var border)) BorderDemo.BorderBrush = new System.Windows.Media.SolidColorBrush(border);
        if (ColorField.TryParse(MaskColorBox.Text, out var mask)) MaskDemo.Background = new System.Windows.Media.SolidColorBrush(mask);
    }

    private void UpdateToolbarLayout()
    {
        var stacked = ToolbarSettingsGrid.ActualWidth < 452;
        Grid.SetRow(CaptureToolbarSettingsPanel, stacked ? 2 : 1);
        Grid.SetColumn(CaptureToolbarSettingsPanel, stacked ? 0 : 2);
        Grid.SetColumnSpan(AnnotationToolbarSettingsPanel, stacked ? 3 : 1);
        Grid.SetColumnSpan(CaptureToolbarSettingsPanel, stacked ? 3 : 1);
        CaptureToolbarSettingsPanel.Margin = stacked ? new Thickness(0, 24, 0, 0) : new Thickness(0);
    }

    private void Defaults_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(HostWindow, LocalizationService.Current("Reset preferences? Save changes to apply. History limits, groups and exclusions are preserved."),
            "SnapAnchor", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
        var defaults = new AppSettings
        {
            HistoryLimit = _settings.HistoryLimit,
            PinGroups = _settings.PinGroups,
            CaptureExcludedProcesses = _settings.CaptureExcludedProcesses,
            HotkeyExcludedProcesses = _settings.HotkeyExcludedProcesses,
            UiLanguage = _settings.UiLanguage
        };
        FindSetting.Clear();
        LoadValues(defaults);
        LocalizationService.Apply(this, _settings.UiLanguage);
        HasUnsavedChanges = true;
    }

    private void ClearFind_Click(object sender, RoutedEventArgs e) { FindSetting.Clear(); FindSetting.Focus(); }
    private void FindSetting_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == System.Windows.Input.Key.Escape) { FindSetting.Clear(); e.Handled = true; }
    }

    private readonly Dictionary<TabItem, FrameworkElement> _matches = new();

    private void FindSetting_Changed(object sender, TextChangedEventArgs e)
    {
        if (Tabs is null) return;
        var query = FindSetting.Text.Trim();
        FindHint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        ClearFind.Visibility = query.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _matches.Clear();
        bool Matches(string? label) => label?.Contains(query, StringComparison.CurrentCultureIgnoreCase) == true;
        foreach (TabItem tab in Tabs.Items)
        {
            var scroll = (ScrollViewer)tab.Content;
            if (query.Length == 0 || Matches(tab.Header as string)) _matches[tab] = (FrameworkElement)scroll.Content;
            else
            {
                var match = Descendants(scroll).OfType<FrameworkElement>().FirstOrDefault(control => control switch
                {
                    TextBlock label => Matches(label.Text),
                    CheckBox box => Matches(box.Content as string),
                    Button button => Matches(button.Content as string),
                    _ => false
                });
                if (match != null) _matches[tab] = match;
            }
        }
        FindStatus.Visibility = _matches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (TabItem tab in Tabs.Items)
            tab.Visibility = _matches.Count == 0 || _matches.ContainsKey(tab) ? Visibility.Visible : Visibility.Collapsed;
        if (query.Length > 0 && _matches.Count != 0)
        {
            Tabs.SelectedItem = _matches.Keys.First();
            RevealMatch();
        }
    }

    private void RevealMatch()
    {
        Dispatcher.BeginInvoke(() =>
        {
            if (FindSetting.Text.Trim().Length == 0 || Tabs.SelectedItem is not TabItem tab || !_matches.TryGetValue(tab, out var match)) return;
            var scroll = (ScrollViewer)tab.Content;
            if (ReferenceEquals(match, scroll.Content)) scroll.ScrollToTop();
            else match.BringIntoView();
        }, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
        {
            foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
            {
                yield return child;
                foreach (var descendant in Descendants(child)) yield return descendant;
            }
        }
    private void UpdateFormLayout()
    {
        foreach (var grid in Descendants(Tabs).OfType<Grid>())
        {
            if (grid.ColumnDefinitions.Count != 2 || !grid.ColumnDefinitions[1].Width.IsStar) continue;
            var column = grid.ColumnDefinitions[0];
            if (!_labelWidths.TryGetValue(grid, out var original))
            {
                if (!column.Width.IsAbsolute || column.Width.Value < 150) continue;
                _labelWidths[grid] = original = column.Width;
                grid.SizeChanged += (_, _) => UpdateFormLayout();
            }
            column.Width = ActualWidth < 620 ? new GridLength(110) : original;
            // Unvisited tabs have no arranged width yet. Do not retain a narrow
            // cap from an old layout when switching tabs or resizing the window.
            var available = grid.ActualWidth > 0 ? Math.Max(100, grid.ActualWidth - column.Width.Value - 12) : double.PositiveInfinity;
            foreach (var field in grid.Children.OfType<FrameworkElement>().Where(field => Grid.GetColumn(field) == 1 && Grid.GetColumnSpan(field) == 1))
                field.MaxWidth = available;
        }
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => Cancelled?.Invoke(this, EventArgs.Empty);
}
