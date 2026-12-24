using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace PomodoroTimer.Helpers;

/// <summary>窗口不在前台时闪烁任务栏按钮，提醒用户计时结束；窗口激活后停止。</summary>
public static class WindowFlash
{
    private const uint FlashAll = 0x00000003;
    private const uint FlashTimerNoFg = 0x0000000C;
    private const uint FlashStop = 0x00000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct FlashWInfo
    {
        public uint Size;
        public IntPtr Hwnd;
        public uint Flags;
        public uint Count;
        public uint Timeout;
    }

    [DllImport("user32.dll")]
    private static extern bool FlashWindowEx(ref FlashWInfo info);

    /// <summary>开始闪烁（窗口已是前台时不做任何事）。</summary>
    public static void Start(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero || window.IsActive) return;
            var info = new FlashWInfo
            {
                Size = (uint)Marshal.SizeOf<FlashWInfo>(),
                Hwnd = hwnd,
                Flags = FlashAll | FlashTimerNoFg,
                Count = uint.MaxValue,
                Timeout = 0
            };
            FlashWindowEx(ref info);
        }
        catch
        {
            // 闪烁失败不影响提醒
        }
    }

    /// <summary>停止闪烁（窗口重新激活时调用）。</summary>
    public static void Stop(Window window)
    {
        try
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            var info = new FlashWInfo
            {
                Size = (uint)Marshal.SizeOf<FlashWInfo>(),
                Hwnd = hwnd,
                Flags = FlashStop
            };
            FlashWindowEx(ref info);
        }
        catch
        {
            // 忽略
        }
    }
}
