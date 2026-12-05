@echo off
chcp 65001 > nul
rem LumiTap をこの PC でビルドします（追加のインストールは不要。Windows 標準の .NET Framework 4.8 のコンパイラを使います）
setlocal
cd /d "%~dp0"
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\csc.exe" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319
set WPF=%FW%\WPF
if not exist out mkdir out
"%FW%\csc.exe" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ ^
  /out:out\LumiTap.exe /win32manifest:app.manifest /win32icon:assets\icon.ico ^
  /resource:assets\icon.ico,LumiTap.icon.ico /resource:assets\icon.png,LumiTap.icon.png ^
  /r:"%WPF%\PresentationCore.dll" /r:"%WPF%\PresentationFramework.dll" /r:"%WPF%\WindowsBase.dll" ^
  /r:"%WPF%\UIAutomationTypes.dll" /r:"%WPF%\UIAutomationProvider.dll" /r:"%FW%\System.Xaml.dll" ^
  /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Xml.dll ^
  src\*.cs
if errorlevel 1 (
  echo.
  echo ビルドに失敗しました。
  pause
  exit /b 1
)
echo.
echo 完了: out\LumiTap.exe
pause
