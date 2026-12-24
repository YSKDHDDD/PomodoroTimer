using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using PomodoroTimer.Models;

namespace PomodoroTimer.Services;

/// <summary>
/// 本地 JSON 持久化：%AppData%\PomodoroTimer\{settings,data}.json。
/// 采用"临时文件 + 原子替换"写入；文件损坏时自动备份并回退默认值。
/// </summary>
public static class SettingsStore
{
    private static readonly object FileLock = new();
    private static readonly UTF8Encoding Utf8NoBom = new(false);

    public static string DataDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PomodoroTimer");

    public static string BackgroundsDir => Path.Combine(DataDir, "backgrounds");
    public static string SoundsDir => Path.Combine(DataDir, "sounds");
    public static string SettingsPath => Path.Combine(DataDir, "settings.json");
    public static string DataPath => Path.Combine(DataDir, "data.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static AppSettings LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath))
                return new AppSettings();
            string json = File.ReadAllText(SettingsPath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
                return new AppSettings();
            var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
            // 兜底校验（反序列化走 setter 已 clamp，这里防御外部手改文件产生的非法值）
            settings.BackgroundDim = Math.Clamp(settings.BackgroundDim, 0, 0.9);
            if (settings.BackgroundImagePath != null && !File.Exists(settings.BackgroundImagePath))
                settings.BackgroundImagePath = null;
            return settings;
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            BackupCorrupt(SettingsPath);
            return new AppSettings();
        }
    }

    public static AppData LoadData()
    {
        try
        {
            if (!File.Exists(DataPath))
                return new AppData();
            string json = File.ReadAllText(DataPath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(json))
                return new AppData();
            var data = JsonSerializer.Deserialize<AppData>(json, JsonOptions) ?? new AppData();
            data.Tasks ??= new();
            data.Records ??= new();
            if (data.SelectedTaskId != null && !ContainsTask(data, data.SelectedTaskId))
                data.SelectedTaskId = null;
            return data;
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            BackupCorrupt(DataPath);
            return new AppData();
        }
    }

    public static void SaveSettings(AppSettings settings)
    {
        try
        {
            WriteAtomic(SettingsPath, JsonSerializer.Serialize(settings, JsonOptions));
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            LogError("保存设置失败", ex);
        }
    }

    public static void SaveData(AppData data)
    {
        try
        {
            WriteAtomic(DataPath, JsonSerializer.Serialize(data, JsonOptions));
        }
        catch (Exception ex) when (IsRecoverable(ex))
        {
            LogError("保存数据失败", ex);
        }
    }

    /// <summary>写一段错误日志到数据目录（不影响主流程）。</summary>
    public static void LogError(string context, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {context}: {ex}\r\n";
            File.AppendAllText(Path.Combine(DataDir, "error.log"), line, Utf8NoBom);
        }
        catch
        {
            // 日志失败不影响业务
        }
    }

    private static bool ContainsTask(AppData data, string id)
    {
        foreach (var t in data.Tasks)
            if (t.Id == id) return true;
        return false;
    }

    private static bool IsRecoverable(Exception ex)
        => ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    private static void WriteAtomic(string path, string content)
    {
        lock (FileLock)
        {
            Directory.CreateDirectory(DataDir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content, Utf8NoBom);
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(tmp, path, null);
                }
                catch (Exception ex) when (ex is IOException or PlatformNotSupportedException or UnauthorizedAccessException)
                {
                    // 个别文件系统不支持 Replace，退回覆盖写入
                    File.Copy(tmp, path, overwrite: true);
                    File.Delete(tmp);
                }
            }
            else
            {
                File.Move(tmp, path);
            }
        }
    }

    private static void BackupCorrupt(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            string backup = $"{path}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
            File.Copy(path, backup, overwrite: true);
        }
        catch
        {
            // 备份失败忽略
        }
    }
}
