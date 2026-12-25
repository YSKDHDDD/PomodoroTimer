<div align="center">

# 轻量级番茄钟 · PomodoroTimer

**一款为 Windows 打造的原生桌面番茄钟：单文件约 686 KB，无第三方依赖，数据只保存在本机。**

[![Release](https://img.shields.io/github/v/release/YSKDHDDD/PomodoroTimer?label=release&color=orange)](https://github.com/YSKDHDDD/PomodoroTimer/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/YSKDHDDD/PomodoroTimer/total?color=2ea44f)](https://github.com/YSKDHDDD/PomodoroTimer/releases)
[![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6?logo=windows&logoColor=white)](#)
[![.NET](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](#)
[![Size](https://img.shields.io/badge/size-~686%20KB-2ea44f)](#)
[![License](https://img.shields.io/badge/license-MIT-blue)](LICENSE)

[**⬇️ 下载最新版**](https://github.com/YSKDHDDD/PomodoroTimer/releases/latest) · [简体中文](#简体中文) · [English](#english)

<img src="docs/screenshot.png" alt="番茄钟主界面" width="360" />

专注计时 · 任务清单 · 数据统计 · 自定义铃声 · 托盘常驻 · 全局快捷键 · 背景自定义

</div>

---

## 简体中文

### 为什么选择 PomodoroTimer

它不试图成为 All-in-One 任务管理器，只把「专注」这一件事做得安静、可靠、不打扰：

| | PomodoroTimer | 常见 Electron 番茄钟 | 网页版番茄钟 |
| --- | --- | --- | --- |
| 下载体积 | 轻量版约 **686 KB**，另提供免运行时版 | 通常数十至上百 MB | 无需安装 |
| 运行方式 | 原生 WPF，独立窗口 + 系统托盘 | 桌面程序，内置浏览器内核 | 浏览器标签页 |
| 常驻内存 | 实测约 150 MB（含托盘） | 通常更高（多进程） | 占用一个浏览器标签页 |
| 离线与隐私 | 完全离线，数据以 JSON 存在本机 | 视应用而定 | 多数依赖联网或账号 |
| 界面与提醒 | 背景图、遮罩、透明度、自定义铃声、多重结束提醒 | 视应用而定 | 通常较基础 |
| 专注能力 | 任务进度、每日目标、连续天数、趋势图、按任务统计、托盘倒计时图标、可自定义全局热键 | 视应用而定 | 通常较简单 |

### ✨ 功能特性

- **三种计时模式**：专注 / 短休息 / 长休息，开始 / 暂停 / 重置 / 跳过，跳过有二次确认防误触
- **自定义时长**：默认 25 分钟专注、5 分钟短休、15 分钟长休；`−` / `+` 每次 1 分钟微调，另有 `−5` / `+5` 快捷按钮
- **任务清单**：预估番茄数、进度条、上移下移排序、已完成分组折叠、删除可撤销、按任务累计番茄数
- **完成记录与统计**：每日番茄目标与进度、连续专注天数、本周 / 本月汇总、近 7 天或 4 周趋势、按任务统计专注时长、历史记录
- **多重结束提醒**：提示音（音量可调、可试听、支持自定义音频）+ 桌面气泡通知 + 顶部横幅 + 进度环脉冲 + 任务栏闪烁
- **系统托盘常驻**：计时中图标显示剩余分钟数，关闭窗口可最小化到托盘，单实例唤醒
- **快捷键**：全局热键可自定义录制，窗口内快捷键随手可用（兼容中文输入法）
- **个性化**：自定义背景图片与遮罩浓度、窗口不透明度、开机自启、窗口置顶
- **本地可靠存储**：设置、任务、记录全部保存在本机，重启 / 异常退出后自动恢复计时现场

### 🚀 下载与运行

前往 [Releases](https://github.com/YSKDHDDD/PomodoroTimer/releases/latest) 选择适合你的版本：

| 版本 | 文件 | 大小 | 说明 |
| --- | --- | --- | --- |
| 安装版（推荐） | `PomodoroTimer-Setup-1.2.0.exe` | 约 61 MB | 双击安装，自动创建开始菜单与桌面快捷方式，无需管理员权限 |
| 轻量版（体积最小） | `PomodoroTimer-v1.2.0-win-x64-lite.exe` | 约 686 KB | 需要 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)（可执行 `winget install Microsoft.DotNet.DesktopRuntime.10` 安装） |
| 免运行时版（绿色） | `PomodoroTimer-v1.2.0-win-x64-standalone.exe` | 约 67 MB | 已内置运行时，双击即用 |

仓库内的 `dist/PomodoroTimer.exe` 与轻量版相同。

安装版会装到 `%LOCALAPPDATA%\Programs\PomodoroTimer`，可在 Windows「设置 → 应用」中卸载；卸载时默认保留设置与专注记录，勾选删除才会清理 `%AppData%\PomodoroTimer`。

**系统要求**：Windows 10 1809+ / Windows 11，x64。首次启动会在 `%AppData%\PomodoroTimer` 下创建设置与数据文件，不写入注册表或其它目录。

<details>
<summary>从源码运行</summary>

需要 [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)。

```powershell
git clone https://github.com/YSKDHDDD/PomodoroTimer.git
cd PomodoroTimer
dotnet run --project PomodoroTimer\PomodoroTimer.csproj
```

</details>

### 📖 使用指南

#### 计时

- 点击主按钮或按 `Space` 开始 / 暂停，圆形进度环同步显示进度
- 左下角圆形按钮为重置，右下角为跳过（直接进入下一阶段）
- 专注结束后：若开启「自动开始休息」，会按长休间隔自动进入短休或长休
- 休息结束后：若开启「自动开始专注」，自动进入下一轮专注
- 计时基于墙上时钟：电脑睡眠 / 休眠后恢复按真实时间结算，到期自动补记完成记录

#### 任务

- 输入任务名后回车（或点 `+`）添加
- 点击任务行设为「当前任务」，之后完成的番茄会记到该任务上
- 点 ✎ 或双击标题可编辑标题与预估番茄数（1–24），右侧显示 `已完成/预估` 与进度条
- 行尾 `↑` `↓` 调整未完成任务顺序
- 点击左侧圆圈标记完成，移入「已完成」分组，点分组标题可展开 / 折叠
- 点击 `✕` 删除后 5 秒内可撤销
- 专注完成后，若当前任务已达预估数或已结束，会自动选中下一个未完成任务

#### 统计

- **今日目标**：显示今日已完成番茄 / 每日目标数与进度条，并统计连续专注天数、本周与本月专注时长
- **概览**：今日专注时长、今日完成任务数、累计番茄与累计专注时长
- **专注趋势**：可在「7 天」与「4 周」两种柱状图之间切换
- **按任务统计**：累计专注时长前 5 项及各任务占比条
- **历史记录**：最近 120 条完成记录（倒序）

#### 设置

| 分组 | 可调项 |
| --- | --- |
| 时长 | 专注 5–120 分钟、短休 1–30 分钟、长休 5–90 分钟（`−` / `+` 每次 1 分钟，`−5` / `+5` 快捷调整）、长休间隔 2–8 个番茄、每日目标 1–24 个番茄 |
| 自动流转 | 自动开始休息、自动开始专注 |
| 提醒 | 提示音、音量与试听、自定义铃声（选择 / 移除）、桌面通知、结束时窗口置前 |
| 外观 | 背景图片、遮罩浓度（0–90%）、窗口不透明度（80–100%） |
| 快捷键 | 全局快捷键开关与录制（需包含 Ctrl / Alt / Win，`Esc` 取消） |
| 系统 | 开机自启、托盘倒计时、关闭到托盘、窗口置顶、全局快捷键开关 |

- 所有修改**立即生效并自动保存**
- 「重置全部数据」清空任务、记录并恢复默认设置；「打开数据目录」直接查看本地文件

#### 系统托盘

- 关闭窗口默认隐藏到托盘继续计时（首次会气泡提示）
- 左键单击托盘图标显示主窗口；右键可查看状态、开始 / 暂停、重置、跳过、退出
- 退出请使用托盘菜单「退出」，或在设置中关闭「关闭窗口时最小化到托盘」后再关闭窗口
- 程序为单实例，再次启动会唤醒已运行的窗口

### ⌨️ 快捷键

| 范围 | 快捷键 | 作用 |
| --- | --- | --- |
| 全局 | `Ctrl+Alt+Space` | 开始 / 暂停 |
| 全局 | `Ctrl+Alt+R` | 重置当前计时 |
| 全局 | `Ctrl+Alt+S` | 跳过当前阶段 |
| 全局 | `Ctrl+Alt+O` | 显示 / 隐藏主窗口 |
| 窗口内 | `Space` | 开始 / 暂停 |
| 窗口内 | `R` | 重置 |
| 窗口内 | `S` | 跳过 |
| 窗口内 | `1` / `2` / `3` | 专注 / 短休息 / 长休息 |
| 窗口内 | `Esc` | 收起窗口（隐藏到托盘） |

> - 全局快捷键可在「设置 → 快捷键」点击按钮后重新录制
> - 在输入框输入文字时，窗口内快捷键不触发；中文输入法激活时同样正常

### 💾 数据与隐私

所有数据仅保存在本机 `%AppData%\PomodoroTimer\`：

| 文件 | 内容 |
| --- | --- |
| `settings.json` | 设置、窗口位置、背景图路径 |
| `data.json` | 任务、完成记录、当前选中任务、计时快照 |
| `backgrounds\` | 通过设置选择的背景图片副本 |
| `sounds\` | 通过设置选择的自定义铃声副本，未设置时使用内置合成提示音 |
| `error.log` | 未处理异常记录（正常为空） |

- 写入采用「临时文件 + 替换」的原子方式；文件损坏时自动备份为 `*.corrupt-时间戳` 并回退默认值
- 开机自启写入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PomodoroTimer`，无需管理员权限
- 不联网、不收集任何数据

### 🛠️ 构建与发布

需要 .NET 10 SDK（Windows）。

```powershell
# 调试构建
dotnet build PomodoroTimer\PomodoroTimer.csproj -c Debug

# 轻量版单文件（约 686 KB，依赖本机 .NET 10 Desktop Runtime）
dotnet publish PomodoroTimer\PomodoroTimer.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# 免运行时单文件（约 67 MB，内嵌运行时并压缩）
dotnet publish PomodoroTimer\PomodoroTimer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist-standalone

# 安装包（约 61 MB，需要 NSIS 3；先执行上一条生成 dist-standalone\PomodoroTimer.exe）
makensis installer\PomodoroTimer.nsi
```

安装包脚本为 `installer\PomodoroTimer.nsi`（Modern UI 2，简体中文 / English 双语界面），输出 `installer\Output\PomodoroTimer-Setup-1.2.0.exe`。

### 🪶 轻量化设计

- 原生 WPF，无 WebView、无 Electron、无第三方库
- 单文件发布，仅保留中文语言资源；开启 `TieredPGO`
- 不使用位图阴影滤镜（`DropShadowEffect`），改用三层低透明度圆角描边模拟阴影，节省约 60 MB 内存
- 默认不常驻动画；进度环通过 `OnRender` 轻量绘制
- 提示音由程序实时合成 WAV，不携带音频资源
- 实测常驻内存约 150 MB（含系统托盘）

### 📁 项目结构

```
番茄钟/
├─ dist/PomodoroTimer.exe        # 轻量版发布产物（单文件）
├─ docs/screenshot.png           # 界面预览
├─ installer/PomodoroTimer.nsi   # NSIS 安装包脚本（输出在 installer/Output，不提交）
├─ PomodoroTimer/                # 源码
│  ├─ App.xaml(.cs)              # 应用入口、单实例、全局异常处理
│  ├─ MainWindow.xaml(.cs)       # 主窗口界面与交互逻辑
│  ├─ Models/                    # 设置、任务、记录、计时快照
│  ├─ Services/                  # 计时引擎、存储、声音、托盘、全局热键、开机自启
│  ├─ Controls/ProgressRing.cs   # 圆形进度环
│  ├─ Helpers/                   # 配色、统计计算、任务栏闪烁、绑定基类
│  ├─ Themes/Styles.xaml         # 全部控件样式
│  └─ Assets/app.ico             # 应用图标
└─ tools/                        # 开发辅助工具（截图、输入模拟、内存探测，不随程序发布）
```

### ❓ 常见问题

**双击没反应或提示缺少运行时？**
轻量版需要安装 [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) x64 版；也可以直接下载 Releases 中的免运行时版。

**全局快捷键无效？**
可能被其它程序占用，打开「设置 → 快捷键」会看到提示，重新录制一组即可；窗口内快捷键和托盘菜单不受影响。

**计时结束没有声音？**
检查设置中提示音是否开启、音量是否过低，以及系统默认输出设备是否可用。

**收不到桌面通知？**
通知通过系统托盘气泡弹出，系统「专注助手 / 勿扰模式」可能会拦截。

**关闭窗口后程序去哪了？**
默认最小化到系统托盘继续计时，点击托盘图标恢复；在托盘右键菜单选择「退出」才会真正退出。

**电脑睡眠期间计时会停吗？**
不会。恢复后按真实时间结算，若已到期会自动补记一条完成记录。

### 📝 更新日志

#### v1.2.0

- 时长调整：`−` / `+` 改为每次增减 1 分钟，并保留 `−5` / `+5` 快捷按钮
- 统计升级：每日番茄目标与进度、连续专注天数、本周 / 本月汇总、7 天 / 4 周趋势切换、按任务统计
- 自定义铃声：设置中可选择本地音频作为结束提示音，也可移除恢复内置提示音

#### v1.1.0

- 任务：编辑标题与预估番茄数、进度条、上移 / 下移、已完成分组折叠、删除撤销
- 提醒：提示音音量与试听、完成横幅 + 进度环脉冲 + 任务栏闪烁、跳过二次确认
- 计时：专注完成后自动选中下一个未完成任务；休息状态显示「可按 S 跳过」
- 系统：开机自启、托盘图标剩余分钟倒计时、窗口不透明度、全局快捷键自定义

#### v1.0.0

- 初版：三种模式计时、任务清单、完成记录与统计、声音与通知、系统托盘、全局快捷键、背景自定义、本地持久化与快照恢复

---

## English

### Why PomodoroTimer

A focused Windows timer that stays out of your way — tiny, native, offline, and local-first.

| | PomodoroTimer | Typical Electron timers | Web-based timers |
| --- | --- | --- | --- |
| Download size | **~686 KB** lite build (a standalone build is also provided) | Usually tens to 100+ MB | Nothing to install |
| Runtime | Native WPF window + system tray | Desktop app bundling a browser engine | A browser tab |
| Idle memory | ~150 MB measured, including tray | Usually higher (multi-process) | Occupies a browser tab |
| Offline & privacy | Fully offline; JSON data stays on your PC | Depends on the app | Often requires network or an account |
| Look & alerts | Background image, dim, opacity, custom ringtone, multiple completion alerts | Depends on the app | Usually basic |
| Focus tools | Task progress, daily goal, streaks, trend chart, per-task stats, live tray countdown icon, customizable global hotkeys | Depends on the app | Usually simple |

### Features

- **Three timer modes**: Focus / Short Break / Long Break with start, pause, reset, and skip (with confirmation to prevent misclicks)
- **Flexible durations**: Defaults to 25 / 5 / 15 minutes; adjust in 1-minute steps with `−` / `+`, plus `−5` / `+5` quick buttons
- **Task list**: Estimated pomodoros, progress bar, move up/down, collapsible completed group, undoable delete, per-task pomodoro count
- **Records & statistics**: Daily goal progress, focus streak, weekly and monthly totals, 7-day / 4-week trend chart, per-task focus time, recent history
- **Multiple completion alerts**: Adjustable sound with preview and custom audio + tray notification + top banner + progress ring pulse + taskbar flash
- **System tray**: Live remaining-minutes icon while running, minimize to tray on close, single-instance wake-up
- **Shortcuts**: Record your own global hotkeys; in-window shortcuts work with Chinese IME as well
- **Personalization**: Background image and dim level, window opacity, launch at startup, always on top
- **Reliable local storage**: Settings, tasks, and records are stored on your machine; the timer session is restored after restart or an unexpected exit

### Download & Run

Pick a build from [Releases](https://github.com/YSKDHDDD/PomodoroTimer/releases/latest):

| Build | File | Size | Notes |
| --- | --- | --- | --- |
| Installer (recommended) | `PomodoroTimer-Setup-1.2.0.exe` | ~61 MB | Double-click to install; creates Start Menu and Desktop shortcuts; no admin rights required |
| Lite (smallest) | `PomodoroTimer-v1.2.0-win-x64-lite.exe` | ~686 KB | Requires [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.DesktopRuntime.10`) |
| Standalone (portable) | `PomodoroTimer-v1.2.0-win-x64-standalone.exe` | ~67 MB | Runtime bundled; just double-click |

`dist/PomodoroTimer.exe` in this repository is identical to the Lite build.

The installer places the app in `%LOCALAPPDATA%\Programs\PomodoroTimer` and can be uninstalled from Windows Settings → Apps. Uninstalling keeps your settings and records by default; choose Yes in the uninstall prompt to remove `%AppData%\PomodoroTimer` as well.

**Requirements**: Windows 10 1809+ / Windows 11, x64. On first launch, settings and data are created under `%AppData%\PomodoroTimer`; nothing is written to the registry or elsewhere.

<details>
<summary>Run from source</summary>

Requires [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```powershell
git clone https://github.com/YSKDHDDD/PomodoroTimer.git
cd PomodoroTimer
dotnet run --project PomodoroTimer\PomodoroTimer.csproj
```

</details>

### Usage

#### Timer

- Click the main button or press `Space` to start / pause; the progress ring follows along
- Bottom-left button resets; bottom-right button skips to the next phase
- After focus: auto-start break (short or long based on the interval) when enabled
- After a break: auto-start the next focus session when enabled
- Wall-clock based: after sleep or hibernation, elapsed time is reconciled and a due session is recorded silently

#### Tasks

- Type a task name and press Enter (or click `+`)
- Click a task row to make it the current task; finished pomodoros are credited to it
- Click ✎ or double-click the title to edit the title and estimate (1–24); `done/estimate` and a progress bar are shown on the right
- Use `↑` `↓` to reorder open tasks
- Click the circle to mark a task done; completed tasks move into a collapsible "Completed" group
- Deleted tasks can be undone within 5 seconds
- After a focus session, the next open task is selected automatically if the current one is finished or has reached its estimate

#### Statistics

- **Today**: Completed pomodoros vs. daily goal with a progress bar, focus streak, weekly and monthly focus time
- **Overview**: Today's focus time, tasks completed today, all-time pomodoros and focus time
- **Trend**: Switch between 7-day and 4-week bar charts
- **By task**: Top 5 tasks by focus time with share bars
- **History**: The latest 120 completed sessions, newest first

#### Settings

| Group | Options |
| --- | --- |
| Durations | Focus 5–120 min, short break 1–30 min, long break 5–90 min (`−` / `+` by 1 min, `−5` / `+5` quick buttons), long break interval 2–8 pomodoros, daily goal 1–24 pomodoros |
| Auto flow | Auto-start breaks, auto-start focus |
| Alerts | Sound, volume and preview, custom ringtone (choose / remove), desktop notification, bring window to front on finish |
| Appearance | Background image, dim level (0–90%), window opacity (80–100%) |
| Shortcuts | Global hotkey toggle and recorder (must include Ctrl / Alt / Win; `Esc` cancels) |
| System | Launch at startup, tray countdown icon, close to tray, always on top, global hotkey toggle |

- Every change takes effect **immediately** and is saved automatically
- "Reset all data" clears tasks and records and restores defaults; "Open data folder" opens the local files

#### System tray

- Closing the window hides it to the tray by default (a balloon tip explains this the first time)
- Left-click the tray icon to show the window; right-click for status, start / pause, reset, skip, exit
- To quit, use **Exit** in the tray menu, or turn off "Minimize to tray on close" in Settings first
- Single instance: launching again wakes the existing window

### Shortcuts

| Scope | Shortcut | Action |
| --- | --- | --- |
| Global | `Ctrl+Alt+Space` | Start / pause |
| Global | `Ctrl+Alt+R` | Reset current timer |
| Global | `Ctrl+Alt+S` | Skip current phase |
| Global | `Ctrl+Alt+O` | Show / hide the main window |
| In window | `Space` | Start / pause |
| In window | `R` | Reset |
| In window | `S` | Skip |
| In window | `1` / `2` / `3` | Focus / Short Break / Long Break |
| In window | `Esc` | Hide the window to tray |

> - Global hotkeys can be re-recorded under Settings → Shortcuts
> - In-window shortcuts are ignored while typing in a text box, and work with Chinese IME enabled

### Data & Privacy

Everything stays in `%AppData%\PomodoroTimer\` on your PC:

| File | Contents |
| --- | --- |
| `settings.json` | Settings, window position, background image path |
| `data.json` | Tasks, session records, selected task, timer snapshot |
| `backgrounds\` | Copies of background images chosen in Settings |
| `sounds\` | Copies of custom ringtones; a built-in synthesized tone is used by default |
| `error.log` | Unhandled exception log (empty in normal use) |

- Writes are atomic (temp file + replace); corrupt files are backed up as `*.corrupt-<timestamp>` and defaults are restored
- Launch at startup is written to `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PomodoroTimer`, no admin rights required
- No network access, no telemetry

### Build

Requires the .NET 10 SDK on Windows.

```powershell
# Debug build
dotnet build PomodoroTimer\PomodoroTimer.csproj -c Debug

# Lite single file (~686 KB, needs .NET 10 Desktop Runtime)
dotnet publish PomodoroTimer\PomodoroTimer.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -o dist

# Standalone single file (~67 MB, runtime bundled and compressed)
dotnet publish PomodoroTimer\PomodoroTimer.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=none -p:DebugSymbols=false -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist-standalone

# Installer (~61 MB, requires NSIS 3 and the standalone build above)
makensis installer\PomodoroTimer.nsi
```

The installer script is `installer\PomodoroTimer.nsi` (Modern UI 2, Simplified Chinese / English UI) and outputs `installer\Output\PomodoroTimer-Setup-1.2.0.exe`.

### Lightweight by Design

- Native WPF: no WebView, no Electron, no third-party libraries
- Single-file publish with only Chinese satellite resources; `TieredPGO` enabled
- No bitmap shadow effects (`DropShadowEffect`); three layers of low-opacity rounded borders emulate the shadow and save roughly 60 MB of memory
- No idle animation; the progress ring is drawn with a lightweight `OnRender`
- Notification sounds are synthesized as WAV at runtime, so no audio assets are shipped
- Measured idle memory: about 150 MB including the tray icon

### FAQ

**Nothing happens on double-click, or it says the runtime is missing.**
The Lite build needs the [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0) (x64). Alternatively, download the Standalone build from Releases.

**Global hotkeys do not work.**
Another app may have claimed the combination. Open Settings → Shortcuts to see a warning and record a new one; in-window shortcuts and the tray menu are unaffected.

**No sound when a session finishes.**
Check that sound is enabled in Settings, the volume is not too low, and the default audio output device is available.

**No desktop notification.**
Notifications appear as tray balloons, which may be blocked by Focus Assist / Do Not Disturb.

**Where did the app go after closing the window?**
It minimizes to the system tray and keeps running. Click the tray icon to restore it, or choose Exit from the tray menu to quit.

**Does the timer stop while the PC sleeps?**
No. Elapsed time is reconciled after wake-up, and an overdue session is recorded automatically.

### Changelog

#### v1.2.0

- Duration controls: `−` / `+` now step by 1 minute, while the `−5` / `+5` quick buttons remain
- Upgraded statistics: daily goal and progress, focus streak, weekly / monthly totals, 7-day / 4-week trend toggle, per-task stats
- Custom ringtone: choose a local audio file as the completion sound, or remove it to restore the built-in tone

#### v1.1.0

- Tasks: edit title and estimate, progress bar, move up / down, collapsible completed group, undo delete
- Alerts: sound volume and preview, completion banner + ring pulse + taskbar flash, skip confirmation
- Timer: auto-select the next open task after focus; break hint "press S to skip"
- System: launch at startup, live tray countdown icon, window opacity, customizable global hotkeys

#### v1.0.0

- Initial release: three timer modes, task list, session records and statistics, sound and notifications, system tray, global hotkeys, custom background, local persistence and snapshot restore

---

## 📄 License

[MIT License](LICENSE) © 2026 YSKDHDDD. Free to use, modify, and distribute; please keep the copyright notice and license text.
