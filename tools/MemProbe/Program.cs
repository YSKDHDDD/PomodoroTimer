using System;
using System.Windows;
using System.Windows.Controls;

namespace MemProbe;

/// <summary>开发辅助：最小 WPF + WinForms 托盘，用于测量 WinForms 依赖的内存成本。</summary>
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var app = new Application();
        var ni = new System.Windows.Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = "MemProbe",
            Visible = true,
            ContextMenuStrip = new System.Windows.Forms.ContextMenuStrip()
        };
        ni.ContextMenuStrip.Items.Add("开始计时");
        ni.ContextMenuStrip.Items.Add("显示主窗口");

        var window = new Window
        {
            Title = "MemProbe",
            Width = 420,
            Height = 640,
            Content = new Border { Background = System.Windows.Media.Brushes.Black }
        };
        app.Run(window);
    }
}
