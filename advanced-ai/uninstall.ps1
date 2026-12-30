# Puts the game's own DLL back.
param([string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Ravenfield')
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$managed = "$Game\ravenfield_Data\Managed"
$target = "$managed\Assembly-CSharp.dll"
$note = "$here\original\patched.sha256"

if (Get-Process ravenfield -ErrorAction SilentlyContinue) { throw 'Close Ravenfield first.' }
if ((Test-Path $note) -and (Get-Content $note) -contains (Get-FileHash $target).Hash) {
    Copy-Item "$here\original\Assembly-CSharp.dll" $target -Force
    'The game''s own DLL is back.'
} else {
    # A game update or Steam's file check has already replaced it. An older one would break the game.
    'The advanced AI is not installed, so the game''s DLL was left alone.'
}
