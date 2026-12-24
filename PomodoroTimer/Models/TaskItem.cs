using System;
using System.Text.Json.Serialization;
using PomodoroTimer.Helpers;

namespace PomodoroTimer.Models;

/// <summary>任务条目。</summary>
public sealed class TaskItem : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    private string _title = string.Empty;
    public string Title
    {
        get => _title;
        set => Set(ref _title, value ?? string.Empty);
    }

    private int _estimatedPomodoros = 1;
    /// <summary>预计番茄数。</summary>
    public int EstimatedPomodoros
    {
        get => _estimatedPomodoros;
        set
        {
            if (Set(ref _estimatedPomodoros, Math.Clamp(value, 1, 99)))
            {
                OnPropertyChanged(nameof(PomodoroText));
                OnPropertyChanged(nameof(ProgressRatio));
            }
        }
    }

    private int _completedPomodoros;
    /// <summary>已完成的番茄数（只统计完整结束的专注）。</summary>
    public int CompletedPomodoros
    {
        get => _completedPomodoros;
        set
        {
            if (Set(ref _completedPomodoros, Math.Max(0, value)))
            {
                OnPropertyChanged(nameof(PomodoroText));
                OnPropertyChanged(nameof(ProgressRatio));
            }
        }
    }

    private bool _done;
    /// <summary>是否已完成。</summary>
    public bool Done
    {
        get => _done;
        set => Set(ref _done, value);
    }

    /// <summary>完成时刻（用于"今日完成任务"统计）。</summary>
    public DateTime? DoneAt { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    private bool _isCurrent;
    /// <summary>是否为当前正在专注的任务（运行时状态，不持久化）。</summary>
    [JsonIgnore]
    public bool IsCurrent
    {
        get => _isCurrent;
        set => Set(ref _isCurrent, value);
    }

    /// <summary>形如 "2/4" 的番茄进度文本。</summary>
    [JsonIgnore]
    public string PomodoroText => $"{CompletedPomodoros}/{EstimatedPomodoros}";

    /// <summary>0 ~ 1 的番茄完成进度（用于进度条）。</summary>
    [JsonIgnore]
    public double ProgressRatio => EstimatedPomodoros <= 0
        ? 0
        : Math.Clamp(CompletedPomodoros / (double)EstimatedPomodoros, 0, 1);
}
