@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /platform:x64 ^
  /win32manifest:app.manifest /win32icon:icon.ico /out:VictusPerf.exe ^
  /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  VictusPerf.cs Ui.cs Automation.cs Version.cs



