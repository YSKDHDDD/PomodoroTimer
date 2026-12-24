using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using PomodoroTimer.Helpers;
using PomodoroTimer.Models;
using PomodoroTimer.Services;

namespace PomodoroTimer;

public partial class MainWindow : Window
{
    private enum PageKind { Timer, Stats, Settings }

    // ---------------- 静态画刷 / 图标 ----------------
    private static readonly Brush ActiveSegForeground = FrozenBrush(0x14, 0x17, 0x1A);
    private static readonly Brush InactiveSegForeground = FrozenBrush(0xC6, 0xCC, 0xD6);
    private static readonly Brush PinNormalBrush = FrozenBrush(0x98, 0xA1, 0xAF);
    private static readonly Brush MutedTextBrush = FrozenBrush(0xA9, 0xB1, 0xBE);
    private static readonly Brush DefaultWindowBrush = FrozenBrush(0x15, 0x17, 0x1C);
    private static readonly Geometry PlayIcon = FreezeGeometry("M 0,0 L 12,7.2 L 0,14.4 Z");
    private static readonly Geometry PauseIcon = FreezeGeometry("M 1,0 H 5.2 V 14.4 H 1 Z M 8.4,0 H 12.6 V 14.4 H 8.4 Z");

    // ---------------- 核心对象 ----------------
    private readonly AppSettings _settings;
    private readonly AppData _data;
    private readonly TimerEngine _engine;
    private readonly TrayService _tray;
    private readonly SoundService _sound;
    private readonly HotkeyService _hotkeys;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _snapshotTimer;
    private readonly DispatcherTimer _toastTimer;
    private readonly DispatcherTimer _skipConfirmTimer;
    private readonly DispatcherTimer _undoTimer;

    // ---------------- 任务列表分组 ----------------
    private readonly ObservableCollection<TaskItem> _activeTasks = new();
    private readonly ObservableCollection<TaskItem> _doneTasks = new();

    // ---------------- 强调色画刷（切换模式时整体替换实例并写回应用资源） ----------------
    private SolidColorBrush _accentBrush = new(ModeVisuals.FocusMain);
    private SolidColorBrush _accentSoftBrush = new(Color.FromArgb(0x26, ModeVisuals.FocusMain.R, ModeVisuals.FocusMain.G, ModeVisuals.FocusMain.B));
    private LinearGradientBrush _accentGradient = CreateAccentGradient();

    // ---------------- 界面状态追踪 ----------------
    private bool _initialized;
    private bool _reallyExit;
    private bool _restoringPosition;
    private double? _posLeft;
    private double? _posTop;
    private PageKind _page = PageKind.Timer;
    private TimerMode _accentMode = (TimerMode)(-1);
    private TimerMode _lastUiMode = (TimerMode)(-1);
    private TimerPhase _lastUiPhase = (TimerPhase)(-1);
    private int _lastShownSeconds = -1;
    private string _lastTimeText = string.Empty;
    private string _lastChipText = string.Empty;

    // ---------------- 任务 / 提醒等交互状态 ----------------
    private string? _editingTaskId;
    private int _editEstimate = 1;
    private bool _doneExpanded;
    private string? _ignoreRowUpTaskId;
    private TaskItem? _undoTask;
    private int _undoIndex;
    private bool _undoWasSelected;
    private bool _skipArmed;
    private bool _show4Weeks;
    private string? _capturingHotkey;
    private bool _syncingAutoStart;

    public MainWindow()
    {
        _settings = SettingsStore.LoadSettings();
        try { _settings.AutoStart = AutoStartService.IsEnabled(); } catch { /* 读注册表失败按未开启处理 */ }
        _data = SettingsStore.LoadData();
        _engine = new TimerEngine(_settings, GetCurrentTaskContext);

        InitializeComponent();

        // 注入可变强调色画刷：styles 中的 DynamicResource 引用它们，切换模式时只需改颜色
        System.Windows.Application.Current.Resources["Accent"] = _accentBrush;
        System.Windows.Application.Current.Resources["AccentGradient"] = _accentGradient;
        System.Windows.Application.Current.Resources["AccentSoft"] = _accentSoftBrush;

        _tray = new TrayService();
        _sound = new SoundService();
        _hotkeys = new HotkeyService(this);

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        _saveTimer.Tick += (_, _) => { _saveTimer.Stop(); SaveNow(); };
        _snapshotTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _snapshotTimer.Tick += (_, _) => SaveSnapshotOnly();
        _snapshotTimer.Start();

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(4200) };
        _toastTimer.Tick += (_, _) => HideToast();
        _skipConfirmTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2800) };
        _skipConfirmTimer.Tick += (_, _) => DisarmSkip();
        _undoTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _undoTimer.Tick += (_, _) => HideUndoBar();

        // 事件订阅
        _engine.StateChanged += OnEngineStateChanged;
        _engine.Tick += OnEngineTick;
        _engine.Completed += OnEngineCompleted;
        _settings.Changed += OnSettingChanged;

        _tray.ShowRequested += ShowFromTray;
        _tray.ToggleRequested += ToggleTimer;
        _tray.ResetRequested += DoReset;
        _tray.SkipRequested += DoSkip;
        _tray.ExitRequested += ExitApplication;
        _hotkeys.Pressed += OnGlobalHotkey;

        ActiveTaskItems.ItemsSource = _activeTasks;
        DoneTaskItems.ItemsSource = _doneTasks;
        SettingsPage.DataContext = _settings;

        // 恢复上次中断的计时现场
        var pendingCompletion = _engine.RestoreFrom(_data.Snapshot);
        if (pendingCompletion != null)
            ApplyCompletion(pendingCompletion, silent: true); // 应用未运行期间已到点：静默补记

        SyncTaskCurrentFlags();
        SyncTaskLists();
        UpdateTaskCount();
        FitToScreenIfNeeded();
        RestoreWindowPosition();
        Topmost = _settings.Topmost;
        ApplyPinUi();
        ApplyBackground();
        RefreshBgUi();
        ApplyWindowOpacity();
        NewTaskPlaceholder.Visibility = Visibility.Visible;

        _initialized = true;

        ApplyPage(PageKind.Timer);
        RefreshTimerUi(force: true);
        ApplyHotkeys();
        RefreshHotkeyUi();
        RefreshStats();

        // 启动后把键盘焦点放在窗口上，保证快捷键立即可用
        Loaded += (_, _) => Keyboard.Focus(this);
        Activated += (_, _) => WindowFlash.Stop(this);
        Deactivated += (_, _) => CancelHotkeyCapture();
    }

    /// <summary>小屏幕（工作区高度不足）时整体等比缩放，保证窗口完整可见。</summary>
    private void FitToScreenIfNeeded()
    {
        Rect wa = SystemParameters.WorkArea;
        double scale = 1.0;
        if (Height > wa.Height - 12) scale = Math.Min(scale, (wa.Height - 12) / Height);
        if (Width > wa.Width - 12) scale = Math.Min(scale, (wa.Width - 12) / Width);
        if (scale >= 0.999) return;

        scale = Math.Max(0.5, scale);
        RootScale.ScaleX = scale;
        RootScale.ScaleY = scale;
        Width *= scale;
        Height *= scale;
    }

    // ============================================================
    // 计时界面刷新
    // ============================================================

    private void OnEngineStateChanged()
    {
        RefreshTimerUi();
        if (_engine.Phase == TimerPhase.Idle) DisarmSkip();
        ScheduleSave();
    }

    private void OnEngineTick()
    {
        Ring.Progress = _engine.Progress;

        int secs = _engine.RemainingSeconds;
        if (secs == _lastShownSeconds) return;
        _lastShownSeconds = secs;

        string text = ModeVisuals.FormatClock(secs);
        _lastTimeText = text;
        TimeText.Text = text;
        _tray.UpdateStatus(_engine.Mode, _engine.Phase, secs, _settings.ShowTrayCountdown);
    }

    private void RefreshTimerUi(bool force = false)
    {
        TimerMode mode = _engine.Mode;
        TimerPhase phase = _engine.Phase;
        int secs = _engine.RemainingSeconds;

        Ring.Progress = _engine.Progress;

        bool modeChanged = force || mode != _lastUiMode;
        if (modeChanged)
        {
            _lastUiMode = mode;
            UpdateAccentForMode(mode, force);
            UpdateModeButtons(mode);
        }

        if (force || phase != _lastUiPhase || modeChanged)
        {
            _lastUiPhase = phase;
            RingStatusText.Text = phase switch
            {
                TimerPhase.Running => mode == TimerMode.Focus ? "专注中" : "休息中 · 可按 S 跳过",
                TimerPhase.Paused => "已暂停",
                _ => mode == TimerMode.Focus ? "准备开始" : "准备休息"
            };
            UpdatePrimaryButtonUi(mode, phase);
        }

        string timeText = ModeVisuals.FormatClock(secs);
        if (force || secs != _lastShownSeconds || !string.Equals(timeText, _lastTimeText, StringComparison.Ordinal))
        {
            _lastShownSeconds = secs;
            _lastTimeText = timeText;
            TimeText.Text = timeText;
            _tray.UpdateStatus(mode, phase, secs, _settings.ShowTrayCountdown);
        }

        UpdateTaskChipText();
    }

    private void UpdateAccentForMode(TimerMode mode, bool force)
    {
        if (!force && mode == _accentMode) return;
        _accentMode = mode;

        var (main, light, deep) = ModeVisuals.Palette(mode);

        // 注意：画刷放进资源字典后会被 WPF 冻结（只读），所以这里整体替换为新实例
        _accentBrush = new SolidColorBrush(main);
        _accentSoftBrush = new SolidColorBrush(Color.FromArgb(0x26, main.R, main.G, main.B));
        _accentGradient = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };
        _accentGradient.GradientStops.Add(new GradientStop(light, 0));
        _accentGradient.GradientStops.Add(new GradientStop(deep, 1));

        var resources = System.Windows.Application.Current.Resources;
        resources["Accent"] = _accentBrush;
        resources["AccentGradient"] = _accentGradient;
        resources["AccentSoft"] = _accentSoftBrush;

        ApplyPinUi();
    }

    private void UpdateModeButtons(TimerMode mode)
    {
        ApplyModeButton(ModeFocusButton, mode == TimerMode.Focus);
        ApplyModeButton(ModeShortButton, mode == TimerMode.ShortBreak);
        ApplyModeButton(ModeLongButton, mode == TimerMode.LongBreak);
    }

    private void ApplyModeButton(Button button, bool active)
    {
        button.Background = active ? _accentGradient : Brushes.Transparent;
        button.Foreground = active ? ActiveSegForeground : InactiveSegForeground;
        button.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
    }

    private void UpdatePrimaryButtonUi(TimerMode mode, TimerPhase phase)
    {
        if (phase == TimerPhase.Running)
        {
            PrimaryText.Text = "暂停";
            PrimaryIcon.Data = PauseIcon;
        }
        else if (phase == TimerPhase.Paused)
        {
            PrimaryText.Text = "继续";
            PrimaryIcon.Data = PlayIcon;
        }
        else
        {
            PrimaryText.Text = mode == TimerMode.Focus ? "开始专注" : "开始休息";
            PrimaryIcon.Data = PlayIcon;
        }
    }

    private void UpdateTaskChipText()
    {
        string? title = _engine.Phase != TimerPhase.Idle
            ? _engine.SessionTaskTitle
            : FindTask(_data.SelectedTaskId)?.Title;
        string text = string.IsNullOrWhiteSpace(title) ? "自由专注" : title!;
        if (string.Equals(text, _lastChipText, StringComparison.Ordinal)) return;
        _lastChipText = text;
        TaskChipText.Text = text;
    }

    private void ApplyPinUi()
    {
        PinButton.Foreground = _settings.Topmost ? _accentBrush : PinNormalBrush;
    }

    // ============================================================
    // 计时完成处理（记录 / 任务计数 / 声音 / 通知）
    // ============================================================

    private void OnEngineCompleted(object? sender, TimerCompletedEventArgs e)
    {
        ApplyCompletion(e, silent: false);
    }

    private void ApplyCompletion(TimerCompletedEventArgs e, bool silent)
    {
        // 1) 写入完成记录
        _data.Records.Add(new SessionRecord
        {
            Mode = e.FinishedMode,
            StartedAt = e.StartedAt,
            CompletedAt = e.CompletedAt,
            DurationSeconds = e.DurationSeconds,
            TaskId = e.TaskId,
            TaskTitle = e.TaskTitle
        });
        TrimRecords();

        // 2) 专注完成 → 对应任务番茄数 +1；达到预估或任务已结束时切换到下一个未完成任务
        if (e.FinishedMode == TimerMode.Focus)
        {
            bool advance = false;
            if (!string.IsNullOrEmpty(e.TaskId))
            {
                var task = FindTask(e.TaskId);
                if (task != null)
                {
                    task.CompletedPomodoros++;
                    if (task.Done || task.CompletedPomodoros >= task.EstimatedPomodoros) advance = true;
                }
            }
            var selected = FindTask(_data.SelectedTaskId);
            if (selected == null || selected.Done) advance = true;
            if (advance) SelectNextActiveTask();
        }

        // 3) 提醒（恢复补记时静默）
        if (!silent)
        {
            if (_settings.SoundEnabled) _sound.Play(e.FinishedMode, _settings.SoundVolume, _settings.CustomSoundPath);

            if (_settings.NotifyEnabled)
            {
                var (title, body) = BuildNotification(e);
                _tray.ShowBalloon(title, body);
            }

            if (_settings.BringToFrontOnComplete) ShowFromTray();

            PulseRing();
            ShowCompletionToast(e);
            if (IsVisible && !IsActive) WindowFlash.Start(this); // 窗口不在前台时闪烁任务栏
        }

        ScheduleSave();
        RefreshStats();
    }

    /// <summary>专注完成后自动选中下一个未完成任务（优先当前任务之后，其次从头找）。</summary>
    private void SelectNextActiveTask()
    {
        string? currentId = _data.SelectedTaskId;
        int currentIdx = -1;
        for (int i = 0; i < _data.Tasks.Count; i++)
        {
            if (_data.Tasks[i].Id == currentId) { currentIdx = i; break; }
        }

        string? nextId = null;
        for (int i = currentIdx + 1; i < _data.Tasks.Count; i++)
        {
            if (!_data.Tasks[i].Done) { nextId = _data.Tasks[i].Id; break; }
        }
        if (nextId == null)
        {
            for (int i = 0; i < _data.Tasks.Count; i++)
            {
                var t = _data.Tasks[i];
                if (!t.Done && t.Id != currentId) { nextId = t.Id; break; }
            }
        }

        if (nextId == null)
        {
            // 没有其它未完成任务：当前任务若仍未完成则保持选中
            var cur = FindTask(currentId);
            if (cur != null && !cur.Done) return;
        }
        if (nextId == _data.SelectedTaskId) return;

        _data.SelectedTaskId = nextId;
        SyncTaskCurrentFlags();
        UpdateTaskChipText();
    }

    // ---------------- 完成提示：横幅 / 进度环脉冲 ----------------

    private void ShowCompletionToast(TimerCompletedEventArgs e)
    {
        string task = string.IsNullOrWhiteSpace(e.TaskTitle) ? string.Empty : $"「{e.TaskTitle}」";
        string title;
        string sub;

        if (e.FinishedMode == TimerMode.Focus)
        {
            int mins = Math.Max(1, e.DurationSeconds / 60);
            string nextName = e.NextMode == TimerMode.LongBreak ? "长休息" : "短休息";
            title = e.NextMode == TimerMode.LongBreak ? "一轮番茄完成，去长休息吧" : $"专注完成 · {mins} 分钟";
            sub = e.AutoStartedNext
                ? $"{task}已自动开始{nextName} · 按 S 可跳过"
                : $"{task}按空格开始{nextName}";
        }
        else
        {
            title = "休息结束";
            sub = e.AutoStartedNext ? "已自动开始下一个专注" : "按空格开始下一个专注";
        }
        ShowToast(title, sub);
    }

    private void ShowToast(string title, string subtitle)
    {
        ToastTitle.Text = title;
        ToastSubtitle.Text = subtitle;
        ToastBanner.Visibility = Visibility.Visible;
        ToastBanner.Opacity = 1;
        var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180));
        ToastBanner.BeginAnimation(OpacityProperty, fadeIn);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void HideToast()
    {
        _toastTimer.Stop();
        if (ToastBanner.Visibility != Visibility.Visible) return;
        var fadeOut = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300));
        fadeOut.Completed += (_, _) =>
        {
            if (!_toastTimer.IsEnabled)
            {
                ToastBanner.Visibility = Visibility.Collapsed;
                ToastBanner.BeginAnimation(OpacityProperty, null);
            }
        };
        ToastBanner.BeginAnimation(OpacityProperty, fadeOut);
    }

    private void PulseRing()
    {
        var grow = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        grow.KeyFrames.Add(new EasingDoubleKeyFrame(1.035, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        grow.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(430))));
        RingPulse.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        var growY = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        growY.KeyFrames.Add(new EasingDoubleKeyFrame(1.035, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        growY.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(430))));
        RingPulse.BeginAnimation(ScaleTransform.ScaleYProperty, growY);
    }

    private (string Title, string Body) BuildNotification(TimerCompletedEventArgs e)
    {
        string taskPart = string.IsNullOrWhiteSpace(e.TaskTitle) ? string.Empty : $"「{e.TaskTitle}」";
        string nextHint;
        if (e.AutoStartedNext)
        {
            nextHint = e.NextMode == TimerMode.Focus
                ? "已自动开始下一个专注。"
                : "已自动开始休息计时。";
        }
        else
        {
            nextHint = e.NextMode == TimerMode.Focus
                ? "准备好后按「开始专注」进入下一轮。"
                : "点击通知或按 Ctrl+Alt+Space 开始休息。";
        }

        if (e.FinishedMode == TimerMode.Focus)
        {
            if (e.NextMode == TimerMode.LongBreak)
            {
                return ("完成一轮番茄！🍅",
                    $"已连续完成 {_engine.CompletedFocusInCycle} 个专注，{taskPart}辛苦了，来一次长休息吧。{nextHint}");
            }
            int mins = Math.Max(1, e.DurationSeconds / 60);
            return ("专注完成 🍅",
                $"{taskPart}完成 {mins} 分钟专注，本轮已完成 {_engine.CompletedFocusInCycle} 个番茄。{nextHint}");
        }

        return ("休息结束 ☕", nextHint);
    }

    private void TrimRecords()
    {
        const int max = 2000;
        if (_data.Records.Count <= max) return;
        _data.Records.Sort((a, b) => a.CompletedAt.CompareTo(b.CompletedAt));
        _data.Records.RemoveRange(0, _data.Records.Count - max);
    }

    // ============================================================
    // 计时控制
    // ============================================================

    private void ToggleTimer()
    {
        DisarmSkip();
        _engine.Toggle();
    }

    private void DoReset()
    {
        DisarmSkip();
        _engine.Reset();
    }

    /// <summary>跳过当前阶段：进行中/暂停中需要再确认一次，未开始时直接跳过。</summary>
    private void DoSkip()
    {
        if (_engine.Phase != TimerPhase.Idle && !_skipArmed)
        {
            ArmSkip();
            return;
        }
        DisarmSkip();
        _engine.Skip();
    }

    private void ArmSkip()
    {
        _skipArmed = true;
        SkipButton.Background = _accentSoftBrush;
        _skipConfirmTimer.Stop();
        _skipConfirmTimer.Start();
        string what = _engine.Mode == TimerMode.Focus ? "专注" : "休息";
        ShowToast("再按一次跳过", $"当前{what}进度不会计入记录（3 秒内再按 S 或点击跳过）");
    }

    private void DisarmSkip()
    {
        if (!_skipArmed) return;
        _skipArmed = false;
        _skipConfirmTimer.Stop();
        SkipButton.ClearValue(BackgroundProperty);
        if (_toastTimer.IsEnabled && ToastTitle.Text == "再按一次跳过") HideToast();
    }

    private (string? Id, string? Title) GetCurrentTaskContext()
    {
        var task = FindTask(_data.SelectedTaskId);
        return (task?.Id, task?.Title);
    }

    private void Toggle_Click(object sender, RoutedEventArgs e) => ToggleTimer();
    private void Reset_Click(object sender, RoutedEventArgs e) => DoReset();
    private void Skip_Click(object sender, RoutedEventArgs e) => DoSkip();

    private void ModeButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string tag) return;
        TimerMode mode = tag switch
        {
            "ShortBreak" => TimerMode.ShortBreak,
            "LongBreak" => TimerMode.LongBreak,
            _ => TimerMode.Focus
        };
        _engine.SwitchMode(mode);
    }

    private void OnGlobalHotkey(int id)
    {
        switch (id)
        {
            case HotkeyService.IdToggle: ToggleTimer(); break;
            case HotkeyService.IdReset: DoReset(); break;
            case HotkeyService.IdSkip: DoSkip(); break;
            case HotkeyService.IdToggleWindow:
                if (IsVisible && IsActive && WindowState != WindowState.Minimized) HideToTray(showTip: false);
                else ShowFromTray();
                break;
        }
    }

    // ============================================================
    // 任务列表
    // ============================================================

    private TaskItem? FindTask(string? id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (var t in _data.Tasks)
            if (t.Id == id) return t;
        return null;
    }

    private void SyncTaskCurrentFlags()
    {
        foreach (var t in _data.Tasks)
            t.IsCurrent = t.Id == _data.SelectedTaskId;
    }

    private void SelectTask(string? id)
    {
        if (_data.SelectedTaskId == id) return;
        _data.SelectedTaskId = id;
        SyncTaskCurrentFlags();
        UpdateTaskChipText();
        ScheduleSave();
    }

    /// <summary>按任务状态重建"未完成 / 已完成"两个列表，并刷新分组与空状态显示。</summary>
    private void SyncTaskLists()
    {
        _activeTasks.Clear();
        _doneTasks.Clear();
        foreach (var t in _data.Tasks)
        {
            if (t.Done) _doneTasks.Add(t);
            else _activeTasks.Add(t);
        }

        DoneSection.Visibility = _doneTasks.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        DoneHeaderText.Text = $"已完成 ({_doneTasks.Count})";
        DoneTaskItems.Visibility = _doneExpanded ? Visibility.Visible : Visibility.Collapsed;
        DoneChevron.Text = _doneExpanded ? "\uE70E" : "\uE70D";
        TaskEmptyState.Visibility = _data.Tasks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateTaskCount()
    {
        int total = _data.Tasks.Count;
        int active = 0;
        foreach (var t in _data.Tasks)
            if (!t.Done) active++;
        TaskCountText.Text = total == 0 ? "0 项" : (active == 0 ? "全部完成" : $"{active} 项");
    }

    private void DoneToggle_Click(object sender, RoutedEventArgs e)
    {
        _doneExpanded = !_doneExpanded;
        SyncTaskLists();
        Keyboard.Focus(this);
    }

    private void NewTaskBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (NewTaskPlaceholder == null || NewTaskBox == null) return;
        NewTaskPlaceholder.Visibility = string.IsNullOrEmpty(NewTaskBox.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewTaskBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddTaskFromInput();
            e.Handled = true;
        }
    }

    private void AddTask_Click(object sender, RoutedEventArgs e) => AddTaskFromInput();

    private void AddTaskFromInput()
    {
        string title = NewTaskBox.Text.Trim();
        if (title.Length == 0) return;

        var task = new TaskItem
        {
            Title = title,
            EstimatedPomodoros = 1,
            CreatedAt = DateTime.Now
        };
        _data.Tasks.Add(task);
        if (string.IsNullOrEmpty(_data.SelectedTaskId))
        {
            _data.SelectedTaskId = task.Id;
            SyncTaskCurrentFlags();
            UpdateTaskChipText();
        }

        NewTaskBox.Text = string.Empty;
        SyncTaskLists();
        UpdateTaskCount();
        ScheduleSave();
        TaskScroll.ScrollToEnd();
        Keyboard.Focus(this); // 释放输入焦点，让快捷键立即生效
    }

    private void TaskCheck_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var task = FindTask(id);
        if (task == null) return;

        bool newDone = !task.Done;
        task.Done = newDone;
        task.DoneAt = newDone ? DateTime.Now : null;
        if (newDone && _data.SelectedTaskId == task.Id)
        {
            _data.SelectedTaskId = null;
            SyncTaskCurrentFlags();
            UpdateTaskChipText();
        }
        if (_editingTaskId == task.Id) EndEditTask();

        SyncTaskLists();
        UpdateTaskCount();
        RefreshStats();
        ScheduleSave();
        Keyboard.Focus(this);
    }

    private void TaskRow_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (IsInsideButton(e.OriginalSource as DependencyObject)) return;
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        if (_ignoreRowUpTaskId == id)
        {
            _ignoreRowUpTaskId = null; // 双击编辑引发的抬起事件，不切换选中
            return;
        }
        if (_editingTaskId != null) return;
        var task = FindTask(id);
        if (task == null || task.Done) return; // 已完成任务不可设为当前
        SelectTask(_data.SelectedTaskId == id ? null : id);
    }

    private void TaskDelete_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var task = FindTask(id);
        if (task == null) return;

        int index = _data.Tasks.IndexOf(task);
        bool wasSelected = _data.SelectedTaskId == id;
        _data.Tasks.Remove(task);
        if (wasSelected)
        {
            _data.SelectedTaskId = null;
            SyncTaskCurrentFlags();
            UpdateTaskChipText();
        }
        if (_editingTaskId == id) EndEditTask();

        // 提供 5 秒撤销，避免误删
        _undoTask = task;
        _undoIndex = index;
        _undoWasSelected = wasSelected;
        UndoText.Text = $"已删除「{task.Title}」";
        UndoBar.Visibility = Visibility.Visible;
        _undoTimer.Stop();
        _undoTimer.Start();

        SyncTaskLists();
        UpdateTaskCount();
        RefreshStats();
        ScheduleSave();
        Keyboard.Focus(this);
    }

    private void UndoDelete_Click(object sender, RoutedEventArgs e)
    {
        var task = _undoTask;
        if (task == null) return;
        HideUndoBar();

        int index = Math.Clamp(_undoIndex, 0, _data.Tasks.Count);
        _data.Tasks.Insert(index, task);
        if (_undoWasSelected && !task.Done)
        {
            _data.SelectedTaskId = task.Id;
            SyncTaskCurrentFlags();
        }
        _undoTask = null;

        SyncTaskLists();
        UpdateTaskCount();
        UpdateTaskChipText();
        RefreshStats();
        ScheduleSave();
        Keyboard.Focus(this);
    }

    private void HideUndoBar()
    {
        _undoTimer.Stop();
        _undoTask = null;
        UndoBar.Visibility = Visibility.Collapsed;
    }

    // ---------------- 编辑任务（标题 + 预估番茄数） ----------------

    private void TaskEdit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var task = FindTask(id);
        if (task != null) BeginEditTask(task);
    }

    private void TaskTitle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2) return;
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var task = FindTask(id);
        if (task == null) return;
        _ignoreRowUpTaskId = id;
        e.Handled = true;
        BeginEditTask(task);
    }

    private void BeginEditTask(TaskItem task)
    {
        _editingTaskId = task.Id;
        _editEstimate = task.EstimatedPomodoros;
        EditTaskBox.Text = task.Title;
        EditEstimateText.Text = _editEstimate.ToString();
        EditTaskPanel.Visibility = Visibility.Visible;
        Keyboard.Focus(EditTaskBox);
        EditTaskBox.SelectAll();
    }

    private void EndEditTask()
    {
        _editingTaskId = null;
        EditTaskPanel.Visibility = Visibility.Collapsed;
    }

    private void EditEstimate_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string tag || !int.TryParse(tag, out int dir)) return;
        _editEstimate = Math.Clamp(_editEstimate + dir, 1, 24);
        EditEstimateText.Text = _editEstimate.ToString();
    }

    private void EditTaskCancel_Click(object sender, RoutedEventArgs e)
    {
        EndEditTask();
        Keyboard.Focus(this);
    }

    private void EditTaskSave_Click(object sender, RoutedEventArgs e) => SaveEditTask();

    private void EditTaskBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            SaveEditTask();
            e.Handled = true;
        }
    }

    private void SaveEditTask()
    {
        var task = FindTask(_editingTaskId);
        if (task == null)
        {
            EndEditTask();
            Keyboard.Focus(this);
            return;
        }
        string title = EditTaskBox.Text.Trim();
        if (title.Length == 0)
        {
            EditTaskBox.Focus(); // 标题不能为空，留在编辑状态
            return;
        }
        task.Title = title;
        task.EstimatedPomodoros = _editEstimate;
        EndEditTask();
        UpdateTaskChipText();
        ScheduleSave();
        Keyboard.Focus(this);
    }

    // ---------------- 任务排序 ----------------

    private void TaskMoveUp_Click(object sender, RoutedEventArgs e) => MoveActiveTask(sender, -1);

    private void TaskMoveDown_Click(object sender, RoutedEventArgs e) => MoveActiveTask(sender, 1);

    private void MoveActiveTask(object sender, int direction)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var task = FindTask(id);
        if (task == null || task.Done) return;

        int activeIndex = _activeTasks.IndexOf(task);
        int targetActive = activeIndex + direction;
        if (activeIndex < 0 || targetActive < 0 || targetActive >= _activeTasks.Count) return;

        var neighbor = _activeTasks[targetActive];
        int from = _data.Tasks.IndexOf(task);
        int to = _data.Tasks.IndexOf(neighbor);
        if (from < 0 || to < 0 || from == to) return;

        _data.Tasks.Move(from, to);
        SyncTaskLists();
        ScheduleSave();
        Keyboard.Focus(this);
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        int guard = 0;
        while (source != null && guard++ < 64)
        {
            if (source is ButtonBase) return true;
            if (source is Visual || source is System.Windows.Media.Media3D.Visual3D)
                source = VisualTreeHelper.GetParent(source);
            else
                source = LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    // ============================================================
    // 键盘快捷键（窗口内）
    // ============================================================

    private void Window_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (_capturingHotkey != null) CancelHotkeyCapture();
        // 点击任何非输入框区域（按钮、空白处等）后，把键盘焦点交还给窗口，保证快捷键可用
        if (e.OriginalSource is DependencyObject src && IsInsideTextBox(src)) return;
        if (!ReferenceEquals(Keyboard.FocusedElement, this))
            Keyboard.Focus(this);
    }

    private static bool IsInsideTextBox(DependencyObject? source)
    {
        int guard = 0;
        while (source != null && guard++ < 64)
        {
            if (source is TextBoxBase) return true;
            if (source is Visual || source is System.Windows.Media.Media3D.Visual3D)
                source = VisualTreeHelper.GetParent(source);
            else
                source = LogicalTreeHelper.GetParent(source);
        }
        return false;
    }

    private static Key ResolveKey(KeyEventArgs e)
        => e.Key == Key.ImeProcessed ? e.ImeProcessedKey
         : e.Key == Key.System ? e.SystemKey
         : e.Key;

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        // 中文输入法激活时 WPF 上报 ImeProcessed；按住 Alt 时上报 System，真实按键在对应属性里
        Key key = ResolveKey(e);

        // 正在录制全局快捷键：拦截全部按键
        if (_capturingHotkey != null)
        {
            e.Handled = true;
            HandleHotkeyCapture(key);
            return;
        }

        // 正在输入任务名 / 编辑任务时：只响应 Esc，其余按键交给输入框
        if (Keyboard.FocusedElement is TextBoxBase)
        {
            if (key == Key.Escape)
            {
                if (ReferenceEquals(Keyboard.FocusedElement, EditTaskBox)) EndEditTask();
                Keyboard.Focus(this);
                e.Handled = true;
            }
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None) return;

        switch (key)
        {
            case Key.Space:
                ToggleTimer();
                e.Handled = true;
                break;
            case Key.R:
                DoReset();
                e.Handled = true;
                break;
            case Key.S:
                DoSkip();
                e.Handled = true;
                break;
            case Key.D1:
            case Key.NumPad1:
                _engine.SwitchMode(TimerMode.Focus);
                e.Handled = true;
                break;
            case Key.D2:
            case Key.NumPad2:
                _engine.SwitchMode(TimerMode.ShortBreak);
                e.Handled = true;
                break;
            case Key.D3:
            case Key.NumPad3:
                _engine.SwitchMode(TimerMode.LongBreak);
                e.Handled = true;
                break;
            case Key.Escape:
                HideToTray(showTip: false);
                e.Handled = true;
                break;
        }
    }

    // ============================================================
    // 设置响应与背景图片
    // ============================================================

    private void OnSettingChanged(string? propertyName)
    {
        if (!_initialized) return;
        switch (propertyName)
        {
            case nameof(AppSettings.FocusMinutes):
            case nameof(AppSettings.ShortBreakMinutes):
            case nameof(AppSettings.LongBreakMinutes):
            case nameof(AppSettings.LongBreakInterval):
                _engine.ApplySettings();
                break;
            case nameof(AppSettings.Topmost):
                Topmost = _settings.Topmost;
                ApplyPinUi();
                break;
            case nameof(AppSettings.GlobalHotkeysEnabled):
            case nameof(AppSettings.HotkeyToggle):
            case nameof(AppSettings.HotkeyReset):
            case nameof(AppSettings.HotkeySkip):
            case nameof(AppSettings.HotkeyWindow):
                if (_capturingHotkey == null) ApplyHotkeys();
                RefreshHotkeyUi();
                break;
            case nameof(AppSettings.BackgroundImagePath):
            case nameof(AppSettings.BackgroundDim):
                ApplyBackground();
                break;
            case nameof(AppSettings.WindowOpacity):
                ApplyWindowOpacity();
                break;
            case nameof(AppSettings.ShowTrayCountdown):
                RefreshTimerUi(force: true);
                break;
            case nameof(AppSettings.DailyGoalPomodoros):
                if (_page == PageKind.Stats) RefreshStats();
                break;
            case nameof(AppSettings.CustomSoundPath):
                RefreshSoundUi();
                break;
            case nameof(AppSettings.AutoStart):
                ApplyAutoStartSetting();
                break;
        }
        ScheduleSave();
    }

    private void ApplyWindowOpacity()
    {
        RootScaleHost.Opacity = Math.Clamp(_settings.WindowOpacity, 0.8, 1.0);
    }

    private void ApplyAutoStartSetting()
    {
        if (_syncingAutoStart) return;
        try
        {
            AutoStartService.SetEnabled(_settings.AutoStart);
        }
        catch (Exception ex)
        {
            SettingsStore.LogError("设置开机自启失败", ex);
            _syncingAutoStart = true;
            try { _settings.AutoStart = !_settings.AutoStart; } finally { _syncingAutoStart = false; }
            ShowToast("设置开机自启失败", "无法写入系统启动项，可能被安全软件拦截");
        }
    }

    private void PreviewSound_Click(object sender, RoutedEventArgs e)
    {
        _sound.Preview(_settings.SoundVolume, _settings.CustomSoundPath);
        Keyboard.Focus(this);
    }

    private void Stepper_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string tag) return;
        string[] parts = tag.Split('|');
        if (parts.Length != 2 || !int.TryParse(parts[1], out int dir)) return;

        switch (parts[0])
        {
            case "Focus": _settings.FocusMinutes += dir * 5; break;
            case "Short": _settings.ShortBreakMinutes += dir; break;
            case "Long": _settings.LongBreakMinutes += dir * 5; break;
            case "Interval": _settings.LongBreakInterval += dir; break;
            case "Goal": _settings.DailyGoalPomodoros += dir; break;
        }
    }

    private void RefreshBgUi()
    {
        bool hasBg = !string.IsNullOrEmpty(_settings.BackgroundImagePath);
        BgFileText.Text = hasBg ? "已设置自定义背景图片（自动留一份副本）" : "未设置 · 使用默认深色主题";
        RemoveBgButton.Visibility = hasBg ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ApplyBackground()
    {
        string? path = _settings.BackgroundImagePath;
        BitmapImage? bmp = (!string.IsNullOrEmpty(path) && File.Exists(path)) ? LoadBitmap(path) : null;

        if (bmp != null)
        {
            RootBorder.Background = new ImageBrush(bmp)
            {
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
            byte alpha = (byte)Math.Round(Math.Clamp(_settings.BackgroundDim, 0, 0.9) * 255);
            ScrimBorder.Background = new SolidColorBrush(Color.FromArgb(alpha, 9, 11, 15));
            ScrimBorder.Visibility = Visibility.Visible;
            AmbientGlow.Visibility = Visibility.Collapsed;
        }
        else
        {
            RootBorder.Background = DefaultWindowBrush;
            ScrimBorder.Visibility = Visibility.Collapsed;
            AmbientGlow.Visibility = Visibility.Visible;
        }
    }

    private void ChooseBackground_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择背景图片",
            Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.tif;*.tiff|所有文件|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            string ext = Path.GetExtension(dlg.FileName);
            if (string.IsNullOrWhiteSpace(ext)) ext = ".png";
            Directory.CreateDirectory(SettingsStore.BackgroundsDir);
            string dest = Path.Combine(SettingsStore.BackgroundsDir, $"bg_{DateTime.Now:yyyyMMdd_HHmmssfff}{ext}");
            File.Copy(dlg.FileName, dest, overwrite: true);

            if (LoadBitmap(dest) == null)
            {
                try { File.Delete(dest); } catch { }
                System.Windows.MessageBox.Show(this, "无法读取这张图片，请换一张试试。", "番茄钟",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? old = _settings.BackgroundImagePath;
            _settings.BackgroundImagePath = dest;

            if (!string.IsNullOrEmpty(old) && !string.Equals(old, dest, StringComparison.OrdinalIgnoreCase)
                && old!.StartsWith(SettingsStore.BackgroundsDir, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(old); } catch { }
            }
            RefreshBgUi();
        }
        catch (Exception ex)
        {
            SettingsStore.LogError("设置背景图片失败", ex);
            System.Windows.MessageBox.Show(this, "设置背景图片失败：" + ex.Message, "番茄钟",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RemoveBackground_Click(object sender, RoutedEventArgs e)
    {
        string? old = _settings.BackgroundImagePath;
        _settings.BackgroundImagePath = null;
        if (!string.IsNullOrEmpty(old) && old!.StartsWith(SettingsStore.BackgroundsDir, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(old); } catch { }
        }
        RefreshBgUi();
    }

    // ---------------- 自定义铃声 ----------------

    private void RefreshSoundUi()
    {
        string? path = _settings.CustomSoundPath;
        bool has = !string.IsNullOrEmpty(path) && File.Exists(path);
        SoundFileText.Text = has ? "已设置自定义铃声（自动保留副本）" : "未设置 · 使用内置提示音";
        RemoveSoundButton.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChooseSound_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "选择提示音",
            Filter = "音频文件|*.wav;*.mp3;*.wma;*.m4a|所有文件|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dlg.ShowDialog(this) != true) return;
        Keyboard.Focus(this);

        string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
        if (ext != ".wav" && ext != ".mp3" && ext != ".wma" && ext != ".m4a")
        {
            System.Windows.MessageBox.Show(this, "仅支持 WAV / MP3 / WMA / M4A 格式的音频文件。", "番茄钟",
                MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        try
        {
            var info = new FileInfo(dlg.FileName);
            if (info.Length == 0)
            {
                System.Windows.MessageBox.Show(this, "这个音频文件是空的，请换一个试试。", "番茄钟",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (info.Length > 20 * 1024 * 1024)
            {
                System.Windows.MessageBox.Show(this, "音频文件超过 20 MB，作为提示音太长了，请选一个更短的音频。", "番茄钟",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            string? old = _settings.CustomSoundPath;
            _sound.Stop(); // 释放旧文件句柄，避免删除失败

            Directory.CreateDirectory(SettingsStore.SoundsDir);
            string dest = Path.Combine(SettingsStore.SoundsDir, $"sound_{DateTime.Now:yyyyMMdd_HHmmssfff}{ext}");
            File.Copy(dlg.FileName, dest, overwrite: true);

            _settings.CustomSoundPath = dest;
            if (!string.IsNullOrEmpty(old) && !string.Equals(old, dest, StringComparison.OrdinalIgnoreCase)
                && old!.StartsWith(SettingsStore.SoundsDir, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(old); } catch { }
            }
            RefreshSoundUi();
            _sound.Preview(_settings.SoundVolume, dest); // 选完立即试听，确认效果
            ShowToast("已设置自定义铃声", "点击「试听」可再次播放");
        }
        catch (Exception ex)
        {
            SettingsStore.LogError("设置自定义铃声失败", ex);
            System.Windows.MessageBox.Show(this, "设置自定义铃声失败：" + ex.Message, "番茄钟",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void RemoveSound_Click(object sender, RoutedEventArgs e)
    {
        string? old = _settings.CustomSoundPath;
        _sound.Stop();
        _settings.CustomSoundPath = null;
        if (!string.IsNullOrEmpty(old) && old!.StartsWith(SettingsStore.SoundsDir, StringComparison.OrdinalIgnoreCase))
        {
            try { File.Delete(old); } catch { }
        }
        RefreshSoundUi();
        ShowToast("已恢复内置提示音", "将播放程序合成的默认铃声");
        Keyboard.Focus(this);
    }

    private static BitmapImage? LoadBitmap(string path)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;     // 立即读入内存，不锁定文件
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.DecodePixelWidth = 1200;                    // 限制解码尺寸，节省内存
            bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    // ============================================================
    // 设置页其余操作
    // ============================================================

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(SettingsStore.DataDir);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{SettingsStore.DataDir}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            SettingsStore.LogError("打开数据目录失败", ex);
            System.Windows.MessageBox.Show(this, "无法打开数据文件夹：" + ex.Message, "番茄钟",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void ResetAllData_Click(object sender, RoutedEventArgs e)
    {
        var result = System.Windows.MessageBox.Show(this,
            "将清空所有任务、完成记录与统计，并把计时器恢复到初始状态。\n设置项（时长、外观、快捷键等）会保留。\n\n此操作不可撤销，确定要继续吗？",
            "重置全部数据", MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel);
        if (result != MessageBoxResult.OK) return;

        _data.Tasks.Clear();
        _data.Records.Clear();
        _data.SelectedTaskId = null;
        _data.Snapshot = null;
        EndEditTask();
        HideUndoBar();

        _engine.ResetAll(); // 触发 StateChanged → 刷新界面
        SyncTaskLists();
        UpdateTaskCount();
        UpdateTaskChipText();
        RefreshStats();
        SaveNow();
    }

    private void ApplyHotkeys()
    {
        if (_settings.GlobalHotkeysEnabled)
        {
            _hotkeys.RegisterAll(new (int Id, string KeyText)[]
            {
                (HotkeyService.IdToggle, _settings.HotkeyToggle),
                (HotkeyService.IdReset, _settings.HotkeyReset),
                (HotkeyService.IdSkip, _settings.HotkeySkip),
                (HotkeyService.IdToggleWindow, _settings.HotkeyWindow)
            });
        }
        else
        {
            _hotkeys.UnregisterAll();
        }
        ApplyHotkeyStatusUi();
    }

    private void ApplyHotkeyStatusUi()
    {
        if (!_settings.GlobalHotkeysEnabled)
        {
            HotkeyStatusText.Visibility = Visibility.Collapsed;
            return;
        }
        if (_hotkeys.FailedCount > 0)
        {
            HotkeyStatusText.Text = $"以下全局快捷键被其它程序占用或无效：{string.Join("、", _hotkeys.FailedLabels)}。可点击右侧按钮重新设置，或继续使用其余方式。";
            HotkeyStatusText.Visibility = Visibility.Visible;
        }
        else
        {
            HotkeyStatusText.Visibility = Visibility.Collapsed;
        }
    }

    // ---------------- 自定义全局快捷键（录制） ----------------

    private void RefreshHotkeyUi()
    {
        SetHotkeyButton(HkToggleButton, "Toggle", _settings.HotkeyToggle);
        SetHotkeyButton(HkResetButton, "Reset", _settings.HotkeyReset);
        SetHotkeyButton(HkSkipButton, "Skip", _settings.HotkeySkip);
        SetHotkeyButton(HkWindowButton, "Window", _settings.HotkeyWindow);
        HotkeyCaptureHint.Visibility = _capturingHotkey != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SetHotkeyButton(Button button, string tag, string combo)
    {
        if (_capturingHotkey == tag)
        {
            button.Content = "请按下组合键…";
            button.Foreground = _accentBrush;
        }
        else
        {
            button.Content = string.IsNullOrWhiteSpace(combo) ? "未设置" : combo;
            button.ClearValue(Control.ForegroundProperty);
        }
    }

    private void HotkeyButton_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string tag) return;
        if (_capturingHotkey == tag)
        {
            CancelHotkeyCapture();
            return;
        }
        BeginHotkeyCapture(tag);
    }

    private void BeginHotkeyCapture(string tag)
    {
        _capturingHotkey = tag;
        _hotkeys.UnregisterAll(); // 先注销，避免系统把旧组合键拦截走
        RefreshHotkeyUi();
        Keyboard.Focus(this);
    }

    private void CancelHotkeyCapture()
    {
        if (_capturingHotkey == null) return;
        _capturingHotkey = null;
        ApplyHotkeys();
        RefreshHotkeyUi();
    }

    private void HandleHotkeyCapture(Key key)
    {
        if (key == Key.Escape && Keyboard.Modifiers == ModifierKeys.None)
        {
            CancelHotkeyCapture();
            return;
        }
        if (Hotkey.IsModifierKey(key)) return;

        var hk = new Hotkey(Keyboard.Modifiers, key);
        if (!hk.IsValid)
        {
            ShowToast("快捷键无效", "组合键需要包含 Ctrl、Alt 或 Win 之一");
            return;
        }

        string tag = _capturingHotkey!;
        _capturingHotkey = null;
        string text = hk.ToString();
        switch (tag)
        {
            case "Reset": _settings.HotkeyReset = text; break;
            case "Skip": _settings.HotkeySkip = text; break;
            case "Window": _settings.HotkeyWindow = text; break;
            default: _settings.HotkeyToggle = text; break;
        }
        ApplyHotkeys();
        RefreshHotkeyUi();
    }

    // ============================================================
    // 统计页
    // ============================================================

    private void RefreshStats()
    {
        var summary = StatsBuilder.Build(_data.Tasks, _data.Records, DateTime.Now);

        // ---- 今日目标 ----
        int goal = Math.Max(1, _settings.DailyGoalPomodoros);
        int done = summary.TodayFocusCount;
        GoalDoneText.Text = done.ToString();
        GoalTotalText.Text = $"/ {goal} 个番茄";
        GoalProgress.Value = Math.Min(100.0, done * 100.0 / goal);
        bool achieved = done >= goal;
        GoalHintText.Text = achieved ? "今日目标已达成 ✓" : $"还差 {goal - done} 个";
        GoalHintText.Foreground = achieved ? _accentBrush : MutedTextBrush;
        StreakText.Text = $"连续专注 {summary.StreakDays} 天";
        WeekFocusText.Text = StatsBuilder.FormatDuration(summary.ThisWeekFocusSeconds);
        MonthFocusText.Text = StatsBuilder.FormatDuration(summary.ThisMonthFocusSeconds);

        // ---- 四宫格 ----
        StatTodayMinutes.Text = Math.Max(0, (int)Math.Round(summary.TodayFocusSeconds / 60.0)).ToString();
        StatTodayTasks.Text = summary.TodayDoneTasks.ToString();
        StatTotalCount.Text = summary.TotalFocusCount.ToString();
        if (summary.TotalFocusSeconds >= 3600)
        {
            StatTotalValue.Text = (summary.TotalFocusSeconds / 3600.0).ToString("0.#");
            StatTotalUnit.Text = "小时";
        }
        else
        {
            StatTotalValue.Text = ((int)Math.Round(summary.TotalFocusSeconds / 60.0)).ToString();
            StatTotalUnit.Text = "分钟";
        }

        // ---- 趋势图（7 天 / 4 周） ----
        ApplyChartToggleUi();
        if (_show4Weeks)
        {
            ChartTitleText.Text = "近 4 周专注";
            ChartItems.ItemsSource = summary.Bars4Weeks;
            ChartTotalText.Text = summary.Last4WeeksFocusSeconds > 0
                ? $"共 {StatsBuilder.FormatDuration(summary.Last4WeeksFocusSeconds)}"
                : "暂无记录";
        }
        else
        {
            ChartTitleText.Text = "近 7 天专注";
            ChartItems.ItemsSource = summary.Bars;
            int weekMinutes = (int)Math.Round(summary.Last7DaysFocusSeconds / 60.0);
            ChartTotalText.Text = weekMinutes > 0 ? $"共 {weekMinutes} 分钟" : "暂无记录";
        }

        // ---- 按任务统计 ----
        TaskStatsItems.ItemsSource = summary.TaskStats;
        TaskStatsEmpty.Visibility = summary.TaskStats.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // ---- 完成记录 ----
        RecordItems.ItemsSource = summary.Records;
        RecordCountText.Text = _data.Records.Count > 0 ? $"共 {_data.Records.Count} 条" : string.Empty;
        RecordEmptyState.Visibility = summary.Records.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChartRange_Click(object sender, RoutedEventArgs e)
    {
        bool show4 = (sender as FrameworkElement)?.Tag is string tag && tag == "4W";
        if (show4 == _show4Weeks) return;
        _show4Weeks = show4;
        RefreshStats();
    }

    private void ApplyChartToggleUi()
    {
        ApplyModeButton(Chart7Button, !_show4Weeks);
        ApplyModeButton(Chart4WButton, _show4Weeks);
    }

    // ============================================================
    // 页面导航
    // ============================================================

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        if (!_initialized) return;
        if ((sender as FrameworkElement)?.Tag is not string tag) return;
        PageKind page = tag switch
        {
            "Stats" => PageKind.Stats,
            "Settings" => PageKind.Settings,
            _ => PageKind.Timer
        };
        ApplyPage(page);
    }

    private void ApplyPage(PageKind page)
    {
        _page = page;
        TimerPage.Visibility = page == PageKind.Timer ? Visibility.Visible : Visibility.Collapsed;
        StatsPage.Visibility = page == PageKind.Stats ? Visibility.Visible : Visibility.Collapsed;
        SettingsPage.Visibility = page == PageKind.Settings ? Visibility.Visible : Visibility.Collapsed;

        if (page == PageKind.Stats) RefreshStats();
        if (page == PageKind.Settings)
        {
            RefreshBgUi();
            RefreshSoundUi();
            ApplyHotkeyStatusUi();
            RefreshHotkeyUi();
        }
    }

    // ============================================================
    // 窗口行为：拖动 / 最小化 / 托盘 / 退出
    // ============================================================

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        try { DragMove(); } catch { /* 忽略拖动过程中的异常 */ }
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        _settings.Topmost = !_settings.Topmost;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseToTray_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    public void ShowFromTray()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        // 临时置顶一次，把窗口可靠地带到前台（规避 Windows 前台激活限制）
        bool top = _settings.Topmost;
        Topmost = true;
        Topmost = top;
        Focus();
    }

    private void HideToTray(bool showTip)
    {
        if (!IsVisible) return;
        Hide();
        ScheduleSave();
        if (showTip && !_settings.HasShownTrayTip)
        {
            _settings.HasShownTrayTip = true;
            _tray.ShowBalloon("番茄钟仍在后台运行", "计时不会中断。点击托盘图标可随时回来，右键可开始/暂停或退出。");
            SettingsStore.SaveSettings(_settings);
        }
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (_reallyExit) return;
        e.Cancel = true;
        if (_settings.MinimizeToTrayOnClose)
        {
            HideToTray(showTip: true);
        }
        else
        {
            ExitApplication(); // 用户选择"关闭即退出"：走统一退出流程
        }
    }

    private void ExitApplication()
    {
        if (_reallyExit) return;
        _reallyExit = true;
        _saveTimer.Stop();
        _snapshotTimer.Stop();
        try { SaveNow(); } catch (Exception ex) { SettingsStore.LogError("退出保存失败", ex); }
        try { _hotkeys.Dispose(); } catch { }
        try { _tray.Dispose(); } catch { }
        try { _sound.Dispose(); } catch { }
        System.Windows.Application.Current.Shutdown();
    }

    // ---------------- 窗口位置记忆 ----------------

    private void RestoreWindowPosition()
    {
        if (_settings.WindowLeft is not double left || _settings.WindowTop is not double top) return;

        var pt = new System.Drawing.Point((int)left + 30, (int)top + 30);
        bool onScreen = false;
        foreach (var screen in System.Windows.Forms.Screen.AllScreens)
        {
            if (screen.WorkingArea.Contains(pt)) { onScreen = true; break; }
        }
        if (!onScreen) return;

        _restoringPosition = true;
        try
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
            _posLeft = left;
            _posTop = top;
        }
        finally
        {
            _restoringPosition = false;
        }
    }

    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (!_initialized || _restoringPosition) return;
        if (WindowState == WindowState.Normal && IsVisible)
        {
            _posLeft = Left;
            _posTop = Top;
        }
    }

    // ============================================================
    // 本地保存
    // ============================================================

    private void ScheduleSave()
    {
        if (!_initialized) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            if (_initialized && WindowState == WindowState.Normal && IsVisible && !_restoringPosition
                && _posLeft.HasValue && _posTop.HasValue)
            {
                _settings.WindowLeft = _posLeft;
                _settings.WindowTop = _posTop;
            }
            SettingsStore.SaveSettings(_settings);
            _data.Snapshot = _engine.CaptureSnapshot();
            SettingsStore.SaveData(_data);
        }
        catch (Exception ex)
        {
            SettingsStore.LogError("保存数据失败", ex);
        }
    }

    private void SaveSnapshotOnly()
    {
        if (_engine.Phase == TimerPhase.Idle) return;
        try
        {
            _data.Snapshot = _engine.CaptureSnapshot();
            SettingsStore.SaveData(_data);
        }
        catch (Exception ex)
        {
            SettingsStore.LogError("保存计时快照失败", ex);
        }
    }

    // ============================================================
    // 工具方法
    // ============================================================

    private static SolidColorBrush FrozenBrush(byte r, byte g, byte b)
    {
        var brush = new SolidColorBrush(Color.FromRgb(r, g, b));
        brush.Freeze();
        return brush;
    }

    private static Geometry FreezeGeometry(string data)
    {
        var geometry = Geometry.Parse(data);
        geometry.Freeze();
        return geometry;
    }

    private static LinearGradientBrush CreateAccentGradient()
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(1, 1)
        };
        brush.GradientStops.Add(new GradientStop(ModeVisuals.FocusLight, 0));
        brush.GradientStops.Add(new GradientStop(ModeVisuals.FocusDeep, 1));
        return brush;
    }
}
