@echo off
chcp 65001 >nul
title 配置火山引擎 API
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\configure-volcengine.ps1"
if errorlevel 1 (
  echo.
  echo 配置失败，请根据上方提示检查后重试。
  pause
  exit /b 1
)
echo.
pause
