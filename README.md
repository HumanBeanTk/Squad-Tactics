# Squad Tactics: Advanced AI

This is the optional AI upgrade for my Ravenfield mod, [Squad Tactics](https://steamcommunity.com/sharedfiles/filedetails/?id=3865706792). The mod itself is on the Workshop, this is only the extra part. You don't need it, the mod works fine without it.

It changes the game's `Assembly-CSharp.dll` so the soldiers are less dumb. No BepInEx needed. It's version 0.1, so expect some jank.

**Made with AI the entire time.** Claude wrote the code, I came up with the ideas and tested it.

## What it does

Both teams get this, enemies too:

- they actually use cover, not just in towns
- they keep their heads down when you shoot at them
- they don't crouch and stare at a wall any more
- they go around deep water if they can
- they don't get run over by their own team's vehicles

With Squad Tactics on, your flankers also use the map's own cover and don't stop to shoot at everything on the way.

## Why isn't the DLL just in here?

Most of that file is the game's own code, so I can't share it. The scripts here make it from your own copy of the game instead.

## What you need

- Ravenfield on Steam
- Unity 2020.3.48f1 (the version Ravenfield modding uses)
- `Mono.Cecil.dll` and `Mono.Cecil.Rocks.dll`. They come with BepInEx 5, in `BepInEx\core`. You only need those two files, you don't have to install BepInEx.

## How to install

1. Close the game.
2. Click **Code > Download ZIP** up here and unzip it.
3. Make a folder called `tools` in it and put the two Mono.Cecil files in there.
4. Open PowerShell in the unzipped folder and run this. It makes the DLL:

   ```powershell
   powershell -ExecutionPolicy Bypass -File build.ps1
   ```

5. Then run this. It backs up the original and puts the new one in the game:

   ```powershell
   powershell -ExecutionPolicy Bypass -File install.ps1
   ```

Game or Unity installed somewhere else? Add the path, like `-Game "D:\SteamLibrary\steamapps\common\Ravenfield"` (both scripts) or `-Unity "D:\Unity 2020.3.48f1"` (only `build.ps1`).

### Doing step 5 by hand

The new file is `ready\Assembly-CSharp.dll`. It goes here:

`Steam\steamapps\common\Ravenfield\ravenfield_Data\Managed`

Copy the one that's already there somewhere safe first, then replace it. Keep the name exactly the same.

## How to remove it

```powershell
powershell -ExecutionPolicy Bypass -File uninstall.ps1
```

Or in Steam: right click Ravenfield > Properties > Installed Files > Verify integrity of game files.

## Good to know

- Game updated? Run `build.ps1` and `install.ps1` again.
- Don't use it together with other mods that replace `Assembly-CSharp.dll`, like PAIO+, HavenM or JERI.
- To check that it's on, look for `[SquadTacticsAI] advanced AI 0.1.0 is on` in `Player.log`.
- PAIO+ by Panchuet gave me the idea. None of its code is in here.

Something broken? [Open an issue](../../issues) or leave a comment on the Workshop page.

Not made by SteelRaven7, and none of the game's files are in here.
