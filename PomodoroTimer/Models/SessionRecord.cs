using System;

namespace PomodoroTimer.Models;

/// <summary>一次完成（或补记）的计时记录。</summary>
public sealed class SessionRecord
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public TimerMode Mode { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime CompletedAt { get; set; }

    /// <summary>该阶段的完整时长（秒）。</summary>
    public int DurationSeconds { get; set; }

    /// <summary>关联任务（快照，任务删除后记录仍保留）。</summary>
    public string? TaskId { get; set; }
    public string? TaskTitle { get; set; }
}
