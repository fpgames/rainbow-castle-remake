@echo off
chcp 65001 >nul
setlocal

echo ========================================================
echo   彩虹城堡重制工坊 - 桌面与开始菜单快捷方式一键安装
echo ========================================================
echo.

set "PS_SCRIPT=%~dp0tools\studio-app\install-desktop-shortcut.ps1"
if not exist "%PS_SCRIPT%" (
  echo [ERROR] 未找到安装脚本: "%PS_SCRIPT%"
  echo 请确认本脚本位于项目根目录。
  pause
  exit /b 1
)

powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%PS_SCRIPT%" -AlsoStartMenu
if %errorlevel% equ 0 (
  echo.
  echo [OK] 安装完成！已在以下位置创建「彩虹城堡重制工坊」快捷方式：
  echo      1. 桌面（Desktop）
  echo      2. 开始菜单 ^-> 程序（Start Menu\Programs）
  echo      3. 项目根目录
  echo.
  echo 现在可以直接在桌面或开始菜单搜索「彩虹城堡重制工坊」启动。
) else (
  echo.
  echo [ERROR] 创建失败（错误码 %errorlevel%），请检查权限后重试。
)

echo.
pause
