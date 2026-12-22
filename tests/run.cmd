@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo The .NET Framework C# compiler was not found.
  exit /b 1
)
"%CSC%" /nologo /codepage:65001 /target:exe /main:Tests /out:tests\Checks.exe /win32manifest:src\app.manifest /win32icon:src\App.ico /r:System.Runtime.Serialization.dll /r:System.Xml.Linq.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll src\Import.cs src\Desktop.cs src\Account.cs src\App.cs tests\Tests.cs
if errorlevel 1 exit /b 1
tests\Checks.exe
exit /b %errorlevel%
