using System;
using System.Collections.Generic;
using System.Windows.Media;
using PomodoroTimer.Models;

namespace PomodoroTimer.Helpers;

/// <summary>近 7 天柱状图单柱。</summary>
public sealed class DayBarItem
{
    public string MinutesLabel { get; init; } = string.Empty;
    public string DayLabel { get; init; } = string.Empty;
    public double BarHeight { get; init; }
    public Brush BarBrush { get; init; } = Brushes.Transparent;
    public Brush LabelBrush { get; init; } = Brushes.Gray;
}

/// <summary>完成记录列表行。</summary>
public sealed class RecordRowItem
{
    public string TimeLabel { get; init; } = string.Empty;
    public string ModeLabel { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string DurationLabel { get; init; } = string.Empty;
    public Brush ChipBrush { get; init; } = Brushes.Transparent;
    public Brush ChipForeground { get; init; } = Brushes.White;
}

public sealed class StatsSummary
{
    public int TodayFocusSeconds { get; init; }
    public int TodayFocusCount { get; init; }
    public int TodayDoneTasks { get; init; }
    public int Last7DaysFocusSeconds { get; init; }
    public List<DayBarItem> Bars { get; init; } = new();
    public List<RecordRowItem> Records { get; init; } = new();
}

/// <summary>统计计算：今日 / 近 7 天 / 记录列表。只把"专注"计入专注时长与番茄数。</summary>
public static class StatsBuilder
{
    private static readonly Brush ZeroBarBrush = Frozen(Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
    private static readonly Brush NormalBarBrush = Frozen(Color.FromRgb(0x4B, 0x52, 0x61));
    private static readonly Brush TodayBarBrush = FrozenGradient(
        Color.FromRgb(0xFF, 0xB8, 0x6C), Color.FromRgb(0xFF, 0x54, 0x68));
    private static readonly Brush TodayLabelBrush = Frozen(Color.FromRgb(0xFF, 0x8E, 0x82));
    private static readonly Brush NormalLabelBrush = Frozen(Color.FromRgb(0x8B, 0x93, 0xA0));

    // 记录类型徽标
    private static readonly Brush FocusChipBg = Frozen(Color.FromArgb(0x29, 0xFF, 0x6B, 0x5C));
    private static readonly Brush FocusChipFg = Frozen(Color.FromRgb(0xFF, 0xA7, 0x9C));
    private static readonly Brush ShortChipBg = Frozen(Color.FromArgb(0x26, 0x34, 0xD3, 0x99));
    private static readonly Brush ShortChipFg = Frozen(Color.FromRgb(0x7D, 0xEB, 0xC0));
    private static readonly Brush LongChipBg = Frozen(Color.FromArgb(0x26, 0x60, 0xA5, 0xFA));
    private static readonly Brush LongChipFg = Frozen(Color.FromRgb(0xA8, 0xCA, 0xFF));

    private static readonly string[] WeekdayNames = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };

    public static StatsSummary Build(IEnumerable<TaskItem> tasks, IReadOnlyList<SessionRecord> records, DateTime now)
    {
        DateTime today = now.Date;

        // ---- 按天汇总（只算专注） ----
        var focusSecondsByDay = new Dictionary<DateTime, int>();
        int todayFocusSeconds = 0, todayFocusCount = 0;
        int last7Seconds = 0;

        foreach (var rec in records)
        {
            if (rec.Mode != TimerMode.Focus) continue;
            DateTime day = rec.CompletedAt.Date;
            int sec = Math.Max(0, rec.DurationSeconds);
            focusSecondsByDay.TryGetValue(day, out int cur);
            focusSecondsByDay[day] = cur + sec;

            if (day == today)
            {
                todayFocusSeconds += sec;
                todayFocusCount++;
            }
        }

        // ---- 近 7 天柱状图 ----
        var days = new List<(DateTime Day, int Minutes)>();
        int maxMinutes = 1;
        for (int i = -6; i <= 0; i++)
        {
            DateTime day = today.AddDays(i);
            focusSecondsByDay.TryGetValue(day, out int sec);
            int minutes = (int)Math.Round(sec / 60.0);
            days.Add((day, minutes));
            last7Seconds += sec;
            maxMinutes = Math.Max(maxMinutes, minutes);
        }

        var bars = new List<DayBarItem>(7);
        foreach (var (day, minutes) in days)
        {
            bool isToday = day == today;
            double height = minutes <= 0 ? 2.5 : Math.Max(5, minutes / (double)maxMinutes * 84.0);
            bars.Add(new DayBarItem
            {
                MinutesLabel = minutes > 0 ? minutes.ToString() : string.Empty,
                DayLabel = isToday ? "今天" : WeekdayNames[(int)day.DayOfWeek],
                BarHeight = height,
                BarBrush = isToday ? (minutes > 0 ? TodayBarBrush : ZeroBarBrush) : NormalBarBrush,
                LabelBrush = isToday ? TodayLabelBrush : NormalLabelBrush
            });
        }

        // ---- 今日完成任务数 ----
        int doneTasksToday = 0;
        foreach (var t in tasks)
        {
            if (t.Done && t.DoneAt.HasValue && t.DoneAt.Value.Date == today)
                doneTasksToday++;
        }

        // ---- 最近完成记录（倒序，最多 120 条） ----
        var ordered = new List<SessionRecord>(records);
        ordered.Sort((a, b) => b.CompletedAt.CompareTo(a.CompletedAt));
        var rows = new List<RecordRowItem>();
        int take = Math.Min(ordered.Count, 120);
        for (int i = 0; i < take; i++)
        {
            var rec = ordered[i];
            rows.Add(new RecordRowItem
            {
                TimeLabel = FormatTimeLabel(rec.CompletedAt, today),
                ModeLabel = rec.Mode switch
                {
                    TimerMode.Focus => "专注",
                    TimerMode.ShortBreak => "短休",
                    _ => "长休"
                },
                Title = string.IsNullOrWhiteSpace(rec.TaskTitle)
                    ? (rec.Mode == TimerMode.Focus ? "自由专注" : "休息片刻")
                    : rec.TaskTitle!,
                DurationLabel = $"{Math.Max(1, (int)Math.Round(rec.DurationSeconds / 60.0))} 分钟",
                ChipBrush = rec.Mode switch
                {
                    TimerMode.Focus => FocusChipBg,
                    TimerMode.ShortBreak => ShortChipBg,
                    _ => LongChipBg
                },
                ChipForeground = rec.Mode switch
                {
                    TimerMode.Focus => FocusChipFg,
                    TimerMode.ShortBreak => ShortChipFg,
                    _ => LongChipFg
                }
            });
        }

        return new StatsSummary
        {
            TodayFocusSeconds = todayFocusSeconds,
            TodayFocusCount = todayFocusCount,
            TodayDoneTasks = doneTasksToday,
            Last7DaysFocusSeconds = last7Seconds,
            Bars = bars,
            Records = rows
        };
    }

    private static string FormatTimeLabel(DateTime time, DateTime today)
    {
        if (time.Date == today) return $"今天 {time:HH:mm}";
        if (time.Date == today.AddDays(-1)) return $"昨天 {time:HH:mm}";
        if (time.Year == today.Year) return time.ToString("MM-dd HH:mm");
        return time.ToString("yy-MM-dd HH:mm");
    }

    private static Brush Frozen(Color color)
    {
        var b = new SolidColorBrush(color);
        b.Freeze();
        return b;
    }

    private static Brush FrozenGradient(Color from, Color to)
    {
        var b = new LinearGradientBrush
        {
            StartPoint = new System.Windows.Point(0, 0),
            EndPoint = new System.Windows.Point(0, 1)
        };
        b.GradientStops.Add(new GradientStop(from, 0));
        b.GradientStops.Add(new GradientStop(to, 1));
        b.Freeze();
        return b;
    }
}
