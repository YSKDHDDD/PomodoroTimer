using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Drive;

/// <summary>
/// 开发辅助：向指定进程窗口发送真实的鼠标/键盘输入（用于界面冒烟测试）。
/// 用法:
///   Drive info  &lt;proc&gt;
///   Drive tap   &lt;proc&gt; &lt;imgX&gt; &lt;imgY&gt; [capturePadding]
///   Drive dbl   &lt;proc&gt; &lt;imgX&gt; &lt;imgY&gt; [capturePadding]
///   Drive key   &lt;proc&gt; &lt;VK_HEX&gt;
///   Drive type  &lt;proc&gt; &lt;text&gt;
///   Drive wheel &lt;proc&gt; &lt;delta&gt; &lt;imgX&gt; &lt;imgY&gt; [capturePadding]
/// </summary>
internal static class Program
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extraInfo);
    [DllImport("user32.dll")] private static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extraInfo);
    [DllImport("user32.dll")] private static extern uint SendInput(uint nInputs, INPUT[] inputs, int cbSize);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hWnd);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint Type;
        public InputUnion Union;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)] public MOUSEINPUT Mouse;
        [FieldOffset(0)] public KEYBDINPUT Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MOUSEINPUT
    {
        public int Dx, Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort Vk;
        public ushort Scan;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    private const uint MouseLeftDown = 0x0002;
    private const uint MouseLeftUp = 0x0004;
    private const uint MouseWheel = 0x0800;
    private const uint KeyUp = 0x0002;
    private const uint KeyUnicode = 0x0004;

    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNotTopmost = new(-2);

    private static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }
        if (args.Length < 1) { Console.Error.WriteLine("no command"); return 1; }

        string cmd = args[0].ToLowerInvariant();

        // raw 系列：不激活目标窗口，直接向前台窗口发送输入（用于操作文件对话框等）
        if (cmd == "rawtype")
        {
            foreach (char ch in args[1])
            {
                SendUnicode(ch, false);
                Thread.Sleep(22);
                SendUnicode(ch, true);
                Thread.Sleep(22);
            }
            Thread.Sleep(100);
            Console.WriteLine("ok rawtype");
            return 0;
        }
        if (cmd == "rawkey")
        {
            byte vk = Convert.ToByte(args[1], 16);
            keybd_event(vk, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            keybd_event(vk, 0, KeyUp, UIntPtr.Zero);
            Thread.Sleep(100);
            Console.WriteLine("ok rawkey");
            return 0;
        }
        if (cmd == "info")
        {
            IntPtr h = FindWindow(args[1]);
            if (h == IntPtr.Zero) { Console.Error.WriteLine("window not found"); return 2; }
            GetWindowRect(h, out RECT r);
            Console.WriteLine($"rect={r.Left},{r.Top},{r.Right},{r.Bottom} size={r.Right - r.Left}x{r.Bottom - r.Top}");
            return 0;
        }

        IntPtr hwnd = FindWindow(args[1]);
        if (hwnd == IntPtr.Zero) { Console.Error.WriteLine("window not found"); return 2; }
        Raise(hwnd);
        Thread.Sleep(180);

        switch (cmd)
        {
            case "tap":
            case "dbl":
            {
                GetWindowRect(hwnd, out RECT r);
                int pad = args.Length > 4 ? int.Parse(args[4]) : 24;
                int x = r.Left + (int.Parse(args[2]) - pad);
                int y = r.Top + (int.Parse(args[3]) - pad);
                MoveAndClick(hwnd, x, y, cmd == "dbl");
                break;
            }
            case "wheel":
            {
                GetWindowRect(hwnd, out RECT r);
                int pad = args.Length > 5 ? int.Parse(args[5]) : 24;
                int x = r.Left + (int.Parse(args[3]) - pad);
                int y = r.Top + (int.Parse(args[4]) - pad);
                SetCursorPos(x, y);
                Thread.Sleep(80);
                int delta = int.Parse(args[2]);
                for (int i = 0; i < 6; i++)
                {
                    mouse_event(MouseWheel, 0, 0, delta, UIntPtr.Zero);
                    Thread.Sleep(40);
                }
                break;
            }
            case "key":
            {
                byte vk = Convert.ToByte(args[2], 16);
                keybd_event(vk, 0, 0, UIntPtr.Zero);
                Thread.Sleep(40);
                keybd_event(vk, 0, KeyUp, UIntPtr.Zero);
                break;
            }
            case "type":
            {
                string text = args[2];
                foreach (char ch in text)
                {
                    SendUnicode(ch, false);
                    Thread.Sleep(25);
                    SendUnicode(ch, true);
                    Thread.Sleep(25);
                }
                break;
            }
            default:
                Console.Error.WriteLine("unknown command " + cmd);
                return 1;
        }

        Thread.Sleep(120);
        Console.WriteLine("ok " + cmd + " fg=" + (GetForegroundWindow() == hwnd));
        return 0;
    }

    private static void MoveAndClick(IntPtr hwnd, int x, int y, bool doubleClick)
    {
        SetCursorPos(x, y);
        Thread.Sleep(90);
        int clicks = doubleClick ? 2 : 1;
        for (int i = 0; i < clicks; i++)
        {
            mouse_event(MouseLeftDown, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(40);
            mouse_event(MouseLeftUp, 0, 0, 0, UIntPtr.Zero);
            Thread.Sleep(80);
        }
    }

    private static void SendUnicode(char ch, bool keyUp)
    {
        var input = new INPUT
        {
            Type = 1,
            Union = new InputUnion
            {
                Keyboard = new KEYBDINPUT
                {
                    Vk = 0,
                    Scan = ch,
                    Flags = KeyUnicode | (keyUp ? KeyUp : 0),
                    Time = 0,
                    ExtraInfo = IntPtr.Zero
                }
            }
        };
        var arr = new[] { input, input };
        uint sent = SendInput(2, arr, Marshal.SizeOf<INPUT>());
        if (sent != 2 && !keyUp)
        {
            // 逐条发送兜底
            SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
            input.Union.Keyboard.Flags = KeyUnicode | KeyUp;
            SendInput(1, new[] { input }, Marshal.SizeOf<INPUT>());
        }
    }

    private static void Raise(IntPtr hwnd)
    {
        ShowWindow(hwnd, 9);
        SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, 0x0002 | 0x0001 | 0x0040);
        SetWindowPos(hwnd, HwndNotTopmost, 0, 0, 0, 0, 0x0002 | 0x0001);
        uint pid;
        uint targetThread = GetWindowThreadProcessId(hwnd, out pid);
        uint thisThread = GetCurrentThreadId();
        AttachThreadInput(thisThread, targetThread, true);
        BringWindowToTop(hwnd);
        SetForegroundWindow(hwnd);
        AttachThreadInput(thisThread, targetThread, false);
        Thread.Sleep(120);
    }

    private static IntPtr FindWindow(string processName)
    {
        foreach (var p in System.Diagnostics.Process.GetProcessesByName(processName))
        {
            if (p.MainWindowHandle != IntPtr.Zero) return p.MainWindowHandle;
        }
        return IntPtr.Zero;
    }
}
