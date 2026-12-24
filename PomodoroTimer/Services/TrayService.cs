using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using PomodoroTimer.Helpers;
using PomodoroTimer.Models;

namespace PomodoroTimer.Services;

/// <summary>系统托盘：常驻图标（计时中显示剩余分钟）、深色右键菜单、气泡通知。</summary>
public sealed class TrayService : IDisposable
{
    private readonly NotifyIcon _notifyIcon;
    private readonly ContextMenuStrip _menu;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _toggleItem;
    private Icon? _icon;
    private Icon? _dynamicIcon;
    private IntPtr _dynamicHandle;
    private string _iconKey = string.Empty;
    private bool _disposed;

    public event Action? ShowRequested;
    public event Action? ToggleRequested;
    public event Action? ResetRequested;
    public event Action? SkipRequested;
    public event Action? ExitRequested;

    public TrayService()
    {
        _statusItem = new ToolStripMenuItem("番茄钟") { Enabled = false };
        _toggleItem = new ToolStripMenuItem("开始计时");
        var resetItem = new ToolStripMenuItem("重置当前计时");
        var skipItem = new ToolStripMenuItem("跳过当前阶段");
        var showItem = new ToolStripMenuItem("显示主窗口");
        var exitItem = new ToolStripMenuItem("退出番茄钟");

        _toggleItem.Click += (_, _) => ToggleRequested?.Invoke();
        resetItem.Click += (_, _) => ResetRequested?.Invoke();
        skipItem.Click += (_, _) => SkipRequested?.Invoke();
        showItem.Click += (_, _) => ShowRequested?.Invoke();
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        _menu = new ContextMenuStrip
        {
            Renderer = new DarkMenuRenderer(),
            BackColor = Color.FromArgb(30, 33, 38),
            ForeColor = Color.FromArgb(232, 234, 237),
            ShowImageMargin = false,
            ShowCheckMargin = false,
            Padding = new Padding(3, 4, 3, 4),
            Font = new Font("Microsoft YaHei UI", 9f),
            AutoSize = true
        };
        _menu.Items.AddRange(new ToolStripItem[]
        {
            _statusItem,
            new ToolStripSeparator(),
            _toggleItem,
            resetItem,
            skipItem,
            new ToolStripSeparator(),
            showItem,
            exitItem
        });
        foreach (ToolStripItem item in _menu.Items)
        {
            if (item is ToolStripMenuItem)
                item.Padding = new Padding(8, 5, 16, 5);
        }

        _icon = LoadTrayIcon();
        _notifyIcon = new NotifyIcon
        {
            Icon = _icon,
            Text = "番茄钟",
            ContextMenuStrip = _menu,
            Visible = true
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowRequested?.Invoke();
        };
        _notifyIcon.DoubleClick += (_, _) => ShowRequested?.Invoke();
        _notifyIcon.BalloonTipClicked += (_, _) => ShowRequested?.Invoke();
    }

    /// <summary>更新托盘提示文字、菜单项状态与动态图标。</summary>
    public void UpdateStatus(TimerMode mode, TimerPhase phase, int remainingSeconds, bool showCountdown = true)
    {
        if (_disposed) return;
        string modeName = ModeVisuals.DisplayName(mode);
        string time = ModeVisuals.FormatClock(remainingSeconds);
        string phaseName = phase switch
        {
            TimerPhase.Running => mode == TimerMode.Focus ? "专注中" : "休息中",
            TimerPhase.Paused => "已暂停",
            _ => "未开始"
        };

        string tip = $"{modeName} · {time} · {phaseName}";
        _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
        _statusItem.Text = $"  {modeName}  {time}  ·  {phaseName}";
        _toggleItem.Text = phase == TimerPhase.Running ? "暂停计时" : (phase == TimerPhase.Paused ? "继续计时" : "开始计时");

        UpdateCountdownIcon(mode, phase, remainingSeconds, showCountdown);
    }

    // ---------------- 动态托盘图标 ----------------

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static readonly Color FocusIconColor = Color.FromArgb(0xE8, 0x5A, 0x4F);
    private static readonly Color ShortIconColor = Color.FromArgb(0x2F, 0xA8, 0x7F);
    private static readonly Color LongIconColor = Color.FromArgb(0x45, 0x7F, 0xD4);
    private static readonly Color PausedIconColor = Color.FromArgb(0x5A, 0x62, 0x70);

    private void UpdateCountdownIcon(TimerMode mode, TimerPhase phase, int remainingSeconds, bool showCountdown)
    {
        int minutes = Math.Max(0, (int)Math.Ceiling(remainingSeconds / 60.0));
        string key = (!showCountdown || phase == TimerPhase.Idle)
            ? "idle"
            : $"{(int)mode}:{(int)phase}:{minutes}";
        if (key == _iconKey) return;
        _iconKey = key;

        if (key == "idle")
        {
            RestoreStaticIcon();
            return;
        }

        Color color = phase == TimerPhase.Paused
            ? PausedIconColor
            : mode switch
            {
                TimerMode.ShortBreak => ShortIconColor,
                TimerMode.LongBreak => LongIconColor,
                _ => FocusIconColor
            };

        try
        {
            var (icon, handle) = CreateCountdownIcon(minutes, color);
            DisposeDynamicIcon();
            _dynamicIcon = icon;
            _dynamicHandle = handle;
            _notifyIcon.Icon = icon;
        }
        catch
        {
            RestoreStaticIcon();
        }
    }

    private void RestoreStaticIcon()
    {
        DisposeDynamicIcon();
        try { _notifyIcon.Icon = _icon ?? SystemIcons.Application; } catch { /* 忽略 */ }
    }

    private void DisposeDynamicIcon()
    {
        if (_dynamicIcon != null)
        {
            try { _dynamicIcon.Dispose(); } catch { }
            _dynamicIcon = null;
        }
        if (_dynamicHandle != IntPtr.Zero)
        {
            try { DestroyIcon(_dynamicHandle); } catch { }
            _dynamicHandle = IntPtr.Zero;
        }
    }

    /// <summary>绘制圆形底色 + 剩余分钟数的托盘图标（32px 位图，由系统缩放显示）。</summary>
    private static (Icon Icon, IntPtr Handle) CreateCountdownIcon(int minutes, Color fill)
    {
        const int size = 32;
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        try
        {
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(System.Drawing.Color.Transparent);

                using (var path = new GraphicsPath())
                {
                    int r = 9;
                    var rect = new Rectangle(1, 1, size - 2, size - 2);
                    path.AddArc(rect.X, rect.Y, r, r, 180, 90);
                    path.AddArc(rect.Right - r, rect.Y, r, r, 270, 90);
                    path.AddArc(rect.Right - r, rect.Bottom - r, r, r, 0, 90);
                    path.AddArc(rect.X, rect.Bottom - r, r, r, 90, 90);
                    path.CloseFigure();
                    using var brush = new SolidBrush(fill);
                    g.FillPath(brush, path);
                }

                string text = minutes > 999 ? "999" : minutes.ToString();
                float fontSize = text.Length >= 3 ? 12.5f : 17.5f;
                using var font = new System.Drawing.Font("Segoe UI", fontSize, FontStyle.Bold, GraphicsUnit.Pixel);
                using var sf = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                };
                g.DrawString(text, font, Brushes.White, new RectangleF(0, 1.5f, size, size), sf);
            }

            IntPtr handle = bmp.GetHicon();
            return (Icon.FromHandle(handle), handle);
        }
        finally
        {
            bmp.Dispose();
        }
    }

    /// <summary>弹出系统气泡通知（Win10/11 显示为通知中心提醒）。</summary>
    public void ShowBalloon(string title, string body)
    {
        if (_disposed) return;
        try
        {
            _notifyIcon.ShowBalloonTip(6000, title, body, ToolTipIcon.None);
        }
        catch
        {
            // 通知不可用时忽略
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Icon = null;
            _notifyIcon.Dispose();
            _menu.Dispose();
            DisposeDynamicIcon();
            _icon?.Dispose();
        }
        catch
        {
            // 退出阶段忽略释放异常
        }
    }

    private static Icon? LoadTrayIcon()
    {
        try
        {
            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (res?.Stream != null)
                return new Icon(res.Stream, SystemInformation.SmallIconSize);
        }
        catch
        {
            // 回退系统图标
        }
        try
        {
            return (Icon)SystemIcons.Application.Clone();
        }
        catch
        {
            return null;
        }
    }

    /// <summary>深色托盘菜单渲染器。</summary>
    private sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color BgColor = Color.FromArgb(30, 33, 38);
        private static readonly Color BorderColor = Color.FromArgb(62, 67, 77);
        private static readonly Color TextColor = Color.FromArgb(232, 234, 237);
        private static readonly Color TextDisabled = Color.FromArgb(130, 137, 150);
        // 悬停高亮：极淡的白色叠加在深色底上，呈现柔和的中性灰，不抢眼
        private static readonly Color HoverColor = Color.FromArgb(22, 255, 255, 255);
        private static readonly Color SeparatorColor = Color.FromArgb(54, 58, 66);

        public DarkMenuRenderer() : base(new DarkColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using var brush = new SolidBrush(BgColor);
            e.Graphics.FillRectangle(brush, e.AffectedBounds);
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using var pen = new Pen(BorderColor);
            e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return;
            using var brush = new SolidBrush(HoverColor);
            e.Graphics.FillRectangle(brush, new Rectangle(3, 1, e.Item.Width - 6, e.Item.Height - 2));
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using var pen = new Pen(SeparatorColor);
            int y = e.Item.Height / 2;
            e.Graphics.DrawLine(pen, 10, y, e.Item.Width - 10, y);
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? TextColor : TextDisabled;
            base.OnRenderItemText(e);
        }

        private sealed class DarkColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground => BgColor;
            public override Color MenuBorder => BorderColor;
            public override Color MenuItemBorder => Color.Transparent;
            public override Color MenuItemSelected => BgColor;
            public override Color ImageMarginGradientBegin => BgColor;
            public override Color ImageMarginGradientMiddle => BgColor;
            public override Color ImageMarginGradientEnd => BgColor;
            public override Color SeparatorDark => SeparatorColor;
            public override Color SeparatorLight => SeparatorColor;
        }
    }
}
