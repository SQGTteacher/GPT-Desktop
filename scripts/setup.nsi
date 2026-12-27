Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "x64.nsh"
Name "GPT Desktop 0.1.4"
OutFile "GPTDesktop-0.1.4-Setup-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\GPTDesktop"
SetCompressor /SOLID zlib
VIProductVersion "0.1.4.0"
VIAddVersionKey "ProductName" "GPT Desktop"
VIAddVersionKey "FileDescription" "GPT Desktop 安装程序"
VIAddVersionKey "FileVersion" "0.1.4"
VIAddVersionKey "LegalCopyright" ""
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\GPTDesktop"
!define MUI_WELCOMEPAGE_TEXT "将为当前用户安装 GPT Desktop 0.1.4。请先从托盘退出旧版。$\r$\n$\r$\n请确保已安装 Edge。默认在缺失时下载并安装官方 Skyline CLI 3.1.5，需要网络和一次管理员授权。可取消此组件。安装和卸载都会保留浏览器数据和个人设置。"
!define MUI_ICON "GPTDesktop.ico"
!define MUI_UNICON "GPTDesktop.ico"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE ValidateDirectory
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"
Function ValidateDirectory
 IfFileExists "$INSTDIR\*.*" 0 done
 IfFileExists "$INSTDIR\GPTDesktop.exe" 0 occupied
 IfFileExists "$INSTDIR\Uninstall.exe" done occupied
 occupied:
 MessageBox MB_ICONEXCLAMATION "请选择一个空文件夹或已有的 GPT Desktop 安装目录。"
 Abort
 done:
FunctionEnd
Function .onInit
 ${IfNot} ${RunningX64}
  MessageBox MB_OK "需要 64 位 Windows。"
  Abort
 ${EndIf}
FunctionEnd
Section "GPT Desktop"
 SectionIn RO
 SetOutPath "$INSTDIR"
 ClearErrors
 GetTempFileName $1 "$INSTDIR"
 IfErrors 0 writable
 MessageBox MB_ICONSTOP "此目录不可写，请重新运行安装程序并选择当前用户可写的目录。"
 Abort
 writable:
 Delete "$1"
 WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
 File /r "payload\*.*"
 WriteUninstaller "$INSTDIR\Uninstall.exe"
 CreateShortcut "$SMPROGRAMS\GPT Desktop.lnk" "$INSTDIR\GPTDesktop.exe"
 CreateShortcut "$DESKTOP\GPT Desktop.lnk" "$INSTDIR\GPTDesktop.exe"
 WriteRegStr HKCU "${KEY}" "DisplayName" "GPT Desktop"
 WriteRegStr HKCU "${KEY}" "DisplayVersion" "0.1.4"
 WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\GPTDesktop.exe"
 WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
SectionEnd
Section "Skyline CLI 3.1.5（缺失时自动安装）"
 InitPluginsDir
 File /oname=$PLUGINSDIR\install-skyline.ps1 "install-skyline.ps1"
 DetailPrint "正在检查 Skyline CLI，缺失时将下载并校验官方安装包…"
 StrCpy $2 "$PROGRAMFILES64\PowerShell\7\pwsh.exe"
 IfFileExists "$2" run 0
 StrCpy $2 "$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe"
 run:
 nsExec::Exec '"$2" -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File "$PLUGINSDIR\install-skyline.ps1"'
 Pop $0
 StrCmp $0 "0" installed
 StrCmp $0 "2" existing
 MessageBox MB_ICONEXCLAMATION "GPT Desktop 已安装。Skyline CLI 未完成安装（代码 $0）。请在维护页安装或修复。$\r$\n3 旧版或残缺安装，4 下载失败，5 授权取消，6 校验失败，7 安装失败。" /SD IDOK
 Goto done
 existing:
 DetailPrint "已检测到 Skyline CLI，保留现有版本。"
 Goto done
 installed:
 DetailPrint "Skyline CLI 安装成功。请在 GPT Desktop 中登录。"
 done:
SectionEnd
Section "Uninstall"
 ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "GPTDesktop"
 StrCmp $0 '"$INSTDIR\GPTDesktop.exe"' 0 +2
 DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "GPTDesktop"
 Delete "$DESKTOP\GPT Desktop.lnk"
 Delete "$SMPROGRAMS\GPT Desktop.lnk"
 DeleteRegKey HKCU "${KEY}"
 !include "remove.nsh"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
SectionEnd
