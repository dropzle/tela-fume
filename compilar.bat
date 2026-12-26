@echo off
rem Gera o Fume.exe a partir do Fume.cs com o compilador que ja vem no Windows.
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
"%CSC%" /nologo /codepage:65001 /target:winexe /win32icon:Fume.ico /resource:Fume.ico /out:Fume.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll Fume.cs
if errorlevel 1 (echo Deu erro ao compilar. Copie a mensagem acima.) else (echo Pronto: Fume.exe criado.)
pause
