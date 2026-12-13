@echo off
setlocal
pushd "%~dp0"
set "COMPILER=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%COMPILER%" set "COMPILER=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%COMPILER%" (
  echo C# compiler not found. Install .NET Framework 4.8 or use Visual Studio.
  popd
  exit /b 1
)
"%COMPILER%" /nologo /target:exe /platform:anycpu /optimize+ /warn:4 /codepage:65001 /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /out:V2RayCommandExecutorWithTerminationTXT.exe V2RayCommandExecutorWithTerminationTXT.cs
if errorlevel 1 (
  popd
  exit /b 1
)
copy /y App.config V2RayCommandExecutorWithTerminationTXT.exe.config >nul
echo Build succeeded: V2RayCommandExecutorWithTerminationTXT.exe
popd
endlocal
