using System;
using System.Windows.Threading;
using PomodoroTimer.Models;

namespace PomodoroTimer.Services;

/// <summary>一次阶段正常结束（或恢复时补记）的事件参数。</summary>
public sealed class TimerCompletedEventArgs
{
    public TimerMode FinishedMode { get; init; }
    public TimerMode NextMode { get; init; }
    public int DurationSeconds { get; init; }
    public DateTime StartedAt { get; init; }
    public DateTime CompletedAt { get; init; }
    public string? TaskId { get; init; }
    public string? TaskTitle { get; init; }

    /// <summary>下一阶段是否已经自动开始。</summary>
    public bool AutoStartedNext { get; init; }
}

/// <summary>
/// 番茄钟计时引擎（纯逻辑，不依赖界面）。
/// 关键设计：运行中以"目标结束时刻 - 当前墙上时钟"计算剩余，因此系统睡眠/休眠、
/// 或界面卡顿后剩余时间依然准确；DispatcherTimer 只负责驱动刷新。
/// </summary>
public sealed class TimerEngine
{
    private readonly AppSettings _settings;
    private readonly Func<(string? Id, string? Title)> _taskProvider;
    private readonly DispatcherTimer _timer;
    private DateTime _targetEnd;

    public TimerEngine(AppSettings settings, Func<(string? Id, string? Title)> taskProvider)
    {
        _settings = settings;
        _taskProvider = taskProvider;
        // 250ms 刷新一次：进度环足够顺滑，同时把唤醒次数降到最低（长时间运行更省电）
        _timer = new DispatcherTimer(DispatcherPriority.Render)
        {
            Interval = TimeSpan.FromMilliseconds(250)
        };
        _timer.Tick += (_, _) => OnTimerTick();
    }

    // ---------------- 状态 ----------------

    public TimerMode Mode { get; private set; } = TimerMode.Focus;
    public TimerPhase Phase { get; private set; } = TimerPhase.Idle;

    /// <summary>当前阶段的总秒数。</summary>
    public int TotalSeconds { get; private set; }

    /// <summary>剩余秒数（带小数，用于进度环平滑动画）。</summary>
    public double RemainingExact { get; private set; }

    public int RemainingSeconds => (int)Math.Ceiling(Math.Max(0, RemainingExact) - 1e-6);

    /// <summary>0 → 1 的完成进度。</summary>
    public double Progress => TotalSeconds <= 0 ? 0 : Math.Clamp(1.0 - RemainingExact / TotalSeconds, 0, 1);

    /// <summary>本轮（距上次长休）已完成的专注数。</summary>
    public int CompletedFocusInCycle { get; private set; }

    public DateTime? SessionStartedAt { get; private set; }
    public string? SessionTaskId { get; private set; }
    public string? SessionTaskTitle { get; private set; }

    /// <summary>每次刷新（约 100ms，仅运行中）。</summary>
    public event Action? Tick;
    /// <summary>模式 / 阶段 / 总时长发生变化。</summary>
    public event Action? StateChanged;
    /// <summary>阶段正常结束。</summary>
    public event EventHandler<TimerCompletedEventArgs>? Completed;

    public int DurationOf(TimerMode mode) => mode switch
    {
        TimerMode.Focus => _settings.FocusMinutes * 60,
        TimerMode.ShortBreak => _settings.ShortBreakMinutes * 60,
        TimerMode.LongBreak => _settings.LongBreakMinutes * 60,
        _ => _settings.FocusMinutes * 60
    };

    // ---------------- 控制 ----------------

    /// <summary>开始或继续。</summary>
    public void StartOrResume()
    {
        if (Phase == TimerPhase.Running) return;
        var now = DateTime.Now;
        if (Phase == TimerPhase.Idle)
        {
            if (RemainingExact <= 0.01) RemainingExact = TotalSeconds;
            if (TotalSeconds <= 0)
            {
                TotalSeconds = DurationOf(Mode);
                RemainingExact = TotalSeconds;
            }
            SessionStartedAt = now;
            (SessionTaskId, SessionTaskTitle) = _taskProvider();
        }
        _targetEnd = now.AddSeconds(RemainingExact);
        Phase = TimerPhase.Running;
        _timer.Start();
        StateChanged?.Invoke();
        Tick?.Invoke();
    }

    /// <summary>暂停，并冻结剩余时间。</summary>
    public void Pause()
    {
        if (Phase != TimerPhase.Running) return;
        var now = DateTime.Now;
        double remaining = (_targetEnd - now).TotalSeconds;
        if (remaining <= 0)
        {
            // 恰好在暂停瞬间到点：直接按完成处理
            RemainingExact = 0;
            HandleComplete(now);
            return;
        }
        RemainingExact = remaining;
        Phase = TimerPhase.Paused;
        _timer.Stop();
        StateChanged?.Invoke();
    }

    public void Toggle()
    {
        if (Phase == TimerPhase.Running) Pause();
        else StartOrResume();
    }

    /// <summary>重置当前阶段到完整时长（不产生记录）。</summary>
    public void Reset()
    {
        _timer.Stop();
        Phase = TimerPhase.Idle;
        TotalSeconds = DurationOf(Mode);
        RemainingExact = TotalSeconds;
        SessionStartedAt = null;
        SessionTaskId = null;
        SessionTaskTitle = null;
        StateChanged?.Invoke();
    }

    /// <summary>跳过当前阶段（不计完成、不写记录），停在下一阶段的起始处。</summary>
    public void Skip()
    {
        _timer.Stop();
        var now = DateTime.Now;
        TimerMode next;
        if (Mode == TimerMode.Focus)
        {
            next = TimerMode.ShortBreak;
        }
        else
        {
            next = TimerMode.Focus;
            if (Mode == TimerMode.LongBreak)
                CompletedFocusInCycle = 0; // 长休被跳过也算休息过一轮
        }
        EnterMode(next, autoStart: false, now);
        StateChanged?.Invoke();
    }

    /// <summary>手动切换到某个模式：该模式从完整时长、未开始状态起步。</summary>
    public void SwitchMode(TimerMode mode)
    {
        // 再次点击当前模式不打断正在进行的计时，避免误触重置
        if (mode == Mode) return;

        _timer.Stop();
        Mode = mode;
        TotalSeconds = DurationOf(mode);
        RemainingExact = TotalSeconds;
        Phase = TimerPhase.Idle;
        SessionStartedAt = null;
        SessionTaskId = null;
        SessionTaskTitle = null;
        StateChanged?.Invoke();
    }

    /// <summary>
    /// 设置变化后调用：仅在"未开始"状态同步新的时长；运行/暂停中的会话不被打断，
    /// 新时长从下一次会话生效。
    /// </summary>
    public void ApplySettings()
    {
        if (Phase != TimerPhase.Idle) return;
        TotalSeconds = DurationOf(Mode);
        RemainingExact = TotalSeconds;
        StateChanged?.Invoke();
    }

    // ---------------- 内部推进 ----------------

    private void OnTimerTick()
    {
        if (Phase != TimerPhase.Running) return;
        var now = DateTime.Now;
        double remaining = (_targetEnd - now).TotalSeconds;
        if (remaining <= 0)
        {
            RemainingExact = 0;
            HandleComplete(now);
            return;
        }
        RemainingExact = remaining;
        Tick?.Invoke();
    }

    private void HandleComplete(DateTime now)
    {
        _timer.Stop();
        var finished = Mode;
        var startedAt = SessionStartedAt ?? now.AddSeconds(-TotalSeconds);
        string? taskId = SessionTaskId;
        string? taskTitle = SessionTaskTitle;
        int duration = TotalSeconds;

        TimerMode next;
        bool autoStart;
        if (finished == TimerMode.Focus)
        {
            CompletedFocusInCycle++;
            int interval = Math.Max(1, _settings.LongBreakInterval);
            next = CompletedFocusInCycle >= interval ? TimerMode.LongBreak : TimerMode.ShortBreak;
            autoStart = _settings.AutoStartBreak;
        }
        else
        {
            next = TimerMode.Focus;
            autoStart = _settings.AutoStartFocus;
            if (finished == TimerMode.LongBreak)
                CompletedFocusInCycle = 0;
        }

        EnterMode(next, autoStart, now);

        Completed?.Invoke(this, new TimerCompletedEventArgs
        {
            FinishedMode = finished,
            NextMode = next,
            DurationSeconds = duration,
            StartedAt = startedAt,
            CompletedAt = now,
            TaskId = taskId,
            TaskTitle = taskTitle,
            AutoStartedNext = autoStart
        });

        StateChanged?.Invoke();
        Tick?.Invoke();
    }

    private void EnterMode(TimerMode next, bool autoStart, DateTime now)
    {
        Mode = next;
        TotalSeconds = DurationOf(next);
        RemainingExact = TotalSeconds;
        SessionStartedAt = null;
        SessionTaskId = null;
        SessionTaskTitle = null;

        if (autoStart)
        {
            SessionStartedAt = now;
            (SessionTaskId, SessionTaskTitle) = _taskProvider();
            _targetEnd = now.AddSeconds(TotalSeconds);
            Phase = TimerPhase.Running;
            _timer.Start();
        }
        else
        {
            Phase = TimerPhase.Idle;
            _timer.Stop();
        }
    }

    // ---------------- 快照与恢复（处理应用异常退出/重启的中断） ----------------

    public TimerSnapshot CaptureSnapshot()
    {
        double remaining = Phase == TimerPhase.Running
            ? Math.Max(0, (_targetEnd - DateTime.Now).TotalSeconds)
            : RemainingExact;

        return new TimerSnapshot
        {
            Mode = Mode,
            Phase = Phase,
            RemainingSeconds = (int)Math.Ceiling(remaining),
            TargetEndUtc = Phase == TimerPhase.Running ? _targetEnd.ToUniversalTime() : null,
            CompletedFocusInCycle = CompletedFocusInCycle,
            SessionStartedAtUtc = SessionStartedAt?.ToUniversalTime(),
            SessionTaskId = SessionTaskId,
            SessionTaskTitle = SessionTaskTitle
        };
    }

    /// <summary>
    /// 用快照恢复现场。返回非 null 表示"应用未运行期间阶段已结束"，
    /// 调用方应据此补记一条完成记录（静默，不再响铃）。
    /// </summary>
    public TimerCompletedEventArgs? RestoreFrom(TimerSnapshot? snapshot)
    {
        _timer.Stop();
        if (snapshot == null)
        {
            CompletedFocusInCycle = 0;
            Mode = TimerMode.Focus;
            TotalSeconds = DurationOf(Mode);
            RemainingExact = TotalSeconds;
            Phase = TimerPhase.Idle;
            SessionStartedAt = null;
            SessionTaskId = null;
            SessionTaskTitle = null;
            return null;
        }

        var now = DateTime.Now;
        CompletedFocusInCycle = Math.Max(0, snapshot.CompletedFocusInCycle);
        Mode = snapshot.Mode;
        TotalSeconds = DurationOf(Mode);
        SessionStartedAt = snapshot.SessionStartedAtUtc?.ToLocalTime();
        SessionTaskId = snapshot.SessionTaskId;
        SessionTaskTitle = snapshot.SessionTaskTitle;

        switch (snapshot.Phase)
        {
            case TimerPhase.Running when snapshot.TargetEndUtc is DateTime endUtc:
            {
                var end = endUtc.ToLocalTime();
                double remaining = (end - now).TotalSeconds;
                if (remaining > 0.05)
                {
                    // 仍在计时中：继续跑（睡眠/关机时间已自然扣除）
                    _targetEnd = end;
                    RemainingExact = remaining;
                    Phase = TimerPhase.Running;
                    _timer.Start();
                    return null;
                }

                // 已过期：按完成处理，但下一阶段不自动开始（避免启动即自动计时）
                return CompleteExpired(end, now, snapshot);
            }
            case TimerPhase.Paused:
                Phase = TimerPhase.Paused;
                RemainingExact = Math.Clamp(snapshot.RemainingSeconds, 0.1, TotalSeconds);
                SessionStartedAt = snapshot.SessionStartedAtUtc?.ToLocalTime() ?? now;
                return null;

            default:
                Phase = TimerPhase.Idle;
                RemainingExact = TotalSeconds;
                SessionStartedAt = null;
                SessionTaskId = null;
                SessionTaskTitle = null;
                return null;
        }
    }

    /// <summary>清空全部计时状态（用于"重置全部数据"）。</summary>
    public void ResetAll()
    {
        RestoreFrom(null);
        StateChanged?.Invoke();
    }

    private TimerCompletedEventArgs CompleteExpired(DateTime end, DateTime now, TimerSnapshot snapshot)
    {
        var finished = snapshot.Mode;
        int duration = TotalSeconds;
        var startedAt = (snapshot.SessionStartedAtUtc?.ToLocalTime()) ?? end.AddSeconds(-duration);
        string? taskId = snapshot.SessionTaskId;
        string? taskTitle = snapshot.SessionTaskTitle;
        TimerMode next;

        if (finished == TimerMode.Focus)
        {
            CompletedFocusInCycle++;
            next = CompletedFocusInCycle >= Math.Max(1, _settings.LongBreakInterval)
                ? TimerMode.LongBreak
                : TimerMode.ShortBreak;
        }
        else
        {
            next = TimerMode.Focus;
            if (finished == TimerMode.LongBreak)
                CompletedFocusInCycle = 0;
        }

        EnterMode(next, autoStart: false, now);

        return new TimerCompletedEventArgs
        {
            FinishedMode = finished,
            NextMode = next,
            DurationSeconds = duration,
            StartedAt = startedAt,
            CompletedAt = end,
            TaskId = taskId,
            TaskTitle = taskTitle,
            AutoStartedNext = false
        };
    }
}
