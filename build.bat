@echo off
chcp 936 >nul
setlocal
cd /d "%~dp0"
title esayTodo 编译

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
    echo [X] 没找到 .NET Framework 4.x 的编译器 csc.exe
    echo     在“控制面板 - 程序和功能 - 启用或关闭 Windows 功能”里勾选 .NET Framework 4.x
    echo.
    if not defined CI pause
    exit /b 1
)

set "MANIFEST="
if exist "app.manifest" set "MANIFEST=/win32manifest:app.manifest"

echo 编译器: %CSC%
echo 正在编译 esayTodo.exe (含 win32 manifest) ...
echo.

if exist "esayTodo.exe" del "esayTodo.exe"

"%CSC%" /nologo /langversion:5 %MANIFEST% /target:winexe /optimize+ /out:"esayTodo.exe" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll src\*.cs

if errorlevel 1 (
    echo.
    echo [X] 编译失败，错误信息见上方。
    echo.
    if not defined CI pause
    exit /b 1
)

echo.
echo [OK] 编译完成，双击 esayTodo.exe 就能用（不会弹黑框）。
echo      数据目录: %APPDATA%\EsayTodo\data.json
echo      运行日志: %APPDATA%\EsayTodo\esayTodo.log
echo.
if not defined CI pause
