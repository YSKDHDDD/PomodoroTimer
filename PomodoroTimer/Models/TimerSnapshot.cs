using System;

namespace PomodoroTimer.Models;

/// <summary>计时的运行快照，用于应用异常退出/重新打开后恢复计时现场。</summary>
public sealed class TimerSnapshot
{
    public TimerMode Mode { get; set; } = TimerMode.Focus;
    public TimerPhase Phase { get; set; } = TimerPhase.Idle;

    /// <summary>保存时刻的剩余秒数。</summary>
    public int RemainingSeconds { get; set; }

    /// <summary>运行中时的目标结束时刻（UTC），以墙上时钟为准，睡眠/休眠后依然准确。</summary>
    public DateTime? TargetEndUtc { get; set; }

    /// <summary>本轮（距上次长休）已完成的专注数。</summary>
    public int CompletedFocusInCycle { get; set; }

    public DateTime? SessionStartedAtUtc { get; set; }
    public string? SessionTaskId { get; set; }
    public string? SessionTaskTitle { get; set; }
}
