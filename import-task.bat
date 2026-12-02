@echo off
REM Import Task Scheduler task from XML file
REM Run this as Administrator

echo Importing Task Scheduler configuration...
echo.

REM Check if running as admin
net session >nul 2>&1
if %errorLevel% neq 0 (
    echo ERROR: This batch file must be run as Administrator
    echo.
    echo Instructions:
    echo   1. Right-click on cmd.exe
    echo   2. Select "Run as administrator"
    echo   3. Navigate to: F:\source\CorporateWebsite
    echo   4. Run this batch file again
    echo.
    pause
    exit /b 1
)

REM Delete existing task if it exists
echo Removing existing task if present...
schtasks /delete /tn "Phantom Consulting Website" /f 2>nul

REM Import the task from XML
echo Creating task from XML configuration...
schtasks /create /tn "Phantom Consulting Website" /xml "F:\source\CorporateWebsite\website-task.xml" /f

if %errorLevel% equ 0 (
    echo.
    echo ✓ SUCCESS! Task has been created.
    echo.
    echo The website will automatically start:
    echo   - On the next system boot
    echo   - As SYSTEM account with elevated privileges
    echo   - 1 minute after the system starts
    echo.
    echo Location: Task Scheduler ^> Task Scheduler Library ^> "Phantom Consulting Website"
    echo.
    echo Logs:
    echo   - F:\source\CorporateWebsite\logs\startup.log
    echo   - F:\source\CorporateWebsite\logs\website.log
    echo.
) else (
    echo.
    echo ERROR: Failed to create the task.
    echo Please ensure this batch file is run as Administrator.
    echo.
)

pause
