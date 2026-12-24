using System;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using PomodoroTimer.Services;

namespace PomodoroTimer;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private EventWaitHandle? _wakeEvent;
    private MainWindow? _mainWindow;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 单实例：已有实例在运行时，唤醒它的窗口后退出
        _instanceMutex = new Mutex(initiallyOwned: true, @"Local\PomodoroTimer.SingleInstance", out bool createdNew);
        if (!createdNew)
        {
            try
            {
                using var wake = EventWaitHandle.OpenExisting(@"Local\PomodoroTimer.Wakeup");
                wake.Set();
            }
            catch
            {
                // 已有实例可能正处于退出过程，忽略
            }
            Shutdown();
            return;
        }

        try
        {
            _wakeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\PomodoroTimer.Wakeup");
            ThreadPool.RegisterWaitForSingleObject(_wakeEvent,
                (_, _) => Dispatcher.BeginInvoke(new Action(() => _mainWindow?.ShowFromTray())),
                null, Timeout.Infinite, executeOnlyOnce: false);
        }
        catch
        {
            // 唤醒事件创建失败不影响主功能
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _mainWindow = new MainWindow();
        MainWindow = _mainWindow;
        _mainWindow.Show();
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // 记录日志后按默认逻辑退出，避免带着不一致的状态继续运行
        SettingsStore.LogError("未处理的界面异常", e.Exception);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { _wakeEvent?.Dispose(); } catch { }
        try { _instanceMutex?.ReleaseMutex(); } catch { }
        try { _instanceMutex?.Dispose(); } catch { }
        base.OnExit(e);
    }
}
