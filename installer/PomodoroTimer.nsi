Unicode true

; 轻量级番茄钟 · PomodoroTimer 安装脚本（NSIS 3 / Modern UI 2）
; 安装到当前用户目录，无需管理员权限；默认捆绑免运行时单文件版本。
; 构建：先发布 dist-standalone\PomodoroTimer.exe，再执行 makensis installer\PomodoroTimer.nsi

!include "MUI2.nsh"
!include "LogicLib.nsh"

!define APP_NAME "PomodoroTimer"
!define APP_DISPLAY_NAME "番茄钟"
!define APP_VERSION "1.2.0"
!define APP_PUBLISHER "YSKDHDDD"
!define APP_URL "https://github.com/YSKDHDDD/PomodoroTimer"
!define APP_EXE "PomodoroTimer.exe"
!define UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\PomodoroTimer"
!define ROOT "${__FILEDIR__}\.."

!ifndef APP_SOURCE
  !define APP_SOURCE "${ROOT}\dist-standalone\PomodoroTimer.exe"
!endif

Name "${APP_DISPLAY_NAME} ${APP_VERSION}"
OutFile "${ROOT}\installer\Output\PomodoroTimer-Setup-${APP_VERSION}.exe"
InstallDir "$LOCALAPPDATA\Programs\PomodoroTimer"
InstallDirRegKey HKCU "${UNINST_KEY}" "InstallLocation"
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 32
BrandingText "PomodoroTimer ${APP_VERSION}"

VIProductVersion "1.2.0.0"
VIAddVersionKey /LANG=2052 "ProductName" "番茄钟"
VIAddVersionKey /LANG=2052 "FileDescription" "轻量级番茄钟安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "1.2.0"
VIAddVersionKey /LANG=2052 "ProductVersion" "1.2.0"
VIAddVersionKey /LANG=2052 "CompanyName" "YSKDHDDD"
VIAddVersionKey /LANG=2052 "LegalCopyright" "MIT License"
VIAddVersionKey /LANG=1033 "ProductName" "PomodoroTimer"
VIAddVersionKey /LANG=1033 "FileDescription" "PomodoroTimer Setup"
VIAddVersionKey /LANG=1033 "FileVersion" "1.2.0"
VIAddVersionKey /LANG=1033 "ProductVersion" "1.2.0"
VIAddVersionKey /LANG=1033 "CompanyName" "YSKDHDDD"
VIAddVersionKey /LANG=1033 "LegalCopyright" "MIT License"

!define MUI_ICON "${ROOT}\PomodoroTimer\Assets\app.ico"
!define MUI_UNICON "${ROOT}\PomodoroTimer\Assets\app.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_LINK "GitHub · YSKDHDDD/PomodoroTimer"
!define MUI_FINISHPAGE_LINK_LOCATION "${APP_URL}"

!define MUI_LANGDLL_REGISTRY_ROOT "HKCU"
!define MUI_LANGDLL_REGISTRY_KEY "${UNINST_KEY}"
!define MUI_LANGDLL_REGISTRY_VALUENAME "Installer Language"

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES

!insertmacro MUI_LANGUAGE "SimpChinese"
!insertmacro MUI_LANGUAGE "English"

LangString ShortcutName ${LANG_SIMPCHINESE} "番茄钟"
LangString ShortcutName ${LANG_ENGLISH} "PomodoroTimer"
LangString UninstallShortcutName ${LANG_SIMPCHINESE} "卸载番茄钟"
LangString UninstallShortcutName ${LANG_ENGLISH} "Uninstall PomodoroTimer"
LangString AppComment ${LANG_SIMPCHINESE} "轻量级桌面番茄钟"
LangString AppComment ${LANG_ENGLISH} "Lightweight desktop Pomodoro timer"

LangString SecApp ${LANG_SIMPCHINESE} "番茄钟（必需）"
LangString SecApp ${LANG_ENGLISH} "PomodoroTimer (required)"
LangString SecDesktop ${LANG_SIMPCHINESE} "创建桌面快捷方式"
LangString SecDesktop ${LANG_ENGLISH} "Desktop shortcut"

LangString DescApp ${LANG_SIMPCHINESE} "安装番茄钟主程序与卸载程序，并创建开始菜单快捷方式。"
LangString DescApp ${LANG_ENGLISH} "Installs PomodoroTimer and the uninstaller, and creates Start Menu shortcuts."
LangString DescDesktop ${LANG_SIMPCHINESE} "在桌面创建快捷方式，方便随时启动。"
LangString DescDesktop ${LANG_ENGLISH} "Creates a shortcut on your Desktop for quick access."

LangString AppRunningPrompt ${LANG_SIMPCHINESE} "检测到番茄钟正在运行。$\r$\n点击“确定”将关闭它并继续安装，点击“取消”退出安装。"
LangString AppRunningPrompt ${LANG_ENGLISH} "PomodoroTimer is currently running.$\r$\nClick OK to close it and continue, or Cancel to exit the setup."
LangString RemoveDataPrompt ${LANG_SIMPCHINESE} "是否同时删除本机保存的设置、任务与专注记录？$\r$\n$\r$\n选择“否”将保留这些数据，方便以后重新安装时继续使用。"
LangString RemoveDataPrompt ${LANG_ENGLISH} "Also delete local settings, tasks, and focus records?$\r$\n$\r$\nChoose No to keep them for future installations."

Function .onInit
  SetShellVarContext current

  nsExec::ExecToStack 'cmd.exe /C tasklist /FI "IMAGENAME eq ${APP_EXE}" /NH'
  Pop $0
  Pop $1
  StrCpy $2 $0 17
  ${If} $2 == "${APP_EXE}"
    MessageBox MB_OKCANCEL|MB_ICONEXCLAMATION "$(AppRunningPrompt)" /SD IDCANCEL IDOK +2
    Abort
    nsExec::Exec 'taskkill /IM ${APP_EXE} /F'
    Sleep 600
  ${EndIf}

  !insertmacro MUI_LANGDLL_DISPLAY
FunctionEnd

Section "$(SecApp)" SecApp
  SectionIn RO
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "/oname=${APP_EXE}" "${APP_SOURCE}"
  WriteUninstaller "$INSTDIR\uninstall.exe"

  CreateDirectory "$SMPROGRAMS\PomodoroTimer"
  CreateShortcut "$SMPROGRAMS\PomodoroTimer\$(ShortcutName).lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "$(AppComment)"
  CreateShortcut "$SMPROGRAMS\PomodoroTimer\$(UninstallShortcutName).lnk" "$INSTDIR\uninstall.exe" "" "$INSTDIR\uninstall.exe" 0

  WriteRegStr HKCU "${UNINST_KEY}" "DisplayName" "番茄钟 · PomodoroTimer"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayVersion" "${APP_VERSION}"
  WriteRegStr HKCU "${UNINST_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKCU "${UNINST_KEY}" "URLInfoAbout" "${APP_URL}"
  WriteRegStr HKCU "${UNINST_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKCU "${UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINST_KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegStr HKCU "${UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "NoRepair" 1
  WriteRegDWORD HKCU "${UNINST_KEY}" "EstimatedSize" 68400
SectionEnd

Section "$(SecDesktop)" SecDesktop
  CreateShortcut "$DESKTOP\$(ShortcutName).lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "$(AppComment)"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecApp} "$(DescApp)"
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "$(DescDesktop)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function un.onInit
  SetShellVarContext current
  !insertmacro MUI_UNGETLANGUAGE
FunctionEnd

Section "Uninstall"
  Delete "$DESKTOP\$(ShortcutName).lnk"
  Delete "$SMPROGRAMS\PomodoroTimer\*.lnk"
  RMDir "$SMPROGRAMS\PomodoroTimer"
  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINST_KEY}"

  MessageBox MB_YESNO|MB_ICONQUESTION|MB_DEFBUTTON2 "$(RemoveDataPrompt)" /SD IDNO IDNO keepData
  RMDir /r "$APPDATA\PomodoroTimer"
  keepData:
SectionEnd
