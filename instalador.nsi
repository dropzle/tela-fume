Unicode true
Target amd64-unicode
!include MUI2.nsh
Name "Fumê"
OutFile "Instalar-Fume-v1.4.exe"
InstallDir "$LOCALAPPDATA\Programs\Fume"
RequestExecutionLevel user
SetCompressor /SOLID lzma
!define UN "Software\Microsoft\Windows\CurrentVersion\Uninstall\Fume"
!define MUI_ICON "Fume.ico"
!define MUI_UNICON "Fume.ico"
!define MUI_WELCOMEFINISHPAGE_BITMAP "lado.bmp"
!define MUI_WELCOMEPAGE_TITLE "Instalar o Fumê"
!define MUI_WELCOMEPAGE_TEXT "O Fumê escurece a tela, com filtros de luz e texturas.$\r$\n$\r$\nEle será instalado só para o seu usuário, com atalho no Menu Iniciar e na área de trabalho. Não precisa de senha de administrador.$\r$\n$\r$\nPor padrão, ele inicia junto com o Windows. Você pode desmarcar isso no painel."
!define MUI_FINISHPAGE_RUN "$INSTDIR\Fume.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Abrir o Fumê agora"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "PortugueseBR"
VIProductVersion "1.4.0.0"
VIAddVersionKey /LANG=1046 "ProductName" "Fumê"
VIAddVersionKey /LANG=1046 "FileDescription" "Instalador do Fumê"
VIAddVersionKey /LANG=1046 "FileVersion" "1.4"
VIAddVersionKey /LANG=1046 "LegalCopyright" ""

; Fecha o Fumê do usuário antes de trocar ou apagar o arquivo.
!macro FECHAR
  nsExec::Exec 'taskkill /F /IM Fume.exe'
  Pop $0
  Sleep 800
!macroend

Section
  !insertmacro FECHAR
  SetOutPath "$INSTDIR"
  File "Fume.exe"
  WriteUninstaller "$INSTDIR\Desinstalar.exe"
  CreateShortcut "$SMPROGRAMS\Fumê.lnk" "$INSTDIR\Fume.exe"
  CreateShortcut "$DESKTOP\Fumê.lnk" "$INSTDIR\Fume.exe"
  WriteRegStr HKCU "${UN}" "DisplayName" "Fumê"
  WriteRegStr HKCU "${UN}" "DisplayVersion" "1.4"
  WriteRegStr HKCU "${UN}" "DisplayIcon" "$INSTDIR\Fume.exe"
  WriteRegStr HKCU "${UN}" "UninstallString" '"$INSTDIR\Desinstalar.exe"'
  WriteRegDWORD HKCU "${UN}" "NoModify" 1
  WriteRegDWORD HKCU "${UN}" "NoRepair" 1
SectionEnd

Section Uninstall
  !insertmacro FECHAR
  Delete "$SMPROGRAMS\Fumê.lnk"
  Delete "$DESKTOP\Fumê.lnk"
  Delete "$INSTDIR\Fume.exe"
  Delete "$INSTDIR\Desinstalar.exe"
  RMDir "$INSTDIR"
  Delete "$APPDATA\Fume\config.txt"
  RMDir "$APPDATA\Fume"
  DeleteRegValue HKCU "Software\Microsoft\Windows\CurrentVersion\Run" "Fume"
  DeleteRegKey HKCU "${UN}"
SectionEnd
