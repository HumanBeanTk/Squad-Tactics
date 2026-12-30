# Makes the advanced AI's Assembly-CSharp.dll from the game you have installed, in the "ready" folder.
# Run it again after a game update. It only reads from the game's folder.
param(
    [string]$Game = 'C:\Program Files (x86)\Steam\steamapps\common\Ravenfield',
    [string]$Unity = 'C:\Program Files\Unity 2020.3.48f1',
    [string]$Cecil = ''                              # the folder with Mono.Cecil.dll, normally tools
)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$managed = "$Game\ravenfield_Data\Managed"
if (-not $Cecil) { $Cecil = "$here\tools" }
$csc = "$Unity\Editor\Data\Tools\Roslyn\csc.exe"
foreach ($need in $csc, "$managed\Assembly-CSharp.dll", "$Cecil\Mono.Cecil.dll") {
    if (-not (Test-Path $need)) { throw "Not found: $need" }
}

# Installed already? Then start from the original, as long as the game hasn't been updated since.
$original = "$managed\Assembly-CSharp.dll"
$note = "$here\original\patched.sha256"
if ((Test-Path $note) -and (Get-Content $note) -contains (Get-FileHash $original).Hash) {
    $original = "$here\original\Assembly-CSharp.dll"
}

$work = "$here\work"
$ready = "$here\ready"
New-Item -ItemType Directory -Force $work, $ready | Out-Null
Copy-Item "$Cecil\Mono.Cecil.dll", "$Cecil\Mono.Cecil.Rocks.dll" $work -Force

function Invoke-Step([string]$name, [scriptblock]$step) {
    & $step
    if ($LASTEXITCODE -ne 0) { throw "$name failed" }
}
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Invoke-Step 'Compiling the patcher' { & $csc /nologo /noconfig /nostdlib /optimize /target:exe "/out:$work\Patcher.exe" `
    "/r:$net\mscorlib.dll" "/r:$net\System.dll" "/r:$net\System.Core.dll" "/r:$work\Mono.Cecil.dll" "/r:$work\Mono.Cecil.Rocks.dll" "$here\source\Patcher.cs" }
New-Item -ItemType Directory -Force "$work\open" | Out-Null
Invoke-Step 'Opening the game DLL' { & "$work\Patcher.exe" open $original $managed "$work\open\Assembly-CSharp.dll" }

$refs = Get-ChildItem $managed -Filter *.dll | Where-Object {
    $_.Name -match '^(mscorlib|netstandard|System|System\.Core|UnityEngine.*|AstarPathfindingProject|Assembly-CSharp-firstpass)\.dll$'
} | ForEach-Object { "/r:$($_.FullName)" }
Invoke-Step 'Compiling the AI' { & $csc /nologo /noconfig /nostdlib /optimize /target:library "/out:$work\SquadTacticsAI.dll" `
    $refs "/r:$work\open\Assembly-CSharp.dll" "$here\source\SquadTacticsAI.cs" }
Invoke-Step 'Patching' { & "$work\Patcher.exe" patch $original $managed "$work\Assembly-CSharp.dll" "$work\SquadTacticsAI.dll" }

Copy-Item "$work\Assembly-CSharp.dll" $ready -Force
(Get-FileHash $original).Hash | Out-File "$ready\made-for.sha256" -Encoding ascii
# Remember the original and what we made of it, in case it's copied into the game by hand.
New-Item -ItemType Directory -Force "$here\original" | Out-Null
if ($original -ne "$here\original\Assembly-CSharp.dll") {
    Copy-Item $original "$here\original\Assembly-CSharp.dll" -Force
    if (Test-Path $note) { Remove-Item $note }
}
(Get-FileHash "$ready\Assembly-CSharp.dll").Hash | Out-File $note -Append -Encoding ascii
"Done: $ready\Assembly-CSharp.dll"
