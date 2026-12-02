@echo off
REM Create Task Scheduler task for Phantom Consulting Website
REM This batch file should be run as Administrator

setlocal enabledelayedexpansion

set TASK_NAME=Phantom Consulting Website
set SCRIPT_PATH=F:\source\CorporateWebsite\start-website.ps1
set PROJECT_PATH=F:\source\CorporateWebsite

REM Check if running as admin
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: This script must be run as Administrator
    echo Please right-click cmd.exe and select "Run as administrator"
    pause
    exit /b 1
)

echo Setting up Task Scheduler for website auto-start...
echo.

REM Delete existing task if it exists
tasklist /FI "IMAGENAME eq svchost.exe" >nul 2>&1
schtasks /delete /tn "%TASK_NAME%" /f 2>nul

REM Create new task
schtasks /create /tn "%TASK_NAME%" /tr "PowerShell.exe -ExecutionPolicy Bypass -NoProfile -File \"%SCRIPT_PATH%\"" /sc ONSTART /ru SYSTEM /rl HIGHEST /f

if %errorLevel% equ 0 (
    echo.
    echo ✓ Task Scheduler setup complete!
    echo.
    echo Task Details:
    echo   Task Name: %TASK_NAME%
    echo   Trigger: System startup
    echo   Run as: SYSTEM ^(elevated privileges^)
    echo   Script: %SCRIPT_PATH%
    echo.
    echo The website will now start automatically on the next system boot.
    echo.
    echo To verify:
    echo   1. Open Task Scheduler ^(taskschd.msc^)
    echo   2. Look for "%TASK_NAME%" in the task list
    echo.
    echo To view logs:
    echo   - Startup log: %PROJECT_PATH%\logs\startup.log
    echo   - Website log: %PROJECT_PATH%\logs\website.log
) else (
    echo ERROR: Failed to create task
    echo.
    echo Make sure you have administrator privileges.
    pause
    exit /b 1
)

pause
