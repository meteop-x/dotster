@echo off
setlocal EnableExtensions DisableDelayedExpansion
chcp 65001 >nul
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto failed
if not defined LOCALAPPDATA goto failed
if not defined TEMP goto failed
set "SRC=%~dp0windows\src"
set "MOD=%~dp0desk"
set "BUILD=%TEMP%\DotsterDesk-%RANDOM%-%RANDOM%-%RANDOM%"
set "DEST=%LOCALAPPDATA%\Programs\DotsterDesk"
if exist "%BUILD%" goto failed
mkdir "%BUILD%" || goto failed
pushd "%BUILD%" || goto failed
set "FLAGS=/nologo /optimize+ /utf8output /codepage:65001 /r:System.dll /r:System.Core.dll /r:System.Web.Extensions.dll"
echo [1/4] Building Dotster CLI and Desk
"%CSC%" %FLAGS% /out:DotsterCLI.exe "%SRC%\Core.cs" "%SRC%\Cli.cs" || goto error
"%CSC%" %FLAGS% /out:DeskTests.exe "%SRC%\Core.cs" "%MOD%\Data.cs" "%MOD%\Tests.cs" || goto error
"%CSC%" %FLAGS% /target:winexe /main:Desk.Dashboard /out:DotsterDesk.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll /win32icon:"%SRC%\Dotster.ico" "%SRC%\Core.cs" "%SRC%\Gui.cs" "%MOD%\Data.cs" "%MOD%\Dashboard.cs" || goto error
echo [2/4] Running isolated tests
"%BUILD%\DotsterCLI.exe" --cli self-test || goto error
"%BUILD%\DeskTests.exe" || goto error
if /i "%~1"=="--test" goto tested
echo [3/4] Checking user interface
start "" /wait "%BUILD%\DotsterDesk.exe" --check-ui
if errorlevel 1 goto error
if not exist "%DEST%" mkdir "%DEST%" || goto error
if exist "%DEST%\DotsterDesk.exe" goto exists
if exist "%DEST%\DotsterCLI.exe" goto exists
copy /-y "DotsterDesk.exe" "%DEST%\DotsterDesk.exe" <nul >nul || goto error
copy /-y "DotsterCLI.exe" "%DEST%\DotsterCLI.exe" <nul >nul || goto error
echo [4/4] Installed to "%DEST%"
popd
start "" "%DEST%\DotsterDesk.exe"
exit /b 0
:tested
echo PASS - no install requested
popd
exit /b 0
:exists
echo Existing files in "%DEST%". Close Desk and move the previous install folder aside first.
:error
popd
:failed
echo FAILED - check the messages above. Build folder: "%BUILD%"
if /i not "%~1"=="--test" pause
exit /b 1
