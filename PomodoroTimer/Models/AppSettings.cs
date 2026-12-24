using System;
using PomodoroTimer.Helpers;

namespace PomodoroTimer.Models;

/// <summary>应用设置（保存到 %AppData%\PomodoroTimer\settings.json）。</summary>
public sealed class AppSettings : ObservableObject
{
    private int _focusMinutes = 25;
    /// <summary>专注时长（分钟），默认 25。</summary>
    public int FocusMinutes
    {
        get => _focusMinutes;
        set => Set(ref _focusMinutes, Math.Clamp(value, 5, 120));
    }

    private int _shortBreakMinutes = 5;
    /// <summary>短休息时长（分钟），默认 5。</summary>
    public int ShortBreakMinutes
    {
        get => _shortBreakMinutes;
        set => Set(ref _shortBreakMinutes, Math.Clamp(value, 1, 30));
    }

    private int _longBreakMinutes = 15;
    /// <summary>长休息时长（分钟），默认 15。</summary>
    public int LongBreakMinutes
    {
        get => _longBreakMinutes;
        set => Set(ref _longBreakMinutes, Math.Clamp(value, 5, 90));
    }

    private int _longBreakInterval = 4;
    /// <summary>每完成 N 个专注后进入长休息，默认 4。</summary>
    public int LongBreakInterval
    {
        get => _longBreakInterval;
        set => Set(ref _longBreakInterval, Math.Clamp(value, 2, 8));
    }

    private bool _autoStartBreak = true;
    /// <summary>专注结束后自动开始休息。</summary>
    public bool AutoStartBreak
    {
        get => _autoStartBreak;
        set => Set(ref _autoStartBreak, value);
    }

    private bool _autoStartFocus;
    /// <summary>休息结束后自动开始下一个专注。</summary>
    public bool AutoStartFocus
    {
        get => _autoStartFocus;
        set => Set(ref _autoStartFocus, value);
    }

    private bool _soundEnabled = true;
    /// <summary>计时结束播放提示音。</summary>
    public bool SoundEnabled
    {
        get => _soundEnabled;
        set => Set(ref _soundEnabled, value);
    }

    private bool _notifyEnabled = true;
    /// <summary>计时结束弹出桌面通知。</summary>
    public bool NotifyEnabled
    {
        get => _notifyEnabled;
        set => Set(ref _notifyEnabled, value);
    }

    private int _soundVolume = 80;
    /// <summary>提示音音量（0 ~ 100，默认 80）。</summary>
    public int SoundVolume
    {
        get => _soundVolume;
        set => Set(ref _soundVolume, Math.Clamp(value, 0, 100));
    }

    private bool _bringToFrontOnComplete;
    /// <summary>计时结束时把主窗口带到前台。</summary>
    public bool BringToFrontOnComplete
    {
        get => _bringToFrontOnComplete;
        set => Set(ref _bringToFrontOnComplete, value);
    }

    private bool _minimizeToTrayOnClose = true;
    /// <summary>点击关闭按钮时最小化到系统托盘（而不是退出）。</summary>
    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set => Set(ref _minimizeToTrayOnClose, value);
    }

    private bool _topmost;
    /// <summary>窗口置顶。</summary>
    public bool Topmost
    {
        get => _topmost;
        set => Set(ref _topmost, value);
    }

    private bool _globalHotkeysEnabled = true;
    /// <summary>启用系统级全局快捷键。</summary>
    public bool GlobalHotkeysEnabled
    {
        get => _globalHotkeysEnabled;
        set => Set(ref _globalHotkeysEnabled, value);
    }

    private string _hotkeyToggle = "Ctrl+Alt+Space";
    /// <summary>全局快捷键：开始 / 暂停。</summary>
    public string HotkeyToggle
    {
        get => _hotkeyToggle;
        set => Set(ref _hotkeyToggle, NormalizeHotkey(value, "Ctrl+Alt+Space"));
    }

    private string _hotkeyReset = "Ctrl+Alt+R";
    /// <summary>全局快捷键：重置。</summary>
    public string HotkeyReset
    {
        get => _hotkeyReset;
        set => Set(ref _hotkeyReset, NormalizeHotkey(value, "Ctrl+Alt+R"));
    }

    private string _hotkeySkip = "Ctrl+Alt+S";
    /// <summary>全局快捷键：跳过。</summary>
    public string HotkeySkip
    {
        get => _hotkeySkip;
        set => Set(ref _hotkeySkip, NormalizeHotkey(value, "Ctrl+Alt+S"));
    }

    private string _hotkeyWindow = "Ctrl+Alt+O";
    /// <summary>全局快捷键：显示 / 隐藏窗口。</summary>
    public string HotkeyWindow
    {
        get => _hotkeyWindow;
        set => Set(ref _hotkeyWindow, NormalizeHotkey(value, "Ctrl+Alt+O"));
    }

    private static string NormalizeHotkey(string? value, string fallback)
        => string.IsNullOrWhiteSpace(value) ? fallback : value!.Trim();

    private bool _showTrayCountdown = true;
    /// <summary>计时中在托盘图标上显示剩余分钟数。</summary>
    public bool ShowTrayCountdown
    {
        get => _showTrayCountdown;
        set => Set(ref _showTrayCountdown, value);
    }

    private int _dailyGoalPomodoros = 8;
    /// <summary>每日番茄目标（个），默认 8。</summary>
    public int DailyGoalPomodoros
    {
        get => _dailyGoalPomodoros;
        set => Set(ref _dailyGoalPomodoros, Math.Clamp(value, 1, 24));
    }

    private bool _autoStart;
    /// <summary>开机自动启动（与注册表 Run 项保持同步）。</summary>
    public bool AutoStart
    {
        get => _autoStart;
        set => Set(ref _autoStart, value);
    }

    private double _windowOpacity = 1.0;
    /// <summary>窗口不透明度（0.8 ~ 1.0）。</summary>
    public double WindowOpacity
    {
        get => _windowOpacity;
        set => Set(ref _windowOpacity, Math.Clamp(Math.Round(value, 2), 0.8, 1.0));
    }

    private string? _backgroundImagePath;
    /// <summary>自定义背景图片（保存在数据目录 backgrounds 文件夹下的副本路径）。</summary>
    public string? BackgroundImagePath
    {
        get => _backgroundImagePath;
        set => Set(ref _backgroundImagePath, value);
    }

    private string? _customSoundPath;
    /// <summary>自定义提示音文件（保存在数据目录 sounds 文件夹下的副本路径）；null 表示使用内置提示音。</summary>
    public string? CustomSoundPath
    {
        get => _customSoundPath;
        set => Set(ref _customSoundPath, value);
    }

    private double _backgroundDim = 0.55;
    /// <summary>背景图上的暗色遮罩浓度（0 ~ 0.9）。</summary>
    public double BackgroundDim
    {
        get => _backgroundDim;
        set => Set(ref _backgroundDim, Math.Clamp(Math.Round(value, 3), 0, 0.9));
    }

    /// <summary>上次关闭时窗口位置（用于打开时恢复）。</summary>
    public double? WindowLeft { get; set; }
    public double? WindowTop { get; set; }

    /// <summary>是否已提示过"仍在托盘运行"。</summary>
    public bool HasShownTrayTip { get; set; }

    /// <summary>设置变更后发出（用于全局响应；事件不参与 JSON 序列化）。</summary>
    public event Action<string?>? Changed;

    private new bool Set<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        if (!base.Set(ref field, value, propertyName)) return false;
        Changed?.Invoke(propertyName);
        return true;
    }

    private new void OnPropertyChanged([System.Runtime.CompilerServices.CallerMemberName] string? propertyName = null)
    {
        base.OnPropertyChanged(propertyName);
        Changed?.Invoke(propertyName);
    }
}
