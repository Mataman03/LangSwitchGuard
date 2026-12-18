$ErrorActionPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms

$confirm = [System.Windows.Forms.MessageBox]::Show(
    "האם להסיר את LangSwitchGuard מהמחשב?`n`nפעולה זו תסגור את התוכנה, תבטל הפעלה אוטומטית עם Windows, ותמחק את קיצור הדרך, ההגדרות וקבצי התוכנה.",
    "הסרת LangSwitchGuard",
    [System.Windows.Forms.MessageBoxButtons]::YesNo,
    [System.Windows.Forms.MessageBoxIcon]::Question,
    [System.Windows.Forms.MessageBoxDefaultButton]::Button2,
    [System.Windows.Forms.MessageBoxOptions]::RightAlign -bor [System.Windows.Forms.MessageBoxOptions]::RtlReading
)

if ($confirm -ne [System.Windows.Forms.DialogResult]::Yes) {
    exit 0
}

Get-Process -Name 'LangSwitchGuard' -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 300

Remove-ItemProperty -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'LangSwitchGuard' -ErrorAction SilentlyContinue
Remove-Item -Path 'HKCU:\Software\LangSwitchGuard' -Recurse -Force -ErrorAction SilentlyContinue

$desktop = [Environment]::GetFolderPath('Desktop')
$lnkPath = Join-Path $desktop 'LangSwitchGuard.lnk'
if (Test-Path -LiteralPath $lnkPath) {
    Remove-Item -LiteralPath $lnkPath -Force -ErrorAction SilentlyContinue
}

$appDataDir = Join-Path $env:APPDATA 'LangSwitchGuard'
if (Test-Path -LiteralPath $appDataDir) {
    Remove-Item -LiteralPath $appDataDir -Recurse -Force -ErrorAction SilentlyContinue
}

$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$installDir = Split-Path -Parent $srcDir
$folderLeaf = Split-Path -Leaf $installDir

if ($folderLeaf -eq 'LangSwitchGuard' -or $folderLeaf -eq 'LNGsw') {
    foreach ($f in @('LangSwitchGuard.exe', 'LangSwitchGuard.new.exe', 'Uninstall.bat', 'README.md')) {
        $fp = Join-Path $installDir $f
        if (Test-Path -LiteralPath $fp) {
            Remove-Item -LiteralPath $fp -Force -ErrorAction SilentlyContinue
        }
    }
}

[System.Windows.Forms.MessageBox]::Show(
    "LangSwitchGuard הוסר בהצלחה מהמחשב.",
    "הסרת LangSwitchGuard",
    [System.Windows.Forms.MessageBoxButtons]::OK,
    [System.Windows.Forms.MessageBoxIcon]::Information,
    [System.Windows.Forms.MessageBoxDefaultButton]::Button1,
    [System.Windows.Forms.MessageBoxOptions]::RightAlign -bor [System.Windows.Forms.MessageBoxOptions]::RtlReading
) | Out-Null

if ($folderLeaf -eq 'LangSwitchGuard' -or $folderLeaf -eq 'LNGsw') {
    $cleanupCmd = "Start-Sleep -Milliseconds 600; Remove-Item -LiteralPath '$($srcDir -replace "'","''")' -Recurse -Force -ErrorAction SilentlyContinue; if ((Get-ChildItem -LiteralPath '$($installDir -replace "'","''")' -Force -ErrorAction SilentlyContinue | Measure-Object).Count -eq 0) { Remove-Item -LiteralPath '$($installDir -replace "'","''")' -Force -ErrorAction SilentlyContinue }"
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($cleanupCmd))
    Start-Process -FilePath 'powershell.exe' -ArgumentList "-NoProfile -WindowStyle Hidden -EncodedCommand $encoded" -WindowStyle Hidden
}
