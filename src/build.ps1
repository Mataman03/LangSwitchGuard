$ErrorActionPreference = 'Stop'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outExe = Join-Path (Split-Path -Parent $scriptDir) 'LangSwitchGuard.exe'
$wpfDir = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF'
$presCore = Join-Path $wpfDir 'PresentationCore.dll'
$winBase = Join-Path $wpfDir 'WindowsBase.dll'
$appIcon = Join-Path $scriptDir 'app.ico'
$soundsDir = Join-Path $scriptDir 'DefaultSounds'

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/optimize+',
    "/win32icon:$appIcon",
    "/out:$outExe",
    '/reference:System.dll',
    '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll',
    "/reference:$presCore",
    "/reference:$winBase"
)

if (Test-Path $soundsDir) {
    Get-ChildItem -Path $soundsDir -File | Sort-Object Name | ForEach-Object {
        $cscArgs += "/resource:$($_.FullName),DefaultSound.$($_.Name)"
    }
}

$cscArgs += @(
    (Join-Path $scriptDir 'AssemblyInfo.cs'),
    (Join-Path $scriptDir 'Program.cs'),
    (Join-Path $scriptDir 'SoundEngine.cs'),
    (Join-Path $scriptDir 'GibberishDetector.cs'),
    (Join-Path $scriptDir 'KeyboardMonitor.cs'),
    (Join-Path $scriptDir 'ToastForm.cs'),
    (Join-Path $scriptDir 'SettingsForm.cs'),
    (Join-Path $scriptDir 'TrayApp.cs')
)

& $csc @cscArgs

if ($LASTEXITCODE -ne 0) {
    throw "Compilation failed with exit code $LASTEXITCODE"
}

Write-Host "Built successfully: $outExe"


