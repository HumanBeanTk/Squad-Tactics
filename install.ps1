# Puts the advanced AI in the game. Keeps the game's own DLL in the "original" folder here.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Ravenfield')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$managed = "$Game\ravenfield_Data\Managed"
$target = "$managed\Assembly-CSharp.dll"
$note = "$here\original\patched.sha256"

if (Get-Process ravenfield -ErrorAction SilentlyContinue) { throw 'Close Ravenfield first.' }
if (-not (Test-Path "$here\ready\Assembly-CSharp.dll")) { throw 'Run build.ps1 first.' }

$now = (Get-FileHash $target).Hash
$madeFor = Get-Content "$here\ready\made-for.sha256"
$installed = (Test-Path $note) -and (Get-Content $note) -contains $now
if (-not $installed -and $now -ne $madeFor) {
    throw 'This was made for another version of the game, or another mod changed the game. Run build.ps1 again.'
}
if (-not $installed) {
    New-Item -ItemType Directory -Force "$here\original" | Out-Null
    Copy-Item $target "$here\original\Assembly-CSharp.dll" -Force
}
if ((Get-FileHash "$here\original\Assembly-CSharp.dll").Hash -ne $madeFor) { throw 'The backup does not match. Run build.ps1 again.' }

(Get-FileHash "$here\ready\Assembly-CSharp.dll").Hash | Out-File $note -Append -Encoding ascii
Copy-Item "$here\ready\Assembly-CSharp.dll" $target -Force
'Installed. To undo it, run uninstall.ps1.'
