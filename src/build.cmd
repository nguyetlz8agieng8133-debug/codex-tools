@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo The .NET Framework C# compiler was not found.
  exit /b 1
)
"%CSC%" /nologo /codepage:65001 /optimize+ /target:winexe /platform:anycpu /win32manifest:app.manifest /win32icon:App.ico /out:CodexImporter.exe /r:System.Runtime.Serialization.dll /r:System.Xml.Linq.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll Import.cs App.cs Desktop.cs Account.cs
exit /b %errorlevel%
