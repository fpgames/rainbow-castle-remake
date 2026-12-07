param(
  [switch]$WorkspaceOnly,
  [switch]$AlsoStartMenu
)

$ErrorActionPreference = 'Stop'

$ToolDir = $PSScriptRoot
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $ToolDir)
$VbsPath = Join-Path $ToolDir 'launch-studio.vbs'
$IconPath = Join-Path $ToolDir 'rainbow-castle-app.ico'
if (-not (Test-Path $IconPath)) {
  $IconPath = Join-Path $ToolDir 'rainbow-castle.ico'
}
$ShortcutName = '彩虹城堡重制工坊.lnk'

function New-StudioShortcut([string]$OutPath) {
  $wsh = New-Object -ComObject WScript.Shell
  $sc = $wsh.CreateShortcut($OutPath)
  $sc.TargetPath = "$env:SystemRoot\System32\wscript.exe"
  $sc.Arguments = "//nologo `"$VbsPath`""
  $sc.WorkingDirectory = $ProjectRoot
  $sc.IconLocation = "$IconPath,0"
  $sc.Description = '彩虹城堡重制工坊（Open Artifact 独立桌面应用）'
  $sc.Save()
  Write-Output "CREATED: $OutPath -> $VbsPath"
}

$workspaceLnk = Join-Path $ProjectRoot $ShortcutName
New-StudioShortcut $workspaceLnk

if (-not $WorkspaceOnly) {
  $desktopDir = [Environment]::GetFolderPath('Desktop')
  if ($desktopDir -and (Test-Path $desktopDir)) {
    New-StudioShortcut (Join-Path $desktopDir $ShortcutName)
  }
  if ($AlsoStartMenu) {
    $startProgramsDir = [Environment]::GetFolderPath('Programs')
    if ($startProgramsDir -and (Test-Path $startProgramsDir)) {
      $startPrograms = Join-Path $startProgramsDir $ShortcutName
      New-StudioShortcut $startPrograms
    } else {
      throw "未找到开始菜单程序目录: $startProgramsDir"
    }
  }
}
