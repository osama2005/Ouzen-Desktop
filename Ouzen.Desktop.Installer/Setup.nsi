Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
!include "LogicLib.nsh"
!ifndef PAYLOAD
!error "Pass the absolute PAYLOAD directory"
!endif
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\OuzenDesktop"
!define APPNAME "Ouzen Desktop"
Name "Ouzen Desktop 1.13.0"
OutFile "${OUTPUT}"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\OuzenDesktop"
SetCompressor /SOLID lzma
SetCompressorDictSize 8
ShowInstDetails show
ShowUninstDetails show
ManifestDPIAware true
VIProductVersion "1.13.0.0"
VIAddVersionKey /LANG=1033 "ProductName" "Ouzen Desktop"
VIAddVersionKey /LANG=1033 "ProductVersion" "1.13.0"
VIAddVersionKey /LANG=1033 "FileDescription" "Ouzen Desktop per-user setup"
VIAddVersionKey /LANG=1033 "FileVersion" "1.13.0.0"
VIAddVersionKey /LANG=1033 "LegalCopyright" "Ouzen Desktop"
!define MUI_ICON "..\Assets\Ouzen.ico"
!define MUI_UNICON "..\Assets\Ouzen.ico"
!define MUI_ABORTWARNING
!define MUI_FINISHPAGE_RUN "$INSTDIR\OuzenDesktop.exe"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!insertmacro MUI_PAGE_WELCOME
!define MUI_DIRECTORYPAGE_TEXT_TOP "$(NotEmpty)"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Arabic"
LangString CloseFirst ${LANG_ENGLISH} "Exit Ouzen Desktop from the system tray, then try again."
LangString CloseFirst ${LANG_ARABIC} "أغلق Ouzen Desktop من قائمة الأيقونة بجوار الساعة ثم أعد المحاولة."
LangString Unsupported ${LANG_ENGLISH} "Windows 10 22H2 or Windows 11, x64, is required."
LangString Unsupported ${LANG_ARABIC} "يتطلب البرنامج ويندوز 10 إصدار 22H2 أو ويندوز 11 بمعمارية x64."
LangString Incomplete ${LANG_ENGLISH} "Ouzen Desktop could not install all required files. Check disk space and try again."
LangString Incomplete ${LANG_ARABIC} "تعذّر تثبيت ملفات البرنامج كاملة. تحقق من المساحة ثم أعد المحاولة."
LangString NotEmpty ${LANG_ENGLISH} "Select an empty folder or your existing Ouzen Desktop installation."
LangString NotEmpty ${LANG_ARABIC} "اختر مجلدًا فارغًا أو مجلد تثبيت أوزن السابق."
Function .onVerifyInstDir
  ${If} ${FileExists} "$INSTDIR\OuzenDesktop.exe"
  ${AndIf} ${FileExists} "$INSTDIR\Ouzen.Desktop.Core.exe"
  ${AndIf} ${FileExists} "$INSTDIR\Uninstall.exe"
    Return
  ${EndIf}
  FindFirst $0 $1 "$INSTDIR\*.*"
  ${DoWhile} $1 != ""
    ${If} $1 != "."
    ${AndIf} $1 != ".."
      FindClose $0
      Abort
    ${EndIf}
    FindNext $0 $1
  ${Loop}
  FindClose $0
FunctionEnd
!macro CheckRunning
  FindWindow $1 "Ouzen.Desktop.Engine"
  FindWindow $2 "" "Ouzen Desktop"
  FindWindow $3 "Ouzen.Desktop.Quick"
  FindWindow $4 "OuzenDesktop.OrganizerEngine.Control"
  ${If} $1 != 0
  ${OrIf} $2 != 0
  ${OrIf} $3 != 0
  ${OrIf} $4 != 0
    MessageBox MB_ICONEXCLAMATION|MB_OK "$(CloseFirst)" /SD IDOK
    Abort
  ${EndIf}
!macroend
Function .onInit
 SetShellVarContext current
 SetRegView 64
 ${IfNot} ${Silent}
   !insertmacro MUI_LANGDLL_DISPLAY
   ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
   ${If} $0 != ""
   ${AndIf} ${FileExists} "$0\OuzenDesktop.exe"
      StrCpy $INSTDIR "$0"
   ${EndIf}
 ${EndIf}
 ReadRegStr $0 HKLM "SOFTWARE\Microsoft\Windows NT\CurrentVersion" "CurrentBuildNumber"
 ${IfNot} ${RunningX64}
 ${OrIf} $0 < 19045
  MessageBox MB_ICONSTOP|MB_OK "$(Unsupported)" /SD IDOK
  Abort
 ${EndIf}
 !insertmacro CheckRunning
FunctionEnd
Function un.onInit
 SetShellVarContext current
 SetRegView 64
 !insertmacro CheckRunning
FunctionEnd
Section "Ouzen Desktop"
 SetOutPath "$INSTDIR"
 ClearErrors
 File /r "${PAYLOAD}\*"
 IfErrors Failed
 IfFileExists "$INSTDIR\OuzenDesktop.exe" 0 Failed
 IfFileExists "$INSTDIR\Ouzen.Desktop.Core.exe" 0 Failed
 IfFileExists "$INSTDIR\Ouzen.Desktop.UI.exe" 0 Failed
 IfFileExists "$INSTDIR\Ouzen.Desktop.UI.dll" 0 Failed
 IfFileExists "$INSTDIR\coreclr.dll" 0 Failed
 IfFileExists "$INSTDIR\Microsoft.WindowsAppRuntime.dll" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\pecofence.exe" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\pecofence-cli.exe" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\pecofence-watchdog.exe" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\pecofence-shell.exe" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\WebView2Loader.dll" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\LICENSE" 0 Failed
 IfFileExists "$INSTDIR\OrganizerEngine\NOTICE" 0 Failed
 WriteUninstaller "$INSTDIR\Uninstall.exe"
 CreateShortCut "$SMPROGRAMS\Ouzen Desktop.lnk" "$INSTDIR\OuzenDesktop.exe" "" "$INSTDIR\Assets\Ouzen.ico"
 CreateShortCut "$SMPROGRAMS\Ouzen Desktop - Quick.lnk" "$INSTDIR\OuzenDesktop.exe" "--quick" "$INSTDIR\Assets\Ouzen.ico"
 CreateShortCut "$SMPROGRAMS\Ouzen Desktop - Full.lnk" "$INSTDIR\OuzenDesktop.exe" "--full" "$INSTDIR\Assets\Ouzen.ico"
 CreateShortCut "$SMPROGRAMS\Ouzen Desktop - Safe mode.lnk" "$INSTDIR\Ouzen.Desktop.Core.exe" "--safe" "$INSTDIR\Assets\Ouzen.ico"
 CreateShortCut "$DESKTOP\Ouzen Desktop.lnk" "$INSTDIR\OuzenDesktop.exe" "" "$INSTDIR\Assets\Ouzen.ico"
 WriteRegStr HKCU "${KEY}" "DisplayName" "Ouzen Desktop"
 WriteRegStr HKCU "${KEY}" "DisplayVersion" "1.13.0"
 WriteRegStr HKCU "${KEY}" "Publisher" "Ouzen Desktop"
 WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\Assets\Ouzen.ico"
 WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
 WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
 WriteRegDWORD HKCU "${KEY}" "NoModify" 1
 WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
 Goto Done
 Failed:
  MessageBox MB_ICONSTOP|MB_OK "$(Incomplete)" /SD IDOK
  SetErrorLevel 2
  Abort
 Done:
SectionEnd
Section "Uninstall"
 ; The v1.2+ command is the exact quoted core path. Do not remove another
 ; installation's or otherwise replaced startup value.
 ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "OuzenDesktop"
 ${If} $0 == '"$INSTDIR\Ouzen.Desktop.Core.exe" --startup'
   DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "OuzenDesktop"
 ${EndIf}
 DeleteRegKey HKCU "${KEY}"
 Delete "$SMPROGRAMS\Ouzen Desktop.lnk"
 Delete "$SMPROGRAMS\Ouzen Desktop - Quick.lnk"
 Delete "$SMPROGRAMS\Ouzen Desktop - Full.lnk"
 Delete "$SMPROGRAMS\Ouzen Desktop - Safe mode.lnk"
 Delete "$DESKTOP\Ouzen Desktop.lnk"
 !include "${DELETES}"
 Delete "$INSTDIR\Uninstall.exe"
 RMDir "$INSTDIR"
SectionEnd
