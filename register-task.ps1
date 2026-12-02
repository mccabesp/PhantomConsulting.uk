# Register Windows Task Scheduler task for Phantom Consulting Website
# Run this script as Administrator

$taskName = "Phantom Consulting Website"
$taskDescription = "Automatically starts the Phantom Consulting website on system boot"
$scriptPath = "F:\source\CorporateWebsite\start-website.ps1"
$projectPath = "F:\source\CorporateWebsite"

# Check if running as Administrator
$isAdmin = ([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole] "Administrator")
if (-not $isAdmin) {
    Write-Host "ERROR: This script must be run as Administrator" -ForegroundColor Red
    Write-Host "Please right-click PowerShell and select 'Run as administrator'"
    exit 1
}

Write-Host "Setting up Task Scheduler for website auto-start..." -ForegroundColor Green

# Remove existing task if it exists
$existingTask = Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue
if ($existingTask) {
    Write-Host "Removing existing task..."
    Unregister-ScheduledTask -TaskName $taskName -Confirm:$false
}

# Create trigger for system boot
$trigger = New-ScheduledTaskTrigger -AtStartup

# Create action to run the PowerShell script
$action = New-ScheduledTaskAction `
    -Execute "PowerShell.exe" `
    -Argument "-ExecutionPolicy Bypass -NoProfile -File `"$scriptPath`"" `
    -WorkingDirectory $projectPath

# Create settings for the task
$settings = New-ScheduledTaskSettingsSet `
    -AllowStartIfOnBatteries `
    -DontStopIfGoingOnBatteries `
    -StartWhenAvailable `
    -RunOnlyIfNetworkAvailable `
    -Compatibility Win8

# Create the task with SYSTEM principal (runs with elevated privileges)
Register-ScheduledTask `
    -TaskName $taskName `
    -Description $taskDescription `
    -Trigger $trigger `
    -Action $action `
    -Settings $settings `
    -Principal (New-ScheduledTaskPrincipal -UserId "SYSTEM" -LogonType ServiceAccount -RunLevel Highest) `
    -Force

Write-Host "✓ Task Scheduler setup complete!" -ForegroundColor Green
Write-Host ""
Write-Host "Task Details:" -ForegroundColor Yellow
Write-Host "  Task Name: $taskName"
Write-Host "  Trigger: System boot"
Write-Host "  Run as: SYSTEM (elevated privileges)"
Write-Host "  Script: $scriptPath"
Write-Host ""
Write-Host "The website will now start automatically on the next system boot."
Write-Host ""
Write-Host "To verify the task:"
Write-Host "  1. Open Task Scheduler (taskschd.msc)"
Write-Host "  2. Look for '$taskName' in the task list"
Write-Host ""
Write-Host "To view logs:"
Write-Host "  - Startup log: $projectPath\logs\startup.log"
Write-Host "  - Website log: $projectPath\logs\website.log"
