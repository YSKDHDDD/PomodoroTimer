using System.Windows.Media;
using PomodoroTimer.Models;

namespace PomodoroTimer.Helpers;

/// <summary>三种计时模式的配色与显示名统一出口。</summary>
public static class ModeVisuals
{
    // 专注：番茄红
    public static readonly Color FocusMain = Color.FromRgb(0xFF, 0x6B, 0x5C);
    public static readonly Color FocusLight = Color.FromRgb(0xFF, 0xB8, 0x6C);
    public static readonly Color FocusDeep = Color.FromRgb(0xFF, 0x5E, 0x68);

    // 短休息：薄荷绿
    public static readonly Color ShortMain = Color.FromRgb(0x34, 0xD3, 0x99);
    public static readonly Color ShortLight = Color.FromRgb(0x5E, 0xEA, 0xD4);
    public static readonly Color ShortDeep = Color.FromRgb(0x2D, 0xD4, 0xA6);

    // 长休息：天空蓝
    public static readonly Color LongMain = Color.FromRgb(0x60, 0xA5, 0xFA);
    public static readonly Color LongLight = Color.FromRgb(0x7D, 0xD3, 0xFC);
    public static readonly Color LongDeep = Color.FromRgb(0x81, 0x8C, 0xF8);

    public static string DisplayName(TimerMode mode) => mode switch
    {
        TimerMode.Focus => "专注",
        TimerMode.ShortBreak => "短休息",
        TimerMode.LongBreak => "长休息",
        _ => "专注"
    };

    /// <summary>返回 (主色, 渐变亮色, 渐变深色)。</summary>
    public static (Color Main, Color Light, Color Deep) Palette(TimerMode mode) => mode switch
    {
        TimerMode.ShortBreak => (ShortMain, ShortLight, ShortDeep),
        TimerMode.LongBreak => (LongMain, LongLight, LongDeep),
        _ => (FocusMain, FocusLight, FocusDeep)
    };

    public static string FormatClock(int totalSeconds)
    {
        if (totalSeconds < 0) totalSeconds = 0;
        return $"{totalSeconds / 60:00}:{totalSeconds % 60:00}";
    }
}
