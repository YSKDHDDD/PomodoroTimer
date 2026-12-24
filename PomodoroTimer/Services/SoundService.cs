using System;
using System.IO;
using System.Media;
using PomodoroTimer.Models;

namespace PomodoroTimer.Services;

/// <summary>
/// 提示音服务：程序内合成柔和钟声（不依赖外部音频文件），支持音量调节与试听。
/// 专注结束：三声上行铃音；休息结束：明亮的上行三音。
/// </summary>
public sealed class SoundService : IDisposable
{
    private const int SampleRate = 44100;
    /// <summary>基准音量：默认 80 时与旧版全量输出响度一致。</summary>
    private const double BaseVolume = 80.0;

    private readonly short[] _focusPcm;
    private readonly short[] _breakPcm;

    // 按模式缓存当前音量的播放器（音量变化时重建）
    private MemoryStream? _focusStream;
    private MemoryStream? _breakStream;
    private SoundPlayer? _focusPlayer;
    private SoundPlayer? _breakPlayer;
    private int _focusVolume = -1;
    private int _breakVolume = -1;

    private readonly object _gate = new();
    private bool _disposed;

    public SoundService()
    {
        // 专注结束：C5 → E5 → G5 三连音，提醒"完成了，去休息"
        _focusPcm = BuildPcm(new[]
        {
            (523.25, 0.00, 0.55, 0.80),
            (659.25, 0.16, 0.55, 0.80),
            (830.61, 0.32, 0.90, 0.95),
        });
        // 休息结束：G5 → C6 → E6，明亮地把注意力叫回来
        _breakPcm = BuildPcm(new[]
        {
            (783.99, 0.00, 0.50, 0.78),
            (1046.50, 0.15, 0.50, 0.82),
            (1318.51, 0.30, 0.85, 0.92),
        });
    }

    /// <summary>播放"阶段结束"提示音（volume: 0 ~ 100）。</summary>
    public void Play(TimerMode finishedMode, int volume)
    {
        if (volume <= 0) return;
        try
        {
            lock (_gate)
            {
                if (_disposed) return;
                int v = Math.Clamp(volume, 0, 100);
                if (finishedMode == TimerMode.Focus)
                {
                    EnsureFocusPlayer(v);
                    _focusStream!.Position = 0;
                    _focusPlayer!.Stop();
                    _focusPlayer.Play();
                }
                else
                {
                    EnsureBreakPlayer(v);
                    _breakStream!.Position = 0;
                    _breakPlayer!.Stop();
                    _breakPlayer.Play();
                }
            }
        }
        catch
        {
            // 没有音频输出设备时静默失败（通知仍会显示）
        }
    }

    /// <summary>试听提示音。</summary>
    public void Preview(int volume) => Play(TimerMode.Focus, volume);

    private void EnsureFocusPlayer(int volume)
    {
        if (_focusPlayer != null && _focusVolume == volume) return;
        try { _focusPlayer?.Dispose(); } catch { }
        try { _focusStream?.Dispose(); } catch { }
        _focusStream = BuildWave(_focusPcm, volume / BaseVolume);
        _focusPlayer = new SoundPlayer(_focusStream);
        _focusVolume = volume;
        try { _focusPlayer.LoadAsync(); } catch { /* 无音频设备时忽略 */ }
    }

    private void EnsureBreakPlayer(int volume)
    {
        if (_breakPlayer != null && _breakVolume == volume) return;
        try { _breakPlayer?.Dispose(); } catch { }
        try { _breakStream?.Dispose(); } catch { }
        _breakStream = BuildWave(_breakPcm, volume / BaseVolume);
        _breakPlayer = new SoundPlayer(_breakStream);
        _breakVolume = volume;
        try { _breakPlayer.LoadAsync(); } catch { /* 无音频设备时忽略 */ }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            try { _focusPlayer?.Dispose(); } catch { }
            try { _breakPlayer?.Dispose(); } catch { }
            try { _focusStream?.Dispose(); } catch { }
            try { _breakStream?.Dispose(); } catch { }
            _focusStream = null;
            _breakStream = null;
            _focusPlayer = null;
            _breakPlayer = null;
        }
    }

    // ---------------- 合成工具 ----------------

    /// <summary>生成一段带钟声泛音的 PCM（归一化到 0.72 峰值）。</summary>
    private static short[] BuildPcm((double freq, double start, double dur, double amp)[] notes)
    {
        double totalSeconds = 0;
        foreach (var n in notes)
            totalSeconds = Math.Max(totalSeconds, n.start + n.dur);
        totalSeconds += 0.35; // 尾音余量

        int sampleCount = (int)(totalSeconds * SampleRate);
        double[] mix = new double[sampleCount];

        foreach (var (freq, start, dur, amp) in notes)
        {
            int from = (int)(start * SampleRate);
            int count = (int)(dur * SampleRate);
            double attack = 0.006; // 6ms 起音，避免爆音
            for (int i = 0; i < count && from + i < sampleCount; i++)
            {
                double t = i / (double)SampleRate;
                double env;
                if (t < attack) env = t / attack;
                else env = Math.Exp(-(t - attack) * 4.6 / dur); // 指数衰减

                // 钟声泛音列：基音 + 2次（柔化）+ 3.01次（小铃铛感）+ 4.2次（金属感）
                double phase = 2 * Math.PI * freq * t;
                // 轻微渐入的高次泛音让音头更清脆
                double attackPart = Math.Min(1.0, t / 0.03);
                double bright = (Math.Sin(phase * 2.0) * 0.32 + Math.Sin(phase * 3.01) * 0.14) * attackPart;
                double soft = Math.Sin(phase) * 1.0 + Math.Sin(phase * 4.2) * 0.06 * attackPart;
                double value = (soft + bright) * env * amp * 0.42;
                mix[from + i] += value;
            }
        }

        // 归一化到 0.72 峰值
        double peak = 0.001;
        for (int i = 0; i < sampleCount; i++) peak = Math.Max(peak, Math.Abs(mix[i]));
        double gain = 0.72 / peak;

        short[] pcm = new short[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            double v = mix[i] * gain;
            // 尾部 60ms 淡出，避免结尾咔哒声
            double tail = (sampleCount - i) / (0.06 * SampleRate);
            if (tail < 1.0) v *= Math.Max(0, tail);
            pcm[i] = (short)(Math.Clamp(v, -1.0, 1.0) * short.MaxValue);
        }
        return pcm;
    }

    /// <summary>按音量系数输出 16-bit 单声道 WAV。</summary>
    private static MemoryStream BuildWave(short[] pcm, double scale)
    {
        int sampleCount = pcm.Length;
        var ms = new MemoryStream();
        using (var bw = new BinaryWriter(ms, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            int dataBytes = sampleCount * 2;
            // RIFF
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
            // fmt
            bw.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
            bw.Write(16);
            bw.Write((short)1);            // PCM
            bw.Write((short)1);            // mono
            bw.Write(SampleRate);
            bw.Write(SampleRate * 2);      // byte rate
            bw.Write((short)2);            // block align
            bw.Write((short)16);           // bits
            // data
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            for (int i = 0; i < sampleCount; i++)
            {
                double v = pcm[i] * scale / short.MaxValue;
                short s = (short)(Math.Clamp(v, -1.0, 1.0) * short.MaxValue);
                bw.Write(s);
            }
        }
        ms.Position = 0;
        return ms;
    }
}
