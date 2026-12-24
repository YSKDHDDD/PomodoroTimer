using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace PomodoroTimer.Services;

/// <summary>一个快捷键组合（修饰键 + 主键），支持 "Ctrl+Alt+Space" 形式的文本互转。</summary>
public readonly record struct Hotkey(ModifierKeys Modifiers, Key Key)
{
    /// <summary>至少包含 Ctrl / Alt / Win 之一，避免占用普通按键。</summary>
    public bool IsValid =>
        Key != Key.None && Key != Key.System &&
        (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0;

    public override string ToString()
    {
        var sb = new StringBuilder();
        if ((Modifiers & ModifierKeys.Control) != 0) sb.Append("Ctrl+");
        if ((Modifiers & ModifierKeys.Alt) != 0) sb.Append("Alt+");
        if ((Modifiers & ModifierKeys.Shift) != 0) sb.Append("Shift+");
        if ((Modifiers & ModifierKeys.Windows) != 0) sb.Append("Win+");
        sb.Append(KeyName(Key));
        return sb.ToString();
    }

    public static string KeyName(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9) return ((char)('0' + ((int)key - (int)Key.D0))).ToString();
        if (key >= Key.NumPad0 && key <= Key.NumPad9) return "Num" + ((int)key - (int)Key.NumPad0);
        return key switch
        {
            Key.Space => "Space",
            Key.Return => "Enter",
            Key.Escape => "Esc",
            _ => key.ToString()
        };
    }

    public static bool TryParse(string? text, out Hotkey hotkey)
    {
        hotkey = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string[] parts = text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0) return false;

        ModifierKeys mods = ModifierKeys.None;
        for (int i = 0; i < parts.Length - 1; i++)
        {
            switch (parts[i].ToLowerInvariant())
            {
                case "ctrl":
                case "control": mods |= ModifierKeys.Control; break;
                case "alt": mods |= ModifierKeys.Alt; break;
                case "shift": mods |= ModifierKeys.Shift; break;
                case "win":
                case "windows": mods |= ModifierKeys.Windows; break;
                default: return false;
            }
        }

        if (!TryParseKey(parts[^1], out Key key)) return false;
        var hk = new Hotkey(mods, key);
        if (!hk.IsValid) return false;
        hotkey = hk;
        return true;
    }

    private static bool TryParseKey(string token, out Key key)
    {
        key = Key.None;
        if (token.Length == 1)
        {
            char c = char.ToUpperInvariant(token[0]);
            if (c >= 'A' && c <= 'Z') { key = (Key)((int)Key.A + (c - 'A')); return true; }
            if (c >= '0' && c <= '9') { key = (Key)((int)Key.D0 + (c - '0')); return true; }
        }
        if (token.Length == 4 && token.StartsWith("Num", StringComparison.OrdinalIgnoreCase) && char.IsDigit(token[3]))
        {
            key = (Key)((int)Key.NumPad0 + (token[3] - '0'));
            return true;
        }
        if (token.Equals("Space", StringComparison.OrdinalIgnoreCase)) { key = Key.Space; return true; }
        if (token.Equals("Enter", StringComparison.OrdinalIgnoreCase) || token.Equals("Return", StringComparison.OrdinalIgnoreCase)) { key = Key.Return; return true; }
        if (token.Equals("Esc", StringComparison.OrdinalIgnoreCase) || token.Equals("Escape", StringComparison.OrdinalIgnoreCase)) { key = Key.Escape; return true; }
        return Enum.TryParse(token, ignoreCase: true, out key) && key != Key.None;
    }

    /// <summary>是否为单独的修饰键 / 系统键（录制快捷键时忽略）。</summary>
    public static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
        Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin or
        Key.System or Key.None or Key.DeadCharProcessed;
}

/// <summary>
/// 系统级全局快捷键（RegisterHotKey）。默认：
/// Ctrl+Alt+Space 开始/暂停 · Ctrl+Alt+R 重置 · Ctrl+Alt+S 跳过 · Ctrl+Alt+O 显示/隐藏窗口，
/// 均可在设置中自定义。
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private const int WmHotkey = 0x0312;
    private const uint ModAlt = 0x0001;
    private const uint ModControl = 0x0002;
    private const uint ModShift = 0x0004;
    private const uint ModWin = 0x0008;
    private const uint ModNoRepeat = 0x4000;

    public const int IdToggle = 0x9101;
    public const int IdSkip = 0x9102;
    public const int IdReset = 0x9103;
    public const int IdToggleWindow = 0x9104;

    public const string DefaultToggle = "Ctrl+Alt+Space";
    public const string DefaultReset = "Ctrl+Alt+R";
    public const string DefaultSkip = "Ctrl+Alt+S";
    public const string DefaultWindow = "Ctrl+Alt+O";

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private readonly IntPtr _hwnd;
    private readonly HwndSource? _source;
    private readonly List<int> _active = new();
    private bool _disposed;

    /// <summary>注册失败（被其它程序占用或无效）的快捷键数量。</summary>
    public int FailedCount { get; private set; }

    /// <summary>注册失败的快捷键标签（用于界面提示）。</summary>
    public List<string> FailedLabels { get; } = new();

    /// <summary>按下已注册的全局快捷键（参数为热键 Id）。</summary>
    public event Action<int>? Pressed;

    public HotkeyService(Window window)
    {
        // 提前确保窗口句柄存在（Hide 到托盘后句柄依然有效，热键持续可用）
        _hwnd = new WindowInteropHelper(window).EnsureHandle();
        _source = HwndSource.FromHwnd(_hwnd);
        _source?.AddHook(WndProc);
    }

    /// <summary>注册一组全局快捷键（会先注销旧的热键）。</summary>
    public void RegisterAll(IEnumerable<(int Id, string KeyText)> bindings)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        UnregisterAll();
        FailedCount = 0;
        FailedLabels.Clear();

        foreach (var (id, text) in bindings)
        {
            if (!Hotkey.TryParse(text, out var hk))
            {
                FailedCount++;
                FailedLabels.Add(string.IsNullOrWhiteSpace(text) ? "未设置" : text);
                continue;
            }

            uint mods = ModNoRepeat;
            if ((hk.Modifiers & ModifierKeys.Alt) != 0) mods |= ModAlt;
            if ((hk.Modifiers & ModifierKeys.Control) != 0) mods |= ModControl;
            if ((hk.Modifiers & ModifierKeys.Shift) != 0) mods |= ModShift;
            if ((hk.Modifiers & ModifierKeys.Windows) != 0) mods |= ModWin;

            int vk = KeyInterop.VirtualKeyFromKey(hk.Key);
            if (vk != 0 && RegisterHotKey(_hwnd, id, mods, (uint)vk))
            {
                _active.Add(id);
            }
            else
            {
                FailedCount++;
                FailedLabels.Add(hk.ToString());
            }
        }
    }

    public void UnregisterAll()
    {
        if (_hwnd == IntPtr.Zero) return;
        foreach (int id in _active)
            UnregisterHotKey(_hwnd, id);
        _active.Clear();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotkey)
        {
            handled = true;
            Pressed?.Invoke(wParam.ToInt32());
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterAll();
        _source?.RemoveHook(WndProc);
    }
}
