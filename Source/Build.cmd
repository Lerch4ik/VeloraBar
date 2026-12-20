@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "FX=%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
if not exist "%FX%\mscorlib.dll" (
 echo Install the .NET Framework 4.8 Developer Pack.
 exit /b 2
)
set "METADATA=%ProgramFiles(x86)%\Windows Kits\10\UnionMetadata"
if not defined WINMD for /f "delims=" %%D in ('dir /ad /b /o-n "%METADATA%\10.*"') do if exist "%METADATA%\%%D\Windows.winmd" if not defined WINMD set "WINMD=%METADATA%\%%D\Windows.winmd"
if not exist "%WINMD%" (
 echo Install the Windows 11 SDK or set WINMD to its Windows.winmd.
 exit /b 2
)
set "OUT=..\bin"
if not exist "%OUT%" mkdir "%OUT%"
if not exist "%OUT%" exit /b 1
set "COMMON=/nologo /target:winexe /optimize+ /platform:x64 /codepage:65001 /noconfig /nostdlib /lib:"%FX%" /r:mscorlib.dll,System.dll,System.Core.dll"
"%CSC%" %COMMON% /out:"%OUT%\VeloraGuard.exe" Shell\Guard.cs Shell\ShellIntegration.cs Shell\Desktop.cs
if errorlevel 1 exit /b 1
"%CSC%" %COMMON% /out:"%OUT%\VeloraBar.exe" /r:"%WINMD%" /r:"%FX%\Facades\System.Runtime.dll" /r:"%FX%\Facades\System.Runtime.InteropServices.WindowsRuntime.dll" /r:System.IO.Compression.dll,Microsoft.CSharp.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll,System.Net.Http.dll,System.Web.Extensions.dll,System.Xml.dll,WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,UIAutomationTypes.dll,UIAutomationClient.dll /main:Aura /recurse:*.cs
if errorlevel 1 exit /b 1
rem A release ZIP already has the scripts and README next to Source.
set "SCRIPTS=..\Scripts"
set "DOCS=..\Docs"
set "UI=UI"
if not exist "%SCRIPTS%\Start.cmd" set "SCRIPTS=.."
if not exist "%DOCS%\README.txt" set "DOCS=.."
if not exist "%UI%\Panel.xaml" set "UI=.."
for %%F in (Start Demo Check Install Restore Switch WindowsPanel) do (
 copy /y "%SCRIPTS%\%%F.cmd" "%OUT%\" >nul || exit /b 1
)
for %%F in (Panel Depth Theme) do (
 copy /y "%UI%\%%F.xaml" "%OUT%\" >nul || exit /b 1
)
copy /y "%DOCS%\README.txt" "%OUT%\" >nul || exit /b 1
echo Build complete. Run bin\Check.cmd from the project root.
exit /b 0
