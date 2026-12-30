# Squad Tactics Advanced AI

Optional. A replacement for the game's `Assembly-CSharp.dll` with smarter AI soldiers in it. One file, made from your own copy of the game. It needs no BepInEx, and works with or without the Squad Tactics mutator. Infantry only, both teams.

## What it changes

- **Cover:** they look for cover outside towns too: under fire, to reload, or when they see an enemy within 100 m.
- **Under fire:** they keep their heads down for a moment, longer when hurt, and their first shots are less accurate.
- **Stances:** they stand up when crouching leaves them staring at a wall, lie down only at long range in the open, and stop crawling before they shoot.
- **Eyes:** they see from eye height instead of chest height.
- **Beginners** miss more with their first shots.
- **Water:** they go round deep water unless the detour is very long.
- **Vehicles:** those of their own side don't knock them down, and nobody gets out inside a vehicle or a wall.
- **Fixed in the game itself:** an error when something is destroyed before it was switched on, and one when a soldier loses sight of you just as he recognises you.

Soldiers following you, or carrying out an order of the mutator, keep to that.

With the mutator (0.1 or later), men in a flanking group also:

- don't stop to shoot unless an enemy is within 25 m,
- hold their fire on the move beyond 40 m, as long as nobody shoots at them,
- go behind the map's own cover when there is some within 6 m of where the mutator sends them.

## Where the DLL goes

`Assembly-CSharp.dll` goes in the game's folder, not in the mod:

`C:\Program Files (x86)\Steam\steamapps\common\Ravenfield\ravenfield_Data\Managed`

Can't find it? In Steam, right click Ravenfield > Manage > Browse local files, then open `ravenfield_Data` and `Managed`.

By hand:

1. Close the game.
2. Copy the `Assembly-CSharp.dll` that's already there to a safe place. That's your backup.
3. Put the new one there. Keep the name exactly the same.

To undo it, put your backup back, or use "Verify integrity of game files" in Steam.

The finished file isn't in this repository, because most of it is the game's own code. You make it from your own copy of the game, like this.

## Make it and install it

Close the game first. In PowerShell, in this folder:

1. `powershell -ExecutionPolicy Bypass -File build.ps1` makes `ready\Assembly-CSharp.dll`.
2. `powershell -ExecutionPolicy Bypass -File install.ps1` puts it in the game and keeps the original. You can also copy it to `ravenfield_Data\Managed` yourself, after saving the original somewhere.
3. `powershell -ExecutionPolicy Bypass -File uninstall.ps1` puts the original back.

`Player.log` then has the line `[SquadTacticsAI] advanced AI 0.1.0 is on`.

After a game update, build and install again. If the update changed something it depends on, the build stops and says what. If the game doesn't start any more, Steam's "Verify integrity of game files" also puts the original back.

## Good to know

- Don't use it with other mods that replace `Assembly-CSharp.dll`, like PAIO+, HavenM or JERI.
- Building needs Unity 2020.3.48f1, and `Mono.Cecil.dll` and `Mono.Cecil.Rocks.dll` in a `tools` folder here. BepInEx 5 has both in `BepInEx\core`.
- Don't share the finished `Assembly-CSharp.dll`: most of it is the game itself. Share this folder without `ready`, `original` and `work`.
- PAIO+ by Panchuet inspired what to change. None of its code is in here.
