$ErrorActionPreference = 'Stop'

$installFolder = Join-Path $env:LOCALAPPDATA 'Programs\TerminalJumpy'
$shortcutPath = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Terminal Jumpy.lnk'
$exePath = Join-Path $installFolder 'TerminalJumpy.exe'

# A running copy locks its files, so publishing over it would fail.
Get-Process TerminalJumpy -ErrorAction SilentlyContinue | Stop-Process
Start-Sleep -Milliseconds 500

dotnet publish (Join-Path $PSScriptRoot 'src\TerminalJumpy') -c Release -o $installFolder --nologo
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

$desktopShortcutPath = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Terminal Jumpy.lnk'

foreach ($path in $shortcutPath, $desktopShortcutPath) {
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($path)
    $shortcut.TargetPath = $exePath
    $shortcut.WorkingDirectory = $installFolder
    $shortcut.IconLocation = "$exePath,0"
    $shortcut.Description = 'Jump to any word in Windows Terminal with a two-letter label'
    $shortcut.Save()
}

Start-Process $exePath
Write-Host "Installed to $installFolder"
Write-Host "Start Menu shortcut: $shortcutPath"
Write-Host "Desktop shortcut: $desktopShortcutPath"
