@echo off
chcp 65001 >nul
title 安装课堂转写
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\install-windows.ps1"
if errorlevel 1 (
  echo.
  echo 安装失败，请根据上方提示检查后重试。
  pause
  exit /b 1
)
echo.
echo 以后可以双击桌面“课堂转写”，或按 Ctrl+Alt+O 唤醒。
pause
