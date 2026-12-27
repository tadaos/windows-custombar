@echo off
setlocal
cd /d "%~dp0"
set "fx=%windir%\Microsoft.NET\Framework64\v4.0.30319"
"%fx%\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /out:TadaoBar.exe /resource:Bar.xaml /r:"%fx%\WPF\PresentationCore.dll" /r:"%fx%\WPF\PresentationFramework.dll" /r:"%fx%\WPF\WindowsBase.dll" /r:"%fx%\System.Xaml.dll" /r:System.Windows.Forms.dll /r:"%fx%\System.Runtime.dll" /r:"%fx%\System.Runtime.WindowsRuntime.dll" /r:"%fx%\System.Runtime.InteropServices.WindowsRuntime.dll" /r:"%ProgramFiles(x86)%\Windows Kits\10\UnionMetadata\10.0.26100.0\Windows.winmd" /r:System.Web.Extensions.dll /r:System.Data.dll *.cs
exit /b %errorlevel%




