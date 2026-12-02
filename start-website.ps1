# Start Phantom Consulting Website
# This script is called by Windows Task Scheduler

$projectPath = "F:\source\CorporateWebsite"
$logPath = "F:\source\CorporateWebsite\logs"

# Create logs directory if it doesn't exist
if (!(Test-Path $logPath)) {
    New-Item -ItemType Directory -Path $logPath -Force | Out-Null
}

# Log start time
$timestamp = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
Add-Content -Path "$logPath\startup.log" -Value "$timestamp - Website startup initiated"

# Start the website
try {
    Push-Location $projectPath
    & dotnet run 2>&1 | Tee-Object -FilePath "$logPath\website.log" -Append
}
catch {
    Add-Content -Path "$logPath\startup.log" -Value "$timestamp - ERROR: $_"
}
finally {
    Pop-Location
}
