@echo off
chcp 65001 >nul
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0install-desktop-shortcut.ps1" -AlsoStartMenu
if %errorlevel% equ 0 (
  echo.
  echo [OK] 已在桌面与开始菜单创建「彩虹城堡重制工坊」独立应用快捷方式！
) else (
  echo.
  echo [ERROR] 创建失败，请检查权限后重试。
)
pause
