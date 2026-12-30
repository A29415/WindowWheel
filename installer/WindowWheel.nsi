Unicode true
RequestExecutionLevel user
ManifestDPIAware true
SetCompressor /SOLID lzma

!include "MUI2.nsh"
!include "FileFunc.nsh"
!include "Sections.nsh"

!define PRODUCT "WindowWheel"
!define APPDIR "$LOCALAPPDATA\Programs\WindowWheel"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowWheel"
!define LINK "WindowWheel.lnk"
!define EXE "$INSTDIR\WindowWheel.exe"
!define UNINSTALL "$INSTDIR\Uninstall.exe"

!getdllversion "${PAYLOAD}" Ver
!define VERSION "${Ver1}.${Ver2}.${Ver3}"
Name "WindowWheel 窗口轮盘"
OutFile "..\dist\WindowWheel-Setup.exe"
InstallDir "${APPDIR}"
BrandingText "WindowWheel  v${VERSION}"
VIProductVersion "${VERSION}.${Ver4}"
VIAddVersionKey "ProductName" "WindowWheel"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}.${Ver4}"
VIAddVersionKey "FileDescription" "WindowWheel 窗口轮盘安装程序"
VIAddVersionKey "LegalCopyright" "WindowWheel"

!define MUI_ICON "..\build\Wheel.ico"
!define MUI_UNICON "..\build\Wheel.ico"
!define MUI_PAGE_HEADER_TEXT "安装 WindowWheel 窗口轮盘"
!define MUI_PAGE_HEADER_SUBTEXT "默认按 Ctrl 和鼠标右键打开轮盘，可在设置中更改快捷键。"
!define MUI_COMPONENTSPAGE_TEXT_TOP "仅为当前用户安装。请选择需要的快捷方式，然后单击「安装」。"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "窗口轮盘安装完成"
!define MUI_FINISHPAGE_TEXT "启动后，蓝色圆环图标会出现在系统托盘。$\r$\n$\r$\n默认按 Ctrl 和鼠标右键打开轮盘。点击中心图标临时切换内容，按 Esc 取消。右键单击托盘图标可更改快捷键。$\r$\n$\r$\n如果免安装版正在运行，请先从托盘退出。"
!define MUI_FINISHPAGE_RUN "${EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "启动 WindowWheel"
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

; Prompt for a tray exit without closing an unrelated portable instance.
!macro EnsureClosed
  retry:
    IfFileExists "${EXE}" 0 ready
    ClearErrors
    FileOpen $0 "${EXE}" a
    IfErrors busy
    FileClose $0
    Goto ready
  busy:
    MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "无法更新程序文件。请右键单击系统托盘中的蓝色圆环，选择「退出窗口轮盘」，然后重试。" /SD IDCANCEL IDRETRY retry
    SetErrorLevel 2
    Abort
  ready:
!macroend

; Only remove links previously created by this installer.
!macro RemoveLink FLAG DIR
  ReadRegDWORD $0 HKCU "${KEY}" "${FLAG}"
  ${If} $0 == 1
    Delete "${DIR}\${LINK}"
    DeleteRegValue HKCU "${KEY}" "${FLAG}"
  ${EndIf}
!macroend

!macro AddLink FLAG DIR
  ClearErrors
  CreateShortcut "${DIR}\${LINK}" "${EXE}" "" "${EXE}" 0 SW_SHOWNORMAL "" "窗口轮盘    右键单击托盘图标可设置快捷键"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "无法创建快捷方式。请检查当前用户的文件夹权限后重新安装。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  WriteRegDWORD HKCU "${KEY}" "${FLAG}" 1
!macroend

Section "窗口轮盘主程序和开始菜单快捷方式" Core
  SectionIn RO
  !insertmacro EnsureClosed
  SetOutPath "$INSTDIR"
  File /oname=WindowWheel.exe "${PAYLOAD}"
  ClearErrors
  WriteUninstaller "${UNINSTALL}"
  WriteRegStr HKCU "${KEY}" "DisplayName" "WindowWheel 窗口轮盘"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "${EXE}"
  WriteRegStr HKCU "${KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"${UNINSTALL}"'
  WriteRegStr HKCU "${KEY}" "QuietUninstallString" '"${UNINSTALL}" /S'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "无法注册卸载程序。请检查安装目录和当前用户的写入权限。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  !insertmacro AddLink "MenuLink" "$SMPROGRAMS"
  !insertmacro RemoveLink "DesktopLink" "$DESKTOP"
  !insertmacro RemoveLink "StartupLink" "$SMSTARTUP"
SectionEnd

Section "创建桌面快捷方式" Desktop
  !insertmacro AddLink "DesktopLink" "$DESKTOP"
SectionEnd

Section /o "登录 Windows 时自动启动" Startup
  !insertmacro AddLink "StartupLink" "$SMSTARTUP"
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${Core} "安装到 $INSTDIR，并添加开始菜单快捷方式。"
  !insertmacro MUI_DESCRIPTION_TEXT ${Desktop} "在当前用户的桌面上创建 WindowWheel 快捷方式。"
  !insertmacro MUI_DESCRIPTION_TEXT ${Startup} "登录后在系统托盘运行。重新安装并取消勾选即可关闭自启。"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

!macro LoadOption SECTION FLAG SWITCH
  ${If} $1 == "$INSTDIR"
    ReadRegDWORD $0 HKCU "${KEY}" "${FLAG}"
    ${If} $0 == 1
      !insertmacro SelectSection ${SECTION}
    ${Else}
      !insertmacro UnselectSection ${SECTION}
    ${EndIf}
  ${EndIf}
  ClearErrors
  ${GetOptions} $2 "/${SWITCH}=" $0
  ${IfNot} ${Errors}
    ${If} $0 == 1
      !insertmacro SelectSection ${SECTION}
    ${ElseIf} $0 == 0
      !insertmacro UnselectSection ${SECTION}
    ${EndIf}
  ${EndIf}
!macroend

!macro CheckLink FLAG DIR
  ${If} ${FileExists} "${DIR}\${LINK}"
    ReadRegDWORD $0 HKCU "${KEY}" "${FLAG}"
    ${If} $0 != 1
      MessageBox MB_OK|MB_ICONSTOP "存在同名快捷方式，请先将其改名后重试。$\r$\n${DIR}\${LINK}" /SD IDOK
      SetErrorLevel 2
      Abort
    ${EndIf}
  ${EndIf}
!macroend

Function .onInit
  SetShellVarContext current
  StrCpy $INSTDIR "${APPDIR}"
  ReadRegStr $1 HKCU "${KEY}" "InstallLocation"
  ${If} $1 != "$INSTDIR"
    ${If} $1 != ""
    ${OrIf} ${FileExists} "${EXE}"
    ${OrIf} ${FileExists} "${UNINSTALL}"
      MessageBox MB_OK|MB_ICONSTOP "目标位置已有其他版本，请先移走免安装版或卸载原版本。$\r$\n$INSTDIR" /SD IDOK
      SetErrorLevel 2
      Abort
    ${EndIf}
  ${EndIf}
  !insertmacro CheckLink "MenuLink" "$SMPROGRAMS"
  !insertmacro CheckLink "DesktopLink" "$DESKTOP"
  !insertmacro CheckLink "StartupLink" "$SMSTARTUP"
  ${GetParameters} $2
  !insertmacro LoadOption ${Desktop} "DesktopLink" "DESKTOP"
  !insertmacro LoadOption ${Startup} "StartupLink" "STARTUP"
FunctionEnd

Function un.onInit
  SetShellVarContext current
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  ${If} $0 != "${APPDIR}"
  ${OrIf} $INSTDIR != "$0"
    MessageBox MB_OK|MB_ICONSTOP "找不到当前用户对应的安装记录。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
FunctionEnd

Section "Uninstall"
  !insertmacro EnsureClosed
  ClearErrors
  Delete "${EXE}"
  ${If} ${Errors}
    MessageBox MB_OK|MB_ICONSTOP "无法删除程序文件，请先退出窗口轮盘再卸载。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  !insertmacro RemoveLink "MenuLink" "$SMPROGRAMS"
  !insertmacro RemoveLink "DesktopLink" "$DESKTOP"
  !insertmacro RemoveLink "StartupLink" "$SMSTARTUP"
  DeleteRegKey HKCU "${KEY}"
  Delete "${UNINSTALL}"
  RMDir "$INSTDIR"
SectionEnd
