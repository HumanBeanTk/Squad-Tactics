# Squad Tactics: Advanced AI

This is the optional AI upgrade for my Ravenfield mod, [Squad Tactics](https://steamcommunity.com/sharedfiles/filedetails/?id=3865706792). The mod itself is on the Workshop, this is only the extra part. You don't need it, the mod works fine without it.

It's one file, `Assembly-CSharp.dll`. You swap it with the one in your game and the soldiers get less dumb. No BepInEx, no installer. It's version 0.3, so expect some jank.

**Made with AI the entire time.** Claude wrote the code, I came up with the ideas and tested it.

## How to install

1. Close the game.
2. Click `Assembly-CSharp.dll` up here, then the download button on the right.
3. In Steam, right click Ravenfield > Manage > Browse local files. Open `ravenfield_Data`, then `Managed`.
4. Copy the `Assembly-CSharp.dll` that's in there somewhere safe. That's your backup.
5. Put the new one in there and replace the old one. Keep the name exactly the same.

That's it, start the game.

## How to remove it

Put your backup back. No backup? In Steam: right click Ravenfield > Properties > Installed Files > Verify integrity of game files.

## What it does

Both teams get this, enemies too:

- they actually use cover, not just in towns
- they keep their heads down when you shoot at them
- they don't crouch and stare at a wall any more
- they go around deep water if they can
- they don't get run over by their own team's vehicles
- they aim better crouched or lying down, and a lot worse under heavy fire
- they stop shooting at someone who's already dead
- they run to cover when they're shot at, instead of strolling

With Squad Tactics on, your flankers also use the map's own cover and don't stop to shoot at everything on the way. They also listen to fire discipline, lie down when there's little cover, and keep shooting where they last saw someone.

## Changelog

**0.3**
- They run to cover under fire. The game made them walk when an enemy was close.
- Shooting on the move is less accurate, standing still pays off.
- Flankers run instead of walk, unless an enemy is really close. Needs the mod.
- The squad leader keeps running when his guys fall behind. Needs the mod.
- Snipers don't get stuck on one spot any more. Needs the mod.
- Your squad takes the stairs when they're close by. If not, they still jump off high edges like everyone else. Needs the mod.
- Fixed a small error from the game when a leader without a squad gets where he's going.
- Lighter: they don't check their view every single frame any more.

If you have an older one, just replace the file again. Use this one together with version 0.3 of the mod.

**0.2**
- No more shooting at dead bodies. The game itself did that.
- Heavy fire messes up their aim a lot more.
- Crouching and lying down makes them steadier.
- Covering fire: burst after burst at the enemy, or where they last saw him. Needs the mod.
- Fire discipline from the mod's wheel works for real: mixed, precise or full auto. Needs the mod.
- They lie down when there's little cover. Needs the mod.
- When a squad follows its leader, nobody gets sent into the water, off a bridge, to another floor or beside the stairs.
- Fixed a game error when everyone in your squad but you is gone.

**0.1**
- First version.

## Good to know

- **Game updated?** Steam may put the normal file back, or the game may break with this one in it. Verify the game files and check here for a new version. This one was made for the game as it was on December 30, 2026 (Steam build 27595107).
- Don't use it together with other mods that replace `Assembly-CSharp.dll`, like PAIO+, HavenM or JERI.
- Your antivirus might complain because it's a changed game file. My code is in the `source` folder if you want to see what it does.
- PAIO+ by Panchuet gave me the idea. None of its code is in here.

Something broken? [Open an issue](../../issues) or leave a comment on the Workshop page.

Not made by SteelRaven7. The DLL is the game's own file with my changes in it, so everything else in there belongs to them, and you need the game to use it. If they want it gone, I'll take it down.
