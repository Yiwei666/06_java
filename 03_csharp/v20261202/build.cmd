@echo off
setlocal
pushd "%~dp0"
set "XRAY_COMPILER=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%XRAY_COMPILER%" set "XRAY_COMPILER=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%XRAY_COMPILER%" (
  echo C# compiler not found. Install .NET Framework 4.8 or use Visual Studio.
  goto failed
)
if not exist "app.manifest" (
  echo Missing app.manifest. Extract the complete ZIP before building.
  goto failed
)
set "XRAY_ICON_ARG="
if exist "app.ico" set "XRAY_ICON_ARG=/win32icon:app.ico"
"%XRAY_COMPILER%" /nologo /target:winexe /platform:anycpu /optimize+ /warn:4 /langversion:5 /codepage:65001 /win32manifest:"app.manifest" %XRAY_ICON_ARG% /reference:System.dll /reference:System.Core.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /out:V2RayCommandExecutorWithTerminationTXT.exe V2RayCommandExecutorWithTerminationTXT.cs CommandRuntime.cs ModernControls.cs
if errorlevel 1 goto failed
copy /y "App.config" "V2RayCommandExecutorWithTerminationTXT.exe.config" >nul
if errorlevel 1 goto failed
echo.
echo Build succeeded: V2RayCommandExecutorWithTerminationTXT.exe
echo Place your v2rayCommands.txt beside the EXE, then double-click the EXE.
popd
pause
exit /b 0
:failed
echo.
echo Build failed. Close a running copy of the EXE and check the errors above.
popd
pause
exit /b 1
