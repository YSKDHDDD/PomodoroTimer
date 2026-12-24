using System;
using System.Collections.Generic;
using System.Windows.Media;
using PomodoroTimer.Models;

namespace PomodoroTimer.Helpers;

/// <summary>柱状图单柱（近 7 天 / 近 4 周共用）。</summary>
public sealed class DayBarItem
{
    public string MinutesLabel { get; init; } = string.Empty;
    public string DayLabel { get; init; } = string.Empty;
    public double BarHeight { get; init; }
    public double BarWidth { get; init; } = 18;
    public Brush BarBrush { get; init; } = Brushes.Transparent;
    public Brush LabelBrush { get; init; } = Brushes.Gray;
}

/// <summary>按任务统计的一行。</summary>
public sealed class TaskStatItem
{
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;
    public double Percent { get; init; }
    public Brush Brush { get; init; } = Brushes.Transparent;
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
    public int ThisWeekFocusSeconds { get; init; }
    public int ThisWeekFocusCount { get; init; }
    public int ThisMonthFocusSeconds { get; init; }
    public int ThisMonthFocusCount { get; init; }
    public int TotalFocusSeconds { get; init; }
    public int TotalFocusCount { get; init; }
    /// <summary>连续有专注记录的天数（今天还没专注时从昨天往前算）。</summary>
    public int StreakDays { get; init; }
    public int Last4WeeksFocusSeconds { get; init; }
    public List<DayBarItem> Bars { get; init; } = new();
    public List<DayBarItem> Bars4Weeks { get; init; } = new();
    public List<TaskStatItem> TaskStats { get; init; } = new();
    public List<RecordRowItem> Records { get; init; } = new();
}

/// <summary>统计计算：今日 / 目标 / 连续天数 / 本周本月 / 趋势 / 任务分布 / 记录列表。只把"专注"计入专注时长与番茄数。</summary>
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

    /// <summary>把秒数格式化为「45 分钟」或「1.5 小时」。</summary>
    public static string FormatDuration(int seconds)
    {
        if (seconds <= 0) return "0 分钟";
        if (seconds >= 3600) return $"{seconds / 3600.0:0.#} 小时";
        return $"{Math.Max(1, (int)Math.Round(seconds / 60.0))} 分钟";
    }

    public static StatsSummary Build(IEnumerable<TaskItem> tasks, IReadOnlyList<SessionRecord> records, DateTime now)
    {
        DateTime today = now.Date;
        // 周一为一周的开始
        DateTime weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));

        // ---- 按天 / 周 / 月 / 任务汇总（只算专注） ----
        var focusSecondsByDay = new Dictionary<DateTime, int>();
        var taskSeconds = new Dictionary<string, int>(StringComparer.Ordinal);
        var taskCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        int todayFocusSeconds = 0, todayFocusCount = 0;
        int weekSeconds = 0, weekCount = 0;
        int monthSeconds = 0, monthCount = 0;
        int totalSeconds = 0, totalCount = 0;

        foreach (var rec in records)
        {
            if (rec.Mode != TimerMode.Focus) continue;
            int sec = Math.Max(0, rec.DurationSeconds);
            totalSeconds += sec;
            totalCount++;
            if (sec <= 0) continue;

            DateTime day = rec.CompletedAt.Date;
            focusSecondsByDay.TryGetValue(day, out int cur);
            focusSecondsByDay[day] = cur + sec;

            if (day == today)
            {
                todayFocusSeconds += sec;
                todayFocusCount++;
            }
            if (day >= weekStart && day < weekStart.AddDays(7))
            {
                weekSeconds += sec;
                weekCount++;
            }
            if (day.Year == today.Year && day.Month == today.Month)
            {
                monthSeconds += sec;
                monthCount++;
            }

            string title = string.IsNullOrWhiteSpace(rec.TaskTitle) ? "自由专注" : rec.TaskTitle!.Trim();
            taskSeconds.TryGetValue(title, out int ts);
            taskSeconds[title] = ts + sec;
            taskCounts.TryGetValue(title, out int tc);
            taskCounts[title] = tc + 1;
        }

        // ---- 连续专注天数（今天还没专注时从昨天往前算，不因今天未开始而断掉） ----
        int streak = 0;
        DateTime cursor = focusSecondsByDay.ContainsKey(today) ? today : today.AddDays(-1);
        while (focusSecondsByDay.TryGetValue(cursor, out int s) && s > 0)
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        // ---- 近 7 天柱状图 ----
        var days = new List<(DateTime Day, int Minutes)>();
        int maxMinutes = 1;
        int last7Seconds = 0;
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
                BarWidth = 18,
                BarBrush = isToday ? (minutes > 0 ? TodayBarBrush : ZeroBarBrush) : NormalBarBrush,
                LabelBrush = isToday ? TodayLabelBrush : NormalLabelBrush
            });
        }

        // ---- 近 4 周柱状图（本周在最右） ----
        var weekMinutes = new int[4];
        int maxWeekMinutes = 1;
        int last4WeeksSeconds = 0;
        for (int k = 0; k < 4; k++)
        {
            DateTime ws = weekStart.AddDays(-7 * k);
            int sec = 0;
            for (int d = 0; d < 7; d++)
            {
                if (focusSecondsByDay.TryGetValue(ws.AddDays(d), out int s))
                    sec += s;
            }
            last4WeeksSeconds += sec;
            int minutes = (int)Math.Round(sec / 60.0);
            weekMinutes[k] = minutes;
            maxWeekMinutes = Math.Max(maxWeekMinutes, minutes);
        }

        var bars4Weeks = new List<DayBarItem>(4);
        for (int k = 3; k >= 0; k--)
        {
            int minutes = weekMinutes[k];
            bool isCurrent = k == 0;
            double height = minutes <= 0 ? 2.5 : Math.Max(5, minutes / (double)maxWeekMinutes * 84.0);
            bars4Weeks.Add(new DayBarItem
            {
                MinutesLabel = minutes > 0 ? minutes.ToString() : string.Empty,
                DayLabel = k == 0 ? "本周" : (k == 1 ? "上周" : $"{k}周前"),
                BarHeight = height,
                BarWidth = 28,
                BarBrush = isCurrent ? (minutes > 0 ? TodayBarBrush : ZeroBarBrush) : NormalBarBrush,
                LabelBrush = isCurrent ? TodayLabelBrush : NormalLabelBrush
            });
        }

        // ---- 按任务统计（累计专注时长，取前 5 项） ----
        var taskStats = new List<TaskStatItem>();
        if (taskSeconds.Count > 0)
        {
            var orderedTasks = new List<KeyValuePair<string, int>>(taskSeconds);
            orderedTasks.Sort((a, b) =>
            {
                int c = b.Value.CompareTo(a.Value);
                if (c != 0) return c;
                c = taskCounts[b.Key].CompareTo(taskCounts[a.Key]);
                if (c != 0) return c;
                return string.Compare(a.Key, b.Key, StringComparison.Ordinal);
            });

            int maxSec = Math.Max(1, orderedTasks[0].Value);
            int takeTasks = Math.Min(5, orderedTasks.Count);
            for (int i = 0; i < takeTasks; i++)
            {
                var kv = orderedTasks[i];
                taskStats.Add(new TaskStatItem
                {
                    Title = kv.Key,
                    Detail = $"{taskCounts[kv.Key]} 个 · {FormatDuration(kv.Value)}",
                    Percent = Math.Min(100.0, kv.Value * 100.0 / maxSec),
                    Brush = TodayBarBrush
                });
            }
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
            ThisWeekFocusSeconds = weekSeconds,
            ThisWeekFocusCount = weekCount,
            ThisMonthFocusSeconds = monthSeconds,
            ThisMonthFocusCount = monthCount,
            TotalFocusSeconds = totalSeconds,
            TotalFocusCount = totalCount,
            StreakDays = streak,
            Last4WeeksFocusSeconds = last4WeeksSeconds,
            Bars = bars,
            Bars4Weeks = bars4Weeks,
            TaskStats = taskStats,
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
