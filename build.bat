@echo off
rem WT HUD 빌드 - 윈도우에 기본으로 들어 있는 C# 컴파일러(.NET Framework 4)를 사용합니다.
chcp 65001 >nul
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:WT_HUD.ico /win32manifest:WT_HUD.manifest /out:WT_HUD.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll WT_HUD.cs AssemblyInfo.cs
if errorlevel 1 (echo 빌드 실패 & pause & exit /b 1)
echo 빌드 완료: WT_HUD.exe
pause