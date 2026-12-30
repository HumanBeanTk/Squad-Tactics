<p align="center"><img src="docs/icon.png" width="420" alt="Five men splitting into two groups to go round an enemy"></p>

# Squad Tactics

A mutator for [Ravenfield](https://store.steampowered.com/app/636480/Ravenfield/). The squad mechanic in the game is really bare bones, so I made this as a personal mod. Now it's here for anyone who wants it. This is an early version (0.1), so expect bugs and rough edges.

Your squad fights as a squad. You tell them where to go, and they sort out the cover, the smoke and the flank. Infantry only.

**[Get it on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3865706792)**

## AI disclosure

This mod was made with AI the entire time. Claude (by Anthropic) wrote the code and helped write these pages. The ideas and the playtesting are mine.

## What they do

- Move in formation with you.
- Take cover when a fight starts, then flank, pincer or push in behind smoke.
- Go wider in the open and stay close in tight places, moving from cover to cover.
- Pin enemies with their fire. Yours does it too.
- Fall back in turns when they're losing.
- Go down instead of dying, so you can revive each other. If someone goes down in water, he's gone.
- Walk around water instead of swimming, if there's a way.
- Hold fire in Spec Ops until you're spotted.

If you give a new order on the map, they drop what they're doing and go. They won't drive or board vehicles for you, but they do go after enemy armour.

## Controls

| Key | What it does |
|---|---|
| **H** | Order wheel: map, formations, teams, regroup and attacks |
| **Right click on the map** | Send them to a flag or a spot. Hold to close the map |
| **1, 2, 3 on the map** | Alpha, Bravo or everyone, once you've split the squad |
| **Hold C** | Revive someone, and walk to drag him. If you're down, give up |

You can change H and C.

## Settings

Click the wrench next to Squad Tactics on the mutators page. Only your own squad uses the tactics by default. "Everyone, enemies too" makes it harder, and it's heavier on your PC.

## Other mods

You don't need any other mods. Mutators that give orders to AI squads or change how soldiers die can clash with this one. If you use another revive mod, turn off "go down instead of dying" in one of them.

## Optional: the advanced AI

The mod works fine without this. It's a changed `Assembly-CSharp.dll` that makes the game's own soldiers smarter, on both teams. It goes in `Ravenfield\ravenfield_Data\Managed`, in place of the game's own file. [How to make it and where to put it](advanced-ai/README.md).

## Bugs

Turn on DEBUG in the settings, play until it happens again, quit, and [open an issue](../../issues) with `Player.log` from `%USERPROFILE%\AppData\LocalLow\SteelRaven7\RavenfieldSteam`. Your Windows user name can be in that file, so check it before you post it.

## What's in here

| Folder | |
|---|---|
| `mutator` | The script (`SquadTactics.txt`, Lua) and what builds the mod in Unity |
| `advanced-ai` | An [optional patch](advanced-ai/README.md) for the game's own soldiers (C#). The mutator doesn't need it |

To build the mutator, install Unity 2020.3.48f1 and the Ravenfield mod tools, and put the contents of `mutator` in `Assets/SquadTactics`. The **SquadTactics** menu in Unity then has **Export and Play**. If your game is somewhere else, change the `Game` path at the top of `Editor/SquadTacticsSetup.cs`.

See the [changelog](CHANGELOG.md) for what's new.

---

Not made or endorsed by SteelRaven7. None of the game's files are in here.
