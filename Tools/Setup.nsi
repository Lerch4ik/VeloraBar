Unicode true
RequestExecutionLevel user
!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "Win\COM.nsh"
!define VERSION "1.2.11"
VIProductVersion "1.2.11.0"
VIAddVersionKey "ProductName" "VeloraBar"
VIAddVersionKey "FileDescription" "VeloraBar Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "LegalCopyright" "VeloraBar"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\VeloraBar"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"
!define MUI_ICON "..\Source\Assets\VeloraBar.ico"
!define MUI_UNICON "..\Source\Assets\VeloraBar.ico"
Name "VeloraBar"
OutFile "..\dist\VeloraBar-Setup.exe"
InstallDir "$LOCALAPPDATA\Programs\VeloraBar"
SetCompressor /SOLID lzma
BrandingText "VeloraBar  ${VERSION}"
Var ParentPID
Var ExistingDir
Var DirectoryHelp
!define MUI_WELCOMEPAGE_TITLE "Установка VeloraBar"
!define MUI_WELCOMEPAGE_TEXT "Панель задач для Windows 11 x64.$\r$\n$\r$\nПриложение установится для текущего пользователя. В меню «Пуск» появится ярлык VeloraBar.$\r$\n$\r$\nПеред установкой закрой предыдущую версию. Если используешь переносную копию, отключи её автозапуск."
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipOnUpdate
!insertmacro MUI_PAGE_WELCOME
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipOnUpdate
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE ValidateDirectory
!define MUI_DIRECTORYPAGE_TEXT_TOP "$DirectoryHelp"
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\VeloraBar.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить VeloraBar"
!define MUI_PAGE_CUSTOMFUNCTION_PRE SkipOnUpdate
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

# Do not overwrite or delete a portable copy's Start menu shortcut.
# Read the saved path only. Resolving a missing target could change the link.
!macro ReadLinkTarget link
  StrCpy $3 ""
  !insertmacro ComHlpr_CreateInProcInstance ${CLSID_ShellLink} ${IID_IShellLink} r0 ""
  ${If} $0 P<> 0
    ${IUnknown::QueryInterface} $0 '("${IID_IPersistFile}",.r1)'
    ${If} $1 P<> 0
      ${IPersistFile::Load} $1 '("${link}",0).r2'
      ${If} $2 = 0
        ${IShellLink::GetPath} $0 '(.r3,${NSIS_MAX_STRLEN},0,4).r2'
        ${If} $2 != 0
          StrCpy $3 ""
        ${EndIf}
      ${EndIf}
      ${IUnknown::Release} $1 ""
    ${EndIf}
    ${IUnknown::Release} $0 ""
  ${EndIf}
!macroend

Function SkipOnUpdate
  StrCmp $ParentPID "" +2
  Abort
FunctionEnd

!macro DetectInstallation path
  ${If} $ExistingDir == ""
  ${AndIf} ${FileExists} "${path}\VeloraBar.exe"
  ${AndIf} ${FileExists} "${path}\System\VeloraGuard.exe"
  ${AndIf} ${FileExists} "${path}\Uninstall.exe"
    StrCpy $ExistingDir "${path}"
  ${EndIf}
!macroend

Function DetectInstallation
  StrCpy $ExistingDir ""
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $0 != ""
  ${AndIf} ${FileExists} "$0\Uninstall.exe"
    ${If} ${FileExists} "$0\VeloraBar.exe"
    ${OrIf} ${FileExists} "$0\System\VeloraGuard.exe"
      StrCpy $ExistingDir $0
    ${EndIf}
  ${EndIf}
  !insertmacro DetectInstallation "$LOCALAPPDATA\Programs\VeloraBar"
  !insertmacro DetectInstallation "$LOCALAPPDATA\Programs\VeloraBar\Installed"
  !insertmacro DetectInstallation "$LOCALAPPDATA\VeloraBar"
  !insertmacro DetectInstallation "$INSTDIR"
  ${If} $ExistingDir != ""
    StrCpy $INSTDIR $ExistingDir
    StrCpy $DirectoryHelp "Найдена установленная VeloraBar. Файлы обновятся в текущей папке. Настройки сохранятся. Для переноса сначала удали приложение через параметры Windows."
  ${Else}
    ; Old portable updates may already occupy the default directory.
    ${If} $INSTDIR == "$LOCALAPPDATA\Programs\VeloraBar"
    ${AndIf} ${FileExists} "$INSTDIR\*.*"
      StrCpy $INSTDIR "$LOCALAPPDATA\VeloraBar"
    ${EndIf}
    StrCpy $DirectoryHelp "Выбери пустую папку с правом записи. Следующие обновления установятся в неё автоматически."
  ${EndIf}
FunctionEnd

Function ValidateDirectory
  StrCpy $0 $ExistingDir
  ${If} $0 != ""
  ${AndIf} ${FileExists} "$0\Uninstall.exe"
  ${AndIf} $0 != $INSTDIR
    MessageBox MB_ICONSTOP "VeloraBar уже установлена в $0. Чтобы сменить папку, сначала удали программу через параметры Windows. Настройки сохранятся." /SD IDOK
    Abort
  ${EndIf}
  StrLen $1 $INSTDIR
  ${If} $1 > 225
    MessageBox MB_ICONSTOP "Выбери более короткий путь к папке." /SD IDOK
    Abort
  ${EndIf}
  ${If} $0 != $INSTDIR
    FindFirst $1 $2 "$INSTDIR\*.*"
    ${DoWhile} $2 != ""
      ${If} $2 != "."
      ${AndIf} $2 != ".."
        FindClose $1
        MessageBox MB_ICONSTOP "Выбери пустую папку для VeloraBar, чтобы сохранить существующие файлы." /SD IDOK
        Abort
      ${EndIf}
      FindNext $1 $2
    ${Loop}
    FindClose $1
  ${EndIf}
  ClearErrors
  CreateDirectory "$INSTDIR"
  GetTempFileName $1 "$INSTDIR"
  ${If} ${Errors}
    MessageBox MB_ICONSTOP "Нет доступа для записи. Выбери другую папку." /SD IDOK
    Abort
  ${EndIf}
  Delete "$1"
FunctionEnd

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_ICONSTOP "Нужна Windows 11 x64." /SD IDOK
    Abort
  ${EndIf}
  Call DetectInstallation
  ${GetParameters} $0
  ${GetOptions} $0 "/UPDATE=" $ParentPID
  ${If} ${Errors}
    StrCpy $ParentPID ""
  ${EndIf}
  ${If} $ParentPID != ""
    SetAutoClose true
    System::Call 'kernel32::OpenProcess(i 0x100000, i 0, i $ParentPID) p.r1'
    ${If} $1 != 0
      System::Call 'kernel32::WaitForSingleObject(p r1, i 20000)'
      System::Call 'kernel32::CloseHandle(p r1)'
    ${EndIf}
  ${EndIf}
FunctionEnd

; Check both executables before changing any files. The guard exits after the panel.
!macro CheckClosed File
  ${If} ${FileExists} "${File}"
    StrCpy $2 20
    ${Do}
      System::Call 'kernel32::CreateFileW(w "${File}", i 0x40000000, i 7, p 0, i 3, i 128, p 0) p.r1'
      ${If} $1 != -1
        System::Call 'kernel32::CloseHandle(p r1)'
        ${ExitDo}
      ${EndIf}
      Sleep 100
      IntOp $2 $2 - 1
      ${If} $2 == 0
        MessageBox MB_ICONSTOP "Закрой VeloraBar и повтори попытку. Файлы приложения заняты." /SD IDOK
        Abort
      ${EndIf}
    ${Loop}
  ${EndIf}
!macroend

Section
  SetShellVarContext current
  Call ValidateDirectory
  !insertmacro CheckClosed "$INSTDIR\VeloraBar.exe"
  !insertmacro CheckClosed "$INSTDIR\System\VeloraGuard.exe"
  SetOutPath "$INSTDIR"
  File "..\bin\VeloraBar.exe"
  File "..\bin\README.txt"
  SetOutPath "$INSTDIR\System"
  File "..\bin\System\VeloraGuard.exe"
  SetOutPath "$INSTDIR\Data"
  File "..\bin\Data\Panel.xaml" "..\bin\Data\Theme.xaml" "..\bin\Data\Depth.xaml"
  SetOutPath "$INSTDIR\Tools"
  File "..\bin\Tools\Check.cmd" "..\bin\Tools\Demo.cmd" "..\bin\Tools\Restore.cmd" "..\bin\Tools\Switch.cmd" "..\bin\Tools\WindowsPanel.cmd"
  SetOutPath "$INSTDIR"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  StrCpy $4 "$SMPROGRAMS\VeloraBar.lnk"
  ${If} ${FileExists} "$4"
    !insertmacro ReadLinkTarget "$4"
    ${If} $3 != "$INSTDIR\VeloraBar.exe"
      StrCpy $4 "$SMPROGRAMS\VeloraBar (Installed).lnk"
    ${EndIf}
  ${EndIf}
  ${Unless} ${FileExists} "$4"
    CreateShortcut "$4" "$INSTDIR\VeloraBar.exe"
  ${EndUnless}
  WriteRegStr HKCU "${KEY}" "DisplayName" "VeloraBar"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\VeloraBar.exe"
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  ${If} $ParentPID != ""
    Exec '"$INSTDIR\VeloraBar.exe"'
  ${EndIf}
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  !insertmacro CheckClosed "$INSTDIR\VeloraBar.exe"
  !insertmacro CheckClosed "$INSTDIR\System\VeloraGuard.exe"
  ReadRegStr $0 HKCU "${RUN}" "VeloraBarInstalled"
  ${If} $0 == '"$INSTDIR\VeloraBar.exe" -Login'
    DeleteRegValue HKCU "${RUN}" "VeloraBarInstalled"
  ${EndIf}
  DeleteRegKey HKCU "${KEY}"
  !insertmacro ReadLinkTarget "$SMPROGRAMS\VeloraBar.lnk"
  ${If} $3 == "$INSTDIR\VeloraBar.exe"
    Delete "$SMPROGRAMS\VeloraBar.lnk"
  ${EndIf}
  !insertmacro ReadLinkTarget "$SMPROGRAMS\VeloraBar (Installed).lnk"
  ${If} $3 == "$INSTDIR\VeloraBar.exe"
    Delete "$SMPROGRAMS\VeloraBar (Installed).lnk"
  ${EndIf}
  Delete "$INSTDIR\VeloraBar.exe"
  Delete "$INSTDIR\README.txt"
  Delete "$INSTDIR\System\VeloraGuard.exe"
  Delete "$INSTDIR\Data\Depth.xaml"
  Delete "$INSTDIR\Data\Theme.xaml"
  Delete "$INSTDIR\Data\Panel.xaml"
  Delete "$INSTDIR\Tools\Check.cmd"
  Delete "$INSTDIR\Tools\Demo.cmd"
  Delete "$INSTDIR\Tools\Restore.cmd"
  Delete "$INSTDIR\Tools\Switch.cmd"
  Delete "$INSTDIR\Tools\WindowsPanel.cmd"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR\Tools"
  RMDir "$INSTDIR\System"
  RMDir "$INSTDIR\Data"
  RMDir "$INSTDIR"
SectionEnd
