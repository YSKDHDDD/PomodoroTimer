namespace PomodoroTimer.Models;

/// <summary>计时模式。</summary>
public enum TimerMode
{
    Focus = 0,
    ShortBreak = 1,
    LongBreak = 2
}

/// <summary>计时阶段（暂停与未开始都保留剩余时长，但语义不同）。</summary>
public enum TimerPhase
{
    Idle = 0,
    Running = 1,
    Paused = 2
}
