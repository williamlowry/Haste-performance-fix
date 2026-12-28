# Performance Increase, without logs

The same mod without the measuring. It only writes to `Player.log` when something goes wrong.

Makes Haste run more evenly. It fixes things in the game's own code that cost more time than they
have to. Levels come out the same, object for object, and rules and scores aren't touched.

Made for release 1.11.c. The fixes came out of the True Endless mod. This one works without it, in every
kind of run.

## Install

Build first (see *Build*). The mod is then the one file in `dist`.

1. F1 → **Steam Workshop Uploader**: create a private item (or reuse one, but not that of another mod).
2. F1 → **Steam Workshop** → that item → **Local override dir** → Browse → the `dist` folder and
   nothing above it, because the mod loader runs every DLL it finds below the folder it gets.
3. Restart. There should be a *Performance Increase* category in the settings.

## What it does, during runs

| | |
|---|---|
| Sounds | The game unpacks a sound when it is played for the first time, 15 ms for a longer one. Most of them are now unpacked behind the loading screens: 2.5 s at the first level after starting the game, at most 0.4 s after that. They stay in memory, which I expect to take 150 to 200 MB. |
| Music | A new song is started once instead of twice, which cost 30 to 40 ms. It also can't lose its place to other sounds any more. |
| Sound mixer | Isn't put to sleep and woken all the time, and isn't set anew in every frame while the collapse is far behind you. |
| Garbage collector | Waits for the next loading screen or the pause menu, unless there is a lot to collect (128 to 400 MB, depending on your memory). |
| Item icons | Don't make Unity put the whole interface together anew in every frame. |
| Obstacles | Come without parts that are switched off for good. That is about half of all objects in a level. |
| Strongholds | Only fire their 20 lasers a second when you are within 1150 m. |
| Colours | What a biome changes about a material is looked up once, not for every missile and laser. |
| Far objects | If you want: obstacles, props and sparks more than 1500 m away are switched off. Off by default, singleplayer only. |

## Settings

In the game's settings, under *Performance Increase*.

- **Performance fixes**: on or off. 
- **Obstacles far away**: always running (default) or asleep. Asleep, a moving obstacle starts its
  movement when you get near it and not at the start of the level. So its timing isn't what it would
  be without the mod. It gave about 4 % more frames per second in the one test so far.

## Together with True Endless

Both can be installed. While True Endless keeps a run going it does all of this itself, and this mod
stands back.

## What has been tested

In the game, five levels of one endless run in singleplayer, once with each setting:

| | fps | slowest 1 % of frames | slow frames a minute |
|---|---|---|---|
| Fixes off | 139 | 11.0 ms | 14.3 |
| Fixes on | 150 | 8.9 ms | 5.2 |
| Fixes on, far obstacles asleep | 156 | 8.6 ms | 3.2 |

Outside of the game, in a stand-in for the Unity engine: two levels compared with the same levels without
the mod (the same objects with the same values), 27 endless levels in five runs, and together with True
Endless.

Not tested: normal shard runs and lobbies.

## Build

```powershell
dotnet build -c Release
```

The project looks for Haste in the usual Steam folders. If yours is elsewhere, add
`-p:HasteManaged="D:\Games\Haste\Haste_Data\Managed"`.
