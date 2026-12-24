using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace PomodoroTimer.Models;

/// <summary>用户数据根对象（保存到 %AppData%\PomodoroTimer\data.json）。</summary>
public sealed class AppData
{
    public ObservableCollection<TaskItem> Tasks { get; set; } = new();
    public List<SessionRecord> Records { get; set; } = new();

    /// <summary>当前选中的任务 Id（null 表示自由专注）。</summary>
    public string? SelectedTaskId { get; set; }

    /// <summary>计时运行快照（用于异常退出后的恢复）。</summary>
    public TimerSnapshot? Snapshot { get; set; }
}
