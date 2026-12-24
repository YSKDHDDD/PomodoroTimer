using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Shot;

/// <summary>
/// 开发辅助：截取指定进程主窗口（或整个屏幕）的屏幕截图。
/// 用法: dotnet run --project tools/Shot -- <输出文件.png> [processName] [padding]
/// </summary>
internal static class Program
{
    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    private static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    private static readonly IntPtr HwndTopmost = new(-1);
    private static readonly IntPtr HwndNotTopmost = new(-2);
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpShowWindow = 0x0040;

    [STAThread]
    private static int Main(string[] args)
    {
        try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { } // PerMonitorV2，避免截图坐标错位

        string output = args.Length > 0 ? args[0] : "shot.png";
        string? processName = args.Length > 1 ? args[1] : null;
        int padding = args.Length > 2 && int.TryParse(args[2], out int p) ? p : 24;

        Rectangle area;
        IntPtr raised = IntPtr.Zero;
        if (!string.IsNullOrEmpty(processName))
        {
            var procs = System.Diagnostics.Process.GetProcessesByName(processName);
            IntPtr hwnd = IntPtr.Zero;
            foreach (var pr in procs)
            {
                if (pr.MainWindowHandle != IntPtr.Zero) { hwnd = pr.MainWindowHandle; break; }
            }
            if (hwnd == IntPtr.Zero)
            {
                Console.Error.WriteLine("window not found for " + processName);
                return 2;
            }
            ShowWindow(hwnd, 9); // SW_RESTORE
            // 把目标窗口临时抬到最前（可能被其它程序遮挡）
            SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpShowWindow);
            raised = hwnd;
            uint targetPid;
            uint targetThread = GetWindowThreadProcessId(hwnd, out targetPid);
            uint thisThread = GetCurrentThreadId();
            AttachThreadInput(thisThread, targetThread, true);
            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            AttachThreadInput(thisThread, targetThread, false);
            System.Threading.Thread.Sleep(600);
            GetWindowRect(hwnd, out RECT r);
            area = Rectangle.FromLTRB(r.Left - padding, r.Top - padding, r.Right + padding, r.Bottom + padding);
            // 裁剪到虚拟桌面范围（支持多显示器，含负坐标）
            var screen = new Rectangle(
                GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
            area.Intersect(screen);
        }
        else
        {
            area = Screen.PrimaryScreen!.Bounds;
        }

        using var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.CopyFromScreen(area.Location, Point.Empty, area.Size, CopyPixelOperation.SourceCopy);
        }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        bmp.Save(output, ImageFormat.Png);
        if (raised != IntPtr.Zero)
            SetWindowPos(raised, HwndNotTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize);
        Console.WriteLine($"saved {output} ({area.Width}x{area.Height})");
        return 0;
    }
}
