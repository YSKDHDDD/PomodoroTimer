using System;
using Microsoft.Win32;

namespace PomodoroTimer.Services;

/// <summary>
/// 开机自启：写入 HKCU\Software\Microsoft\Windows\CurrentVersion\Run，
/// 不写入系统级目录，不需要管理员权限。
/// </summary>
public static class AutoStartService
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "PomodoroTimer";

    private static string Command()
    {
        string? exe = Environment.ProcessPath;
        return string.IsNullOrEmpty(exe) ? string.Empty : $"\"{exe}\"";
    }

    /// <summary>当前登录用户的启动项是否已指向本程序。</summary>
    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: false);
            string? value = key?.GetValue(ValueName) as string;
            string cmd = Command();
            return !string.IsNullOrEmpty(cmd) && string.Equals(value, cmd, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>开启 / 取消开机自启。失败时抛出异常，由调用方提示。</summary>
    public static void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKeyPath, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKeyPath);
        if (enabled)
        {
            string cmd = Command();
            if (string.IsNullOrEmpty(cmd)) throw new InvalidOperationException("无法确定当前程序路径");
            key.SetValue(ValueName, cmd, RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
