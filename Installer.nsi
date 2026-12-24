Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID zlib
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!define APP "Хронос"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\Chronos.ClockWidget.User"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
Name "Хронос"
Caption "Установка «Хронос»"
OutFile "Chronos-Setup.exe"
InstallDir "$LOCALAPPDATA\Chronos"
BrandingText "Хронос  4.2.1"
ShowInstDetails nevershow
ShowUninstDetails nevershow
VIProductVersion "4.2.1.0"
VIAddVersionKey /LANG=1049 "ProductName" "Хронос"
VIAddVersionKey /LANG=1049 "FileDescription" "Установка «Хронос»"
VIAddVersionKey /LANG=1049 "FileVersion" "4.2.1.0"
VIAddVersionKey /LANG=1049 "ProductVersion" "4.2.1"
VIAddVersionKey /LANG=1049 "LegalCopyright" "Хронос"
!define MUI_ICON "clock.ico"
!define MUI_UNICON "clock.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "setup.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP_STRETCH FitControl
!define MUI_WELCOMEPAGE_TITLE "Хронос"
!define MUI_WELCOMEPAGE_TEXT "Время в разных городах на панели задач или рабочем столе.$\r$\n$\r$\nДобавьте до четырёх часовых поясов и дайте им свои названия.$\r$\n$\r$\nПриложение установится для вашей учётной записи. Открыть его можно будет через меню «Пуск»."

!define MUI_WELCOMEPAGE_BUTTON "Установить"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "Часы установлены"
!define MUI_FINISHPAGE_TEXT "Щёлкните по часам правой кнопкой мыши и выберите «Часовые пояса и подписи…».$\r$\n$\r$\nВ этом же меню можно перенести часы на рабочий стол или включить автозапуск."
!define MUI_FINISHPAGE_RUN "$INSTDIR\Chronos.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Открыть «Хронос»"

!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

Function .onInit
  SetShellVarContext current
  ${IfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONEXCLAMATION "Для установки нужна Windows 10 или 11." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${If} $0 < 461808
    MessageBox MB_OK|MB_ICONEXCLAMATION "Для работы часов нужен .NET Framework 4.7.2 или новее." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
FunctionEnd

Section "Хронос"
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  SetOverwrite on
  IfFileExists "$INSTDIR\Chronos.exe" 0 install_now
  check_busy:
  ClearErrors
  FileOpen $1 "$INSTDIR\Chronos.exe" a
  IfErrors app_busy
  FileClose $1
  Goto install_now
  app_busy:
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Закройте «Хронос» через меню часов и нажмите «Повторить»." /SD IDCANCEL IDRETRY check_busy
  SetErrorLevel 1
  Abort
  install_now:
  File "Chronos.exe"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Хронос.lnk" "$INSTDIR\Chronos.exe" "" "$INSTDIR\Chronos.exe" 0
  WriteRegStr HKCU "${ARP}" "DisplayName" "Хронос"
  WriteRegStr HKCU "${ARP}" "DisplayVersion" "4.2.1"
  WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${ARP}" "DisplayIcon" "$INSTDIR\Chronos.exe,0"
  WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${ARP}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${ARP}" "NoModify" 1
  WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
  WriteRegDWORD HKCU "${ARP}" "EstimatedSize" 740
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  ReadRegStr $0 HKCU "${ARP}" "InstallLocation"
  StrCmp $0 "$INSTDIR" +2 0
    Abort
  retry_remove:
  ClearErrors
  Delete "$INSTDIR\Chronos.exe"
  IfErrors 0 removed
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "Закройте «Хронос» через меню часов и нажмите «Повторить»." /SD IDCANCEL IDRETRY retry_remove
  SetErrorLevel 1
  Abort
  removed:
  ReadRegStr $0 HKCU "${RUN}" "Chronos.ClockWidget"
  StrCmp $0 '"$INSTDIR\Chronos.exe" /login' 0 +2
    DeleteRegValue HKCU "${RUN}" "Chronos.ClockWidget"
  Delete "$SMPROGRAMS\Хронос.lnk"
  ReadRegStr $1 HKCU "${ARP}" "DesktopLink"
  StrCmp $1 "owned" 0 +2
    Delete "$DESKTOP\Хронос.lnk"
  DeleteRegKey HKCU "${ARP}"
  Delete "$INSTDIR\Uninstall.exe"
  StrCmp $INSTDIR "$LOCALAPPDATA\Chronos" 0 +2
    Delete "$INSTDIR\settings.txt"
  RMDir "$INSTDIR"
SectionEnd
