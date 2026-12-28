@echo off
setlocal
cd /d "%~dp0"
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" set "fx=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319"
if not exist "%fx%\csc.exe" (
  echo .NET Framework 4.8 is required.
  exit /b 1
)
if not exist bin mkdir bin
set "refs=/r:System.IO.Compression.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:%fx%\WPF\PresentationCore.dll /r:%fx%\WPF\PresentationFramework.dll /r:%fx%\WPF\WindowsBase.dll"
set "flags=/nologo /codepage:65001 /optimize+ /resource:UpdateKey.xml,update-key.xml /resource:Main.xaml,main.xaml /win32manifest:AllInOneNote.manifest /win32icon:App.ico"
"%fx%\csc.exe" %flags% %refs% /target:winexe /out:bin\AllInOneNote.exe Bridge.cs Capture.cs Commands.cs Desk.cs Markdown.cs Vault.cs Portfolio.cs Appearance.cs Locale.cs Release.cs Updates.cs
if errorlevel 1 exit /b 1
if /i "%1"=="test" (
  "%fx%\csc.exe" %flags% %refs% /target:exe /main:AllInOneNote.Tests /out:bin\Tests.exe Bridge.cs Capture.cs Commands.cs Desk.cs Markdown.cs Vault.cs Portfolio.cs Appearance.cs Locale.cs Release.cs Updates.cs Tests.cs UpdateTests.cs
  if errorlevel 1 exit /b 1
  bin\Tests.exe
  if errorlevel 1 exit /b 1
)
echo Ready: bin\AllInOneNote.exe
