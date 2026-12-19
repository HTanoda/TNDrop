using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using TNDrop.Core;
using TNDrop.Platform;
using TNDrop.Resources;
using TNDrop.Services;
using Brush = System.Windows.Media.Brush;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Color = System.Windows.Media.Color;

namespace TNDrop.UI;

/// <summary>
/// The settings window: three categories (動作/位置/外観), immediate-apply, no OK/Cancel. Every
/// control here reads its initial value from <see cref="TNDrop.App.Settings"/> in the
/// constructor and, on every subsequent user change, calls straight into an
/// <c>App.Set*</c> method -- see App.xaml.cs's "Settings window entry points" region for what
/// each one does. This window never writes <c>App.Settings</c> or calls
/// <c>App.SaveSettings()</c> itself, so there is exactly one place that persists and propagates
/// any given setting, no matter whether the change came from here or (for autostart/incognito)
/// the tray menu.
/// </summary>
public partial class SettingsWindow : Window
{
    private const string Module = "SettingsWindow";

    private static readonly Brush ActiveNavBackground = Freeze(new SolidColorBrush(Color.FromRgb(0x3A, 0x3A, 0x42)));
    private static readonly Brush ActiveNavForeground = Freeze(new SolidColorBrush(Color.FromRgb(0xF2, 0xF2, 0xF7)));

    /// <summary>
    /// True only while the constructor is still populating control values from
    /// <see cref="TNDrop.App.Settings"/>. Every change handler below checks this first: setting
    /// e.g. <c>IsChecked</c> or <c>Value</c> in the constructor raises the very same
    /// Checked/ValueChanged/SelectionChanged event a real user action would, and without this
    /// guard the window would call every App.Set* method (and so re-save settings.json, replay
    /// window placement, and flash the position preview) once for every control the instant it
    /// opens. Mirrors TrayIcon's own "SetHoverEnabled/SetIncognito never re-raise the change
    /// event" guard, which solves the identical problem for the tray's checkable menu items.
    /// </summary>
    private bool _initializing = true;

    private PositionPreviewWindow? _preview;

    private sealed record MonitorOption(string? DeviceName, string Display);
    private sealed record AutoDeleteOption(AutoDeletePolicy Value, string Display);
    private sealed record HistoryCapacityOption(int Value, string Display);

    public SettingsWindow()
    {
        InitializeComponent();

        Title = Strings.SettingsWindowTitle;

        var settings = global::TNDrop.App.Settings;

        BuildNav();
        BuildBehaviorPage(settings);
        BuildPositionPage(settings);
        BuildAppearancePage(settings);
        BuildFooter();

        SetCategory(0);

        // The preview overlay is its own top-level Window with its own DispatcherTimer; neither
        // is owned by anything that goes away when this window closes, so both would otherwise
        // leak for the rest of the process's life every time a settings session touched a
        // position field (see PositionPreviewWindow's own Closed handler for the timer half).
        Closed += (_, _) => _preview?.Close();

        _initializing = false;
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }

    // ---- Nav ---------------------------------------------------------------------------------

    private void BuildNav()
    {
        NavBehaviorButton.Content = Strings.SettingsNavBehavior;
        NavPositionButton.Content = Strings.SettingsNavPosition;
        NavAppearanceButton.Content = Strings.SettingsNavAppearance;

        NavBehaviorButton.Click += (_, _) => SetCategory(0);
        NavPositionButton.Click += (_, _) => SetCategory(1);
        NavAppearanceButton.Click += (_, _) => SetCategory(2);
    }

    /// <summary>
    /// Switches the visible category. The three ScrollViewers are never recreated -- only their
    /// Visibility toggles -- so each one's scroll offset is exactly where the user left it the
    /// next time they come back to it, with no explicit save/restore step needed.
    /// </summary>
    private void SetCategory(int index)
    {
        BehaviorScroll.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PositionScroll.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        AppearanceScroll.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;

        HighlightNav(NavBehaviorButton, index == 0);
        HighlightNav(NavPositionButton, index == 1);
        HighlightNav(NavAppearanceButton, index == 2);
    }

    private static void HighlightNav(Button button, bool active)
    {
        if (active)
        {
            button.Background = ActiveNavBackground;
            button.Foreground = ActiveNavForeground;
        }
        else
        {
            button.ClearValue(BackgroundProperty);
            button.ClearValue(ForegroundProperty);
        }
    }

    // ---- 動作 (Behavior) -----------------------------------------------------------------

    private void BuildBehaviorPage(AppSettings settings)
    {
        AutoStartCheckBox.Content = Strings.SettingsAutoStart;
        AutoStartDescText.Text = Strings.SettingsAutoStartDesc;
        SoundsCheckBox.Content = Strings.SettingsSoundsEnabled;
        SoundsDescText.Text = Strings.SettingsSoundsEnabledDesc;
        // Reuses the tray's own incognito label: this checkbox and the tray menu item are two
        // controls for the exact same setting, so they should say the exact same thing.
        IncognitoCheckBox.Content = Strings.TrayIncognito;
        IncognitoDescText.Text = Strings.SettingsIncognitoDesc;
        MoveToTopCheckBox.Content = Strings.SettingsMoveToTopOnCopy;
        MoveToTopDescText.Text = Strings.SettingsMoveToTopOnCopyDesc;

        // クリックで貼り付け (v1.2 Task H): sits next to 貼り付け後に先頭へ移動する because the two
        // describe the same gesture -- what a plain click on a card does. Text/Link cards only;
        // the rule (and the reason files/images are excluded) is ClickPaste.ShouldPasteOnClick.
        PasteOnClickCheckBox.Content = Strings.SettingsPasteOnClick;
        PasteOnClickHintText.Text = Strings.SettingsPasteOnClickHint;

        // ホバー表示 (v1.1 Task C): a second control for the same setting the tray's "ホバー表示"
        // menu item already toggles, wired through the same App.SetHoverEnabled central setter --
        // see that method's doc comment. KNOWN LIMIT, same as IncognitoCheckBox above: if this
        // window is already open when the TRAY toggles hover, this box does not live-update; only
        // the reverse direction (a change made here reaching the tray checkbox) is covered.
        HoverCheckBox.Content = Strings.SettingsHoverEnabled;
        HoverDescText.Text = Strings.SettingsHoverEnabledDesc;

        WireCheckBox(AutoStartCheckBox, settings.AutoStartEnabled, global::TNDrop.App.SetAutoStartEnabled);
        WireCheckBox(SoundsCheckBox, settings.SoundsEnabled, global::TNDrop.App.SetSoundsEnabled);
        WireCheckBox(IncognitoCheckBox, settings.IncognitoMode, global::TNDrop.App.SetIncognitoMode);
        WireCheckBox(MoveToTopCheckBox, settings.MoveToTopOnCopy, global::TNDrop.App.SetMoveToTopOnCopy);
        WireCheckBox(PasteOnClickCheckBox, settings.PasteOnClick, global::TNDrop.App.SetPasteOnClick);
        WireCheckBox(HoverCheckBox, settings.HoverEnabled, global::TNDrop.App.SetHoverEnabled);

        // シェルフを開くキー (v1.9): IsChecked を先に決めてから Checked を結ぶ (TextScale と同じ)。
        HotKeyLabelText.Text = Strings.SettingsShelfHotKey;
        HotKeyDescText.Text = Strings.SettingsShelfHotKeyDesc;
        HotKeyCtrlShiftXRadio.Content = "Ctrl+Shift+X";
        HotKeyCtrlAltXRadio.Content = "Ctrl+Alt+X";
        HotKeyOffRadio.Content = Strings.SettingsShelfHotKeyOff;
        HotKeyCtrlShiftXRadio.IsChecked = settings.ShelfHotKey == ShelfHotKey.CtrlShiftX;
        HotKeyCtrlAltXRadio.IsChecked = settings.ShelfHotKey == ShelfHotKey.CtrlAltX;
        HotKeyOffRadio.IsChecked = settings.ShelfHotKey == ShelfHotKey.Off;
        HotKeyCtrlShiftXRadio.Checked += (_, _) => OnShelfHotKeyChanged(ShelfHotKey.CtrlShiftX);
        HotKeyCtrlAltXRadio.Checked += (_, _) => OnShelfHotKeyChanged(ShelfHotKey.CtrlAltX);
        HotKeyOffRadio.Checked += (_, _) => OnShelfHotKeyChanged(ShelfHotKey.Off);
        // Re-selecting the checked radio raises no Checked; Click (mouse, Space) covers that retry.
        HotKeyCtrlShiftXRadio.Click += (_, _) => OnShelfHotKeyClicked(ShelfHotKey.CtrlShiftX);
        HotKeyCtrlAltXRadio.Click += (_, _) => OnShelfHotKeyClicked(ShelfHotKey.CtrlAltX);
        HotKeyOffRadio.Click += (_, _) => OnShelfHotKeyClicked(ShelfHotKey.Off);
        ShowHotKeyStatus(global::TNDrop.App.ShelfHotKeyStatus);

        // 自動バックアップ (v1.6 Task 8): トグルは永続化のみ (App.SetAutoBackupEnabled)。ボタンは
        // トレイの「データのバックアップ・移行...」と同じ単一インスタンスの入口 (App.OpenBackupDialog)
        // を通す -- ここから直接 new BackupDialog() しない。
        AutoBackupCheckBox.Content = Strings.SettingsAutoBackup;
        WireCheckBox(AutoBackupCheckBox, settings.AutoBackupEnabled, global::TNDrop.App.SetAutoBackupEnabled);
        OpenBackupDialogButton.Content = Strings.SettingsOpenBackupDialog;
        OpenBackupDialogButton.Click += (_, _) => global::TNDrop.App.OpenBackupDialog();

        AutoDeleteLabelText.Text = Strings.SettingsAutoDelete;
        AutoDeleteDescText.Text = Strings.SettingsAutoDeleteDesc;
        var autoDeleteOptions = new[]
        {
            new AutoDeleteOption(AutoDeletePolicy.Off, Strings.SettingsAutoDeleteOffOption),
            new AutoDeleteOption(AutoDeletePolicy.Hours1, Strings.SettingsAutoDeleteHours1Option),
            new AutoDeleteOption(AutoDeletePolicy.Hours6, Strings.SettingsAutoDeleteHours6Option),
            new AutoDeleteOption(AutoDeletePolicy.Hours24, Strings.SettingsAutoDeleteHours24Option),
            new AutoDeleteOption(AutoDeletePolicy.Days7, Strings.SettingsAutoDeleteDays7Option),
        };
        AutoDeleteCombo.ItemsSource = autoDeleteOptions;
        AutoDeleteCombo.DisplayMemberPath = nameof(AutoDeleteOption.Display);
        AutoDeleteCombo.SelectedValuePath = nameof(AutoDeleteOption.Value);
        AutoDeleteCombo.SelectedValue = settings.AutoDelete;
        AutoDeleteCombo.SelectionChanged += (_, _) =>
        {
            if (_initializing || AutoDeleteCombo.SelectedItem is not AutoDeleteOption option)
            {
                return;
            }

            global::TNDrop.App.SetAutoDelete(option.Value);
        };

        // Restart purge + history capacity (v1.2 Task E), placed directly under 自動削除 per the
        // brief: both are "how much history sticks around", so they read as one group with it.
        PurgeUnpinnedOnRestartCheckBox.Content = Strings.SettingsPurgeUnpinnedOnRestart;
        PurgeUnpinnedOnRestartDescText.Text = Strings.SettingsPurgeUnpinnedOnRestartDesc;
        WireCheckBox(PurgeUnpinnedOnRestartCheckBox, settings.PurgeUnpinnedOnRestart,
            global::TNDrop.App.SetPurgeUnpinnedOnRestart);

        HistoryCapacityLabelText.Text = Strings.SettingsHistoryCapacity;
        HistoryCapacityDescText.Text = Strings.SettingsHistoryCapacityDesc;
        var historyCapacityOptions = new[]
        {
            new HistoryCapacityOption(100, string.Format(CultureInfo.CurrentUICulture, Strings.SettingsHistoryCapacityFormat, 100)),
            new HistoryCapacityOption(250, string.Format(CultureInfo.CurrentUICulture, Strings.SettingsHistoryCapacityFormat, 250)),
            new HistoryCapacityOption(500, string.Format(CultureInfo.CurrentUICulture, Strings.SettingsHistoryCapacityFormat, 500)),
            new HistoryCapacityOption(1000, string.Format(CultureInfo.CurrentUICulture, Strings.SettingsHistoryCapacityFormat, 1000)),
        };
        HistoryCapacityCombo.ItemsSource = historyCapacityOptions;
        HistoryCapacityCombo.DisplayMemberPath = nameof(HistoryCapacityOption.Display);
        HistoryCapacityCombo.SelectedValuePath = nameof(HistoryCapacityOption.Value);
        HistoryCapacityCombo.SelectedValue = settings.HistoryCapacity;
        if (HistoryCapacityCombo.SelectedItem is null)
        {
            // A loaded value outside the four offered options (SettingsStore.Load clamps into
            // [100,1000] but an in-between int, e.g. 400, is still a legal loaded value -- see its
            // doc comment) has no exact match here; fall back to the closest offered option rather
            // than showing a blank combo, without silently rewriting the user's actual setting.
            var closest = historyCapacityOptions
                .OrderBy(o => Math.Abs(o.Value - settings.HistoryCapacity))
                .First();
            HistoryCapacityCombo.SelectedValue = closest.Value;
        }

        HistoryCapacityCombo.SelectionChanged += (_, _) =>
        {
            if (_initializing || HistoryCapacityCombo.SelectedItem is not HistoryCapacityOption option)
            {
                return;
            }

            global::TNDrop.App.SetHistoryCapacity(option.Value);
        };

        RetractDelayLabelText.Text = Strings.SettingsRetractDelay;
        RetractDelayDescText.Text = Strings.SettingsRetractDelayDesc;
        RetractDelaySlider.Minimum = 100;
        RetractDelaySlider.Maximum = 2000;
        RetractDelaySlider.TickFrequency = 100;
        RetractDelaySlider.IsSnapToTickEnabled = true;
        var retractDelay = Math.Clamp(settings.RetractDelayMs, 100, 2000);
        RetractDelaySlider.Value = retractDelay;
        UpdateRetractDelayText(retractDelay);
        RetractDelaySlider.ValueChanged += (_, e) =>
        {
            var value = (int)Math.Round(e.NewValue);
            UpdateRetractDelayText(value);

            if (_initializing)
            {
                return;
            }

            global::TNDrop.App.SetRetractDelayMs(value);
        };
    }

    private void UpdateRetractDelayText(int ms) =>
        RetractDelayValueText.Text = string.Format(CultureInfo.CurrentUICulture, Strings.SettingsMillisecondsFormat, ms);

    /// <summary>
    /// Wires a CheckBox's initial value and both flip directions to one callback -- the shared
    /// shape every boolean setting in this window follows, so a settings-window checkbox can
    /// never end up wired to Checked but not Unchecked (or vice versa) by an editing slip.
    /// </summary>
    private void WireCheckBox(CheckBox box, bool initial, Action<bool> onChange)
    {
        box.IsChecked = initial;
        box.Checked += (_, _) =>
        {
            if (!_initializing)
            {
                onChange(true);
            }
        };
        box.Unchecked += (_, _) =>
        {
            if (!_initializing)
            {
                onChange(false);
            }
        };
    }

    // ---- 位置 (Position) -----------------------------------------------------------------

    private void BuildPositionPage(AppSettings settings)
    {
        EdgeLabelText.Text = Strings.SettingsEdge;
        EdgeDescText.Text = Strings.SettingsEdgeDesc;
        EdgeLeftRadio.Content = Strings.SettingsEdgeLeft;
        EdgeRightRadio.Content = Strings.SettingsEdgeRight;
        EdgeLeftRadio.IsChecked = settings.Edge == EdgeSide.Left;
        EdgeRightRadio.IsChecked = settings.Edge == EdgeSide.Right;
        EdgeLeftRadio.Checked += (_, _) => OnEdgeChanged(EdgeSide.Left);
        EdgeRightRadio.Checked += (_, _) => OnEdgeChanged(EdgeSide.Right);

        MonitorLabelText.Text = Strings.SettingsMonitor;
        MonitorDescText.Text = Strings.SettingsMonitorDesc;
        BuildMonitorCombo(settings);

        HotZoneLabelText.Text = Strings.SettingsHotZone;
        HotZoneDescText.Text = Strings.SettingsHotZoneDesc;
        HotZone25Radio.Content = string.Format(CultureInfo.CurrentUICulture, Strings.SettingsPercentFormat, 25);
        HotZone40Radio.Content = string.Format(CultureInfo.CurrentUICulture, Strings.SettingsPercentFormat, 40);
        HotZone60Radio.Content = string.Format(CultureInfo.CurrentUICulture, Strings.SettingsPercentFormat, 60);
        HotZone25Radio.IsChecked = settings.HotZonePercent == 25;
        HotZone40Radio.IsChecked = settings.HotZonePercent == 40;
        HotZone60Radio.IsChecked = settings.HotZonePercent == 60;
        HotZone25Radio.Checked += (_, _) => OnHotZoneChanged(25);
        HotZone40Radio.Checked += (_, _) => OnHotZoneChanged(40);
        HotZone60Radio.Checked += (_, _) => OnHotZoneChanged(60);

        TriggerSensitivityLabelText.Text = Strings.SettingsTriggerSensitivity;
        TriggerSensitivityDescText.Text = Strings.SettingsTriggerSensitivityDesc;
        TriggerSensitivitySlider.Minimum = 1;
        TriggerSensitivitySlider.Maximum = 7;
        TriggerSensitivitySlider.TickFrequency = 1;
        TriggerSensitivitySlider.IsSnapToTickEnabled = true;
        var proximity = Math.Clamp(settings.TriggerProximityPx, 1, 7);
        TriggerSensitivitySlider.Value = proximity;
        UpdateTriggerSensitivityText(proximity);
        TriggerSensitivitySlider.ValueChanged += (_, e) =>
        {
            var value = (int)Math.Round(e.NewValue);
            UpdateTriggerSensitivityText(value);

            if (_initializing)
            {
                return;
            }

            global::TNDrop.App.SetTriggerProximityPx(value);
            ShowPositionPreview();
        };

        TriggerAlignLabelText.Text = Strings.SettingsTriggerAlign;
        TriggerAlignDescText.Text = Strings.SettingsTriggerAlignDesc;
        TriggerAlignTopRadio.Content = Strings.SettingsTriggerAlignTop;
        TriggerAlignCenterRadio.Content = Strings.SettingsTriggerAlignCenter;
        TriggerAlignBottomRadio.Content = Strings.SettingsTriggerAlignBottom;
        TriggerAlignTopRadio.IsChecked = settings.TriggerAlign == TriggerAlign.Top;
        TriggerAlignCenterRadio.IsChecked = settings.TriggerAlign == TriggerAlign.Center;
        TriggerAlignBottomRadio.IsChecked = settings.TriggerAlign == TriggerAlign.Bottom;
        TriggerAlignTopRadio.Checked += (_, _) => OnTriggerAlignChanged(TriggerAlign.Top);
        TriggerAlignCenterRadio.Checked += (_, _) => OnTriggerAlignChanged(TriggerAlign.Center);
        TriggerAlignBottomRadio.Checked += (_, _) => OnTriggerAlignChanged(TriggerAlign.Bottom);

        // Moved here from 外観 (v1.2 Task E): now that it also lights while the pointer is merely
        // NEAR the edge (not just after entering the hot zone -- see EdgeTriggerWindow.SetHintEnabled),
        // it reads as a positioning aid rather than an appearance choice. AppSettings.EdgeHintEnabled
        // itself is unchanged (see its doc comment) -- only the label and its page moved.
        TriggerHintCheckBox.Content = Strings.SettingsTriggerHint;
        TriggerHintDescText.Text = Strings.SettingsTriggerHintDesc;
        WireCheckBox(TriggerHintCheckBox, settings.EdgeHintEnabled, global::TNDrop.App.SetEdgeHintEnabled);
    }

    private void BuildMonitorCombo(AppSettings settings)
    {
        var options = new List<MonitorOption> { new(null, Strings.SettingsMonitorAuto) };
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            options.Add(new MonitorOption(screen.DeviceName, string.Format(
                CultureInfo.CurrentUICulture, Strings.SettingsMonitorFormat,
                screen.DeviceName, screen.Bounds.Width, screen.Bounds.Height)));
        }

        MonitorCombo.ItemsSource = options;
        MonitorCombo.DisplayMemberPath = nameof(MonitorOption.Display);
        MonitorCombo.SelectedValuePath = nameof(MonitorOption.DeviceName);

        // Falls back to the first (Auto) entry if the configured device name is not in the
        // current AllScreens list -- same "unknown monitor falls back to primary" contract
        // MonitorGeometry.Resolve already applies at placement time, kept consistent here so the
        // combo never shows a blank selection for a monitor that has since been unplugged.
        MonitorCombo.SelectedValue = settings.MonitorDeviceName;
        if (MonitorCombo.SelectedItem is null)
        {
            MonitorCombo.SelectedIndex = 0;
        }

        MonitorCombo.SelectionChanged += (_, _) =>
        {
            if (_initializing || MonitorCombo.SelectedItem is not MonitorOption option)
            {
                return;
            }

            global::TNDrop.App.SetMonitorDeviceName(option.DeviceName);
            ShowPositionPreview();
        };
    }

    private void UpdateTriggerSensitivityText(int px) =>
        TriggerSensitivityValueText.Text = string.Format(CultureInfo.CurrentUICulture, Strings.SettingsPixelFormat, px);

    private void OnEdgeChanged(EdgeSide edge)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetEdge(edge);
        ShowPositionPreview();
    }

    private void OnHotZoneChanged(int percent)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetHotZonePercent(percent);
        ShowPositionPreview();
    }

    private void OnTriggerAlignChanged(TriggerAlign align)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetTriggerAlign(align);
        ShowPositionPreview();
    }

    /// <summary>
    /// Flashes a 1.75s rectangle at the trigger band's actual position/height on the configured
    /// monitor, widened just enough to stay visible (the real band can be as little as 1 DIP
    /// wide) -- the same geometry function (<see cref="ShelfPlacement.TriggerRect"/>) that
    /// EdgeTriggerWindow itself places the real, invisible hover band with, so the preview can
    /// never show a position the real band would not actually occupy.
    /// </summary>
    private void ShowPositionPreview()
    {
        try
        {
            var settings = global::TNDrop.App.Settings;
            var area = MonitorGeometry.Resolve(settings.MonitorDeviceName, this);
            var rect = ShelfPlacement.TriggerRect(
                new ShelfPlacement.Rect(area.X, area.Y, area.W, area.H),
                settings.Edge, settings.TriggerProximityPx, settings.HotZonePercent, settings.TriggerAlign);

            const double MinVisibleWidth = 16;
            var visible = rect with { W = Math.Max(rect.W, MinVisibleWidth) };
            if (settings.Edge == EdgeSide.Right)
            {
                // TriggerRect anchors a Right-edge band to its own (possibly widened-past-the-
                // real-width) right side; recompute X so the widened preview still hugs the
                // monitor's right edge instead of drifting left of it.
                visible = visible with { X = area.X + area.W - visible.W };
            }

            _preview ??= new PositionPreviewWindow();
            _preview.ShowAt(area, visible);
        }
        catch (Exception ex)
        {
            FileLogger.Instance?.Warn(Module, $"position preview failed: {ex.Message}");
        }
    }

    // ---- 外観 (Appearance) ---------------------------------------------------------------

    private void BuildAppearancePage(AppSettings settings)
    {
        TextScaleLabelText.Text = Strings.SettingsTextScale;
        TextScaleDescText.Text = Strings.SettingsTextScaleDesc;
        TextScaleSmallRadio.Content = Strings.SettingsTextScaleSmall;
        TextScaleNormalRadio.Content = Strings.SettingsTextScaleNormal;
        TextScaleMediumRadio.Content = Strings.SettingsTextScaleMedium;
        TextScaleLargeRadio.Content = Strings.SettingsTextScaleLarge;
        TextScaleSmallRadio.IsChecked = settings.TextScale == TextScale.Small;
        TextScaleNormalRadio.IsChecked = settings.TextScale == TextScale.Normal;
        TextScaleMediumRadio.IsChecked = settings.TextScale == TextScale.Medium;
        TextScaleLargeRadio.IsChecked = settings.TextScale == TextScale.Large;
        TextScaleSmallRadio.Checked += (_, _) => OnTextScaleChanged(TextScale.Small);
        TextScaleNormalRadio.Checked += (_, _) => OnTextScaleChanged(TextScale.Normal);
        TextScaleMediumRadio.Checked += (_, _) => OnTextScaleChanged(TextScale.Medium);
        TextScaleLargeRadio.Checked += (_, _) => OnTextScaleChanged(TextScale.Large);

        ShelfThemeLabelText.Text = Strings.SettingsShelfTheme;
        ShelfThemeDescText.Text = Strings.SettingsShelfThemeDesc;
        ShelfThemeDarkRadio.Content = Strings.SettingsShelfThemeDark;
        ShelfThemeGlassRadio.Content = Strings.SettingsShelfThemeGlass;
        ShelfThemeDarkRadio.IsChecked = settings.ShelfTheme == ShelfTheme.Dark;
        ShelfThemeGlassRadio.IsChecked = settings.ShelfTheme == ShelfTheme.Glass;
        ShelfThemeDarkRadio.Checked += (_, _) => OnShelfThemeChanged(ShelfTheme.Dark);
        ShelfThemeGlassRadio.Checked += (_, _) => OnShelfThemeChanged(ShelfTheme.Glass);

        // Indicator on/off (v1.2 Task E), placed above the style picker: turning it off disables
        // (greys out) the style radios below since a style choice is moot when nothing is ever
        // going to flash -- see UpdateIndicatorStyleEnabled.
        IndicatorEnabledCheckBox.Content = Strings.SettingsIndicatorEnabled;
        IndicatorEnabledDescText.Text = Strings.SettingsIndicatorEnabledDesc;
        WireCheckBox(IndicatorEnabledCheckBox, settings.IndicatorEnabled, OnIndicatorEnabledChanged);
        UpdateIndicatorStyleEnabled(settings.IndicatorEnabled);

        IndicatorStyleLabelText.Text = Strings.SettingsIndicatorStyle;
        IndicatorStyleDescText.Text = Strings.SettingsIndicatorStyleDesc;
        IndicatorBulgeRadio.Content = Strings.SettingsIndicatorStyleBulge;
        IndicatorBeaconRadio.Content = Strings.SettingsIndicatorStyleBeacon;
        IndicatorBarRadio.Content = Strings.SettingsIndicatorStyleBar;
        IndicatorPulseRadio.Content = Strings.SettingsIndicatorStylePulse;
        IndicatorCornerRadio.Content = Strings.SettingsIndicatorStyleCorner;
        IndicatorBulgeRadio.IsChecked = settings.IndicatorStyle == IndicatorStyle.Bulge;
        IndicatorBeaconRadio.IsChecked = settings.IndicatorStyle == IndicatorStyle.Beacon;
        IndicatorBarRadio.IsChecked = settings.IndicatorStyle == IndicatorStyle.Bar;
        IndicatorPulseRadio.IsChecked = settings.IndicatorStyle == IndicatorStyle.Pulse;
        IndicatorCornerRadio.IsChecked = settings.IndicatorStyle == IndicatorStyle.Corner;
        IndicatorBulgeRadio.Checked += (_, _) => OnIndicatorStyleChanged(IndicatorStyle.Bulge);
        IndicatorBeaconRadio.Checked += (_, _) => OnIndicatorStyleChanged(IndicatorStyle.Beacon);
        IndicatorBarRadio.Checked += (_, _) => OnIndicatorStyleChanged(IndicatorStyle.Bar);
        IndicatorPulseRadio.Checked += (_, _) => OnIndicatorStyleChanged(IndicatorStyle.Pulse);
        IndicatorCornerRadio.Checked += (_, _) => OnIndicatorStyleChanged(IndicatorStyle.Corner);

        // インジケーターの色 (v1.5): プリセット 8 色のスワッチ。保存値は HEX そのもの。
        // プリセット外の (手書きされた) 有効な HEX はどのスワッチも選択されないまま尊重
        // される -- SettingsStore.Load がパース可能性は保証済み。
        IndicatorColorLabelText.Text = Strings.SettingsIndicatorColor;
        IndicatorColorDescText.Text = Strings.SettingsIndicatorColorDesc;
        (string Hex, string Name)[] colorPresets =
        {
            ("#5AC8FA", Strings.SettingsIndicatorColorSkyBlue),
            ("#0A84FF", Strings.SettingsIndicatorColorBlue),
            ("#34C759", Strings.SettingsIndicatorColorGreen),
            ("#FF9F0A", Strings.SettingsIndicatorColorOrange),
            ("#FF453A", Strings.SettingsIndicatorColorRed),
            ("#BF5AF2", Strings.SettingsIndicatorColorPurple),
            ("#FFFFFF", Strings.SettingsIndicatorColorWhite),
            ("#8E8E93", Strings.SettingsIndicatorColorGray),
        };
        foreach (var (hex, name) in colorPresets)
        {
            var swatch = new System.Windows.Controls.RadioButton
            {
                Style = (Style)FindResource("Settings.ColorSwatch"),
                GroupName = "IndicatorColor",
                Background = new SolidColorBrush(
                    (Color)System.Windows.Media.ColorConverter.ConvertFromString(hex)),
                ToolTip = name,
                IsChecked = string.Equals(settings.IndicatorColor, hex, StringComparison.OrdinalIgnoreCase),
            };
            AutomationProperties.SetName(swatch, name);
            swatch.Checked += (_, _) => OnIndicatorColorChanged(hex);
            IndicatorColorSwatchPanel.Children.Add(swatch);
        }

        // 透明度 (v1.5): RetractDelaySlider と同じ Slider 部品・同じ wiring 形。
        IndicatorOpacityLabelText.Text = Strings.SettingsIndicatorOpacity;
        IndicatorOpacityDescText.Text = Strings.SettingsIndicatorOpacityDesc;
        IndicatorOpacitySlider.Minimum = AppSettings.MinIndicatorOpacityPercent;
        IndicatorOpacitySlider.Maximum = AppSettings.MaxIndicatorOpacityPercent;
        IndicatorOpacitySlider.TickFrequency = 5;
        IndicatorOpacitySlider.IsSnapToTickEnabled = true;
        IndicatorOpacitySlider.Value = settings.IndicatorOpacityPercent;
        UpdateIndicatorOpacityText(settings.IndicatorOpacityPercent);
        IndicatorOpacitySlider.ValueChanged += (_, e) =>
        {
            var value = (int)Math.Round(e.NewValue);
            UpdateIndicatorOpacityText(value);
            OnIndicatorOpacityChanged(value);
        };

        LanguageLabelText.Text = Strings.SettingsLanguage;
        LanguageDescText.Text = Strings.SettingsLanguageDesc;
        LanguageRestartNoteText.Text = Strings.SettingsLanguageRestartNote;
        LanguageJaRadio.Content = Strings.SettingsLanguageJa;
        LanguageEnRadio.Content = Strings.SettingsLanguageEn;

        // Anything other than exactly "en" falls back to the ja radio being the one checked --
        // mirrors ApplyUiCulture's own fallback (an unrecognized Language value falls back to
        // "ja", not to nothing). Without this, a corrupt/unknown persisted value left BOTH radios
        // unchecked, an unrepresentable state for a 2-option exclusive choice.
        var isJapanese = settings.Language != "en";
        LanguageJaRadio.IsChecked = isJapanese;
        LanguageEnRadio.IsChecked = !isJapanese;
        LanguageJaRadio.Checked += (_, _) => OnLanguageChanged("ja");
        LanguageEnRadio.Checked += (_, _) => OnLanguageChanged("en");
    }

    private void OnIndicatorEnabledChanged(bool value)
    {
        global::TNDrop.App.SetIndicatorEnabled(value);
        UpdateIndicatorStyleEnabled(value);
    }

    /// <summary>Nice-to-have: the style picker looks (and behaves) disabled while the indicator
    /// itself is off, since picking a style nothing will ever show is a meaningless choice. The
    /// label is included, not just the radios -- RadioButton's own template already dims on
    /// IsEnabled=false, but TextBlock has no such template trigger, so the label needs its Opacity
    /// set explicitly or it would be the one line in the group that stays full-brightness.</summary>
    private void UpdateIndicatorStyleEnabled(bool enabled)
    {
        IndicatorStyleLabelText.IsEnabled = enabled;
        IndicatorStyleLabelText.Opacity = enabled ? 1.0 : 0.4;
        IndicatorBulgeRadio.IsEnabled = enabled;
        IndicatorBeaconRadio.IsEnabled = enabled;
        IndicatorBarRadio.IsEnabled = enabled;
        IndicatorPulseRadio.IsEnabled = enabled;
        IndicatorCornerRadio.IsEnabled = enabled;
        // Same TextBlock caveat as the label above: RadioButton dims itself on IsEnabled=false
        // via its own template trigger, but this description TextBlock (added in v1.2 Task C)
        // has no such trigger and would otherwise stay full-brightness while everything else in
        // the group visibly greys out.
        IndicatorStyleDescText.IsEnabled = enabled;
        IndicatorStyleDescText.Opacity = enabled ? 1.0 : 0.4;

        // Color + opacity groups (v1.5): dim together with the style picker above, same reasoning
        // -- neither is a meaningful choice while the indicator itself is off.
        IndicatorColorLabelText.IsEnabled = enabled;
        IndicatorColorLabelText.Opacity = enabled ? 1.0 : 0.4;
        IndicatorColorSwatchPanel.IsEnabled = enabled;
        IndicatorColorDescText.IsEnabled = enabled;
        IndicatorColorDescText.Opacity = enabled ? 1.0 : 0.4;
        IndicatorOpacityLabelText.IsEnabled = enabled;
        IndicatorOpacityLabelText.Opacity = enabled ? 1.0 : 0.4;
        IndicatorOpacitySlider.IsEnabled = enabled;
        IndicatorOpacityValueText.IsEnabled = enabled;
        IndicatorOpacityValueText.Opacity = enabled ? 1.0 : 0.4;
        IndicatorOpacityDescText.IsEnabled = enabled;
        IndicatorOpacityDescText.Opacity = enabled ? 1.0 : 0.4;
    }

    // Set by Checked, cleared right after the input event finishes. A mouse click or Space raises
    // Checked and then Click in the same event, so Click skips the key Checked just handled; an
    // arrow-key selection raises Checked only, and the deferred clear keeps the flag from going stale.
    private ShelfHotKey? _hotKeyJustChecked;

    private void OnShelfHotKeyClicked(ShelfHotKey key)
    {
        if (_initializing)
        {
            return;
        }

        if (_hotKeyJustChecked == key)
        {
            _hotKeyJustChecked = null;
            return;
        }

        ShowHotKeyStatus(global::TNDrop.App.SetShelfHotKey(key));
    }

    private void OnShelfHotKeyChanged(ShelfHotKey key)
    {
        if (_initializing)
        {
            return;
        }

        _hotKeyJustChecked = key;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () => _hotKeyJustChecked = null);
        ShowHotKeyStatus(global::TNDrop.App.SetShelfHotKey(key));
    }

    private void ShowHotKeyStatus(HotKeyRegistration status)
    {
        var text = status switch
        {
            HotKeyRegistration.InUse => Strings.SettingsShelfHotKeyInUse,
            HotKeyRegistration.Failed => Strings.SettingsShelfHotKeyFailed,
            _ => null,
        };
        HotKeyStatusText.Text = text ?? string.Empty;
        HotKeyStatusText.Visibility = text is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnTextScaleChanged(TextScale scale)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetTextScale(scale);
    }

    private void OnShelfThemeChanged(ShelfTheme theme)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetShelfTheme(theme);
    }

    /// <summary>Applies the style, then plays the very same test flash a real capture would --
    /// letting the user see what they just picked without having to trigger a real capture.</summary>
    private void OnIndicatorStyleChanged(IndicatorStyle style)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetIndicatorStyle(style);
        global::TNDrop.App.FlashIndicator(style, global::TNDrop.App.Settings.Edge);
    }

    /// <summary>色変更 (v1.5): 適用してから、スタイル変更と同じテストフラッシュで
    /// 「その色が画面端でどう見えるか」を見せる。</summary>
    private void OnIndicatorColorChanged(string hex)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetIndicatorColor(hex);
        global::TNDrop.App.FlashIndicator(
            global::TNDrop.App.Settings.IndicatorStyle, global::TNDrop.App.Settings.Edge);
    }

    /// <summary>透明度変更 (v1.5): ドラッグ中も毎変更でフラッシュを restart するので、
    /// つまみを動かしている間は実質プレビューが出続ける。</summary>
    private void OnIndicatorOpacityChanged(int value)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetIndicatorOpacityPercent(value);
        global::TNDrop.App.FlashIndicator(
            global::TNDrop.App.Settings.IndicatorStyle, global::TNDrop.App.Settings.Edge);
    }

    private void UpdateIndicatorOpacityText(int value)
    {
        IndicatorOpacityValueText.Text = string.Format(
            CultureInfo.CurrentUICulture,
            Strings.SettingsIndicatorOpacityValueFormat, value);
    }

    private void OnLanguageChanged(string language)
    {
        if (_initializing)
        {
            return;
        }

        global::TNDrop.App.SetLanguage(language);
    }

    // ---- Footer --------------------------------------------------------------------------

    private void BuildFooter()
    {
        // Reuses the exact same AboutText resource (and AppVersion.Display / Environment.NewLine
        // substitution) as TrayIcon's "About" dialog -- one string is the version+copyright text
        // everywhere it appears, rather than a second literal that could drift from the first at
        // the next version bump.
        FooterText.Text = string.Format(Strings.AboutText, AppVersion.Display, Environment.NewLine);
    }

    // ---- Position preview overlay ----------------------------------------------------------

    /// <summary>
    /// A borderless, click-through rectangle shown for 1.75s at the configured screen edge
    /// whenever a position-affecting control changes, so the user sees where the trigger band
    /// will actually sit without having to move the mouse there. Built in code with no XAML of
    /// its own: a single flat Border needs no layout, and IndicatorWindow already established
    /// the "temporary overlay window, kept simple" precedent for this kind of transient effect.
    /// One instance is reused across calls (see <see cref="ShowAt"/>) rather than recreated per
    /// change, the same "restart rather than queue" contract <see cref="IndicatorWindow.Flash"/>
    /// uses for the capture confirmation.
    /// </summary>
    private sealed class PositionPreviewWindow : Window
    {
        private static readonly TimeSpan PreviewDuration = TimeSpan.FromMilliseconds(1750);
        private readonly DispatcherTimer _hideTimer;
        private readonly Border _fill;

        public PositionPreviewWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            Background = System.Windows.Media.Brushes.Transparent;

            _fill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(0x90, 0x0A, 0x84, 0xFF)),
                CornerRadius = new CornerRadius(4),
            };
            Content = _fill;

            _hideTimer = new DispatcherTimer { Interval = PreviewDuration };
            _hideTimer.Tick += (_, _) =>
            {
                _hideTimer.Stop();
                Hide();
            };

            // Stops the timer before Close() tears down the HWND: left running, its next Tick
            // would call Hide() on an already-closed Window, which throws
            // InvalidOperationException ("Cannot set Visibility ... after Window is closed").
            // SettingsWindow.Closed calls Close() on this instance -- see that handler.
            Closed += (_, _) => _hideTimer.Stop();

            // Create the HWND now: MakeClickThrough (from OnSourceInitialized) and the first
            // ShowAt need a handle, matching every other overlay window in this app.
            new WindowInteropHelper(this).EnsureHandle();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            WindowStyles.MakeClickThrough(this);
        }

        /// <summary>Places the window at <paramref name="rect"/> (DIPs, already resolved against
        /// <paramref name="area"/>'s monitor) and (re)starts the 1.75s auto-hide countdown.</summary>
        public void ShowAt(MonitorGeometry.WorkArea area, ShelfPlacement.Rect rect)
        {
            Width = rect.W;
            Height = rect.H;
            Top = rect.Y;
            Left = rect.X;

            MonitorGeometry.SnapToDeviceRect(this,
                rect.X * area.ScaleX, rect.Y * area.ScaleY,
                rect.W * area.ScaleX, rect.H * area.ScaleY);

            if (!IsVisible)
            {
                Show();
            }

            _hideTimer.Stop();
            _hideTimer.Start();
        }
    }
}
