@echo off
REM Silent import of Task Scheduler task
REM This is designed to be run non-interactively by agents

setlocal enabledelayedexpansion

set TASK_NAME=Phantom Consulting Website
set TASK_XML=F:\source\CorporateWebsite\website-task.xml

REM Try to delete existing task silently
schtasks /delete /tn "%TASK_NAME%" /f 2>nul

REM Create task from XML
schtasks /create /tn "%TASK_NAME%" /xml "%TASK_XML%" /f >nul 2>&1

REM Check if successful
if %errorLevel% equ 0 (
    exit /b 0
) else (
    exit /b 1
)
