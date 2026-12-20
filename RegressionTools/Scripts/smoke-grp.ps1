<#
.SYNOPSIS
    Smoke test: loads a Duke Nukem 3D map in the Debug renderer, resizes and minimizes the window, then closes it.
.DESCRIPTION
    Windows only. Build the Debug solution first. Exits 0 when the window opened, kept responding and closed with exit code 0.
.PARAMETER GrpPath
    Duke Nukem 3D game folder that contains the GRP files, for example ...\gameroot\classic.
.PARAMETER Map
    Map to load. Default E4L3.
.EXAMPLE
    .\smoke-grp.ps1 -GrpPath "D:\Games\Duke Nukem 3D\gameroot\classic"
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateScript({ Test-Path -LiteralPath $_ -PathType Container })]
    [string]$GrpPath,

    [string]$Map = 'E4L3'
)

Add-Type -Name W -Namespace N -MemberDefinition '
[DllImport("user32.dll")] public static extern bool MoveWindow(System.IntPtr h, int x, int y, int w, int ht, bool r);
[DllImport("user32.dll")] public static extern bool ShowWindow(System.IntPtr h, int c);'

$exe = Join-Path $PSScriptRoot '..\..\SoftwareRenderer\bin\Debug\net10.0\SoftwareRenderer.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Debug build not found at $exe. Run: dotnet build DotNetPortalRenderer.sln -c Debug" }
$exe = (Resolve-Path -LiteralPath $exe).Path

$arguments = @("--grp=`"$GrpPath`"", "--map=$Map")

$p = Start-Process $exe -ArgumentList $arguments -WorkingDirectory (Split-Path $exe) -PassThru
for ($i = 0; $i -lt 60 -and $p.MainWindowHandle -eq 0 -and -not $p.HasExited; $i++) { Start-Sleep -Milliseconds 500; $p.Refresh() }
Start-Sleep 5; $p.Refresh(); $h = $p.MainWindowHandle
$started = ($h -ne 0) -and -not $p.HasExited
"started: window=$($h -ne 0) exited=$($p.HasExited)"
foreach ($s in @(@(800,600), @(1400,900), @(1000,700))) { [void][N.W]::MoveWindow($h, 100, 100, $s[0], $s[1], $true); Start-Sleep 2 }
[void][N.W]::ShowWindow($h, 6); Start-Sleep 2; [void][N.W]::ShowWindow($h, 9); Start-Sleep 3
$p.Refresh(); "after resize/minimize: exited=$($p.HasExited) responding=$($p.Responding) cpu=$([int]$p.TotalProcessorTime.TotalSeconds)s"
$survived = -not $p.HasExited -and $p.Responding
[void]$p.CloseMainWindow()
$closed = $p.WaitForExit(15000)
if ($closed) { "closed cleanly: exit=$($p.ExitCode)" } else { "did not close, stopping pid $($p.Id)"; Stop-Process -Id $p.Id -Force }
Get-Content (Join-Path (Split-Path $exe) "LOG.txt") -Tail 8
if ($started -and $survived -and $closed -and $p.ExitCode -eq 0) { exit 0 }
exit 1
