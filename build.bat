@echo off
setlocal
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set SPEECH=C:\Windows\Microsoft.NET\assembly\GAC_MSIL\System.Speech\v4.0_4.0.0.0__31bf3856ad364e35\System.Speech.dll
set FX=C:\Windows\Microsoft.NET\Framework64\v4.0.30319

"%CSC%" /nologo /target:winexe /optimize+ /win32icon:VoiceTyper.ico /out:VoiceTyper.exe ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /r:"%FX%\System.Net.Http.dll" ^
  /r:"%FX%\System.Web.Extensions.dll" ^
  /r:"%SPEECH%" ^
  src\AssemblyInfo.cs src\Program.cs src\Config.cs src\RamblerCleaner.cs src\Win32Helper.cs src\AiClient.cs src\AudioRecorder.cs src\UiControls.cs src\VoiceBridgeServer.cs src\VoiceEngine.cs src\SettingsForm.cs src\MainForm.cs

if %errorlevel% neq 0 (
    echo Build failed!
    exit /b %errorlevel%
)
echo Build succeeded: VoiceTyper.exe
