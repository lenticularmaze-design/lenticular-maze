# Lenticular

**Game Off 2026 · theme: SHIFT**

Every maze in Lenticular exists in up to nine dimensions at once, and each dimension has its own walls. Reach a dead end, **shift**, and the wall in front of you may be gone. Your maps show every dimension, so the question is never just "which way?" It is "which dimension, and when?"

Shifting is also a skill. You build speed as you run, and a well-timed shift or turn keeps it. Time one perfectly and you go even faster.

By Deep Threat Studios.

## This branch: the web version

The `web` branch is the browser version on itch.io: just the solo maze game. Pick the maze size, difficulty, dimensions, shape and mode (all eight maze modes), load a seed, and choose your maze skin, runner and palette. Your recent seeds are kept until the page is refreshed. It's in English, and nothing is saved about a run: no records, replays, challenges, online play or Steam. The game fills its frame on the page; use itch.io's fullscreen button for a bigger view.

The `main` branch is the full game as it was for Game Off.

## What's in it

- **Solo:** any size from Small to Huge, 2 to 9 dimensions, nine shapes, five difficulties, with scores, ghosts, replays, seed codes and speedrun training
- **Daily and Monthly challenges**
- **Ten party modes**, from zombie tag to Prop Hunt, playable alone with bots
- **Online** (needs Steam running): private lobbies, races, Party Night and voice chat for up to 8 players
- **19 themed worlds** plus Classic, each with its own runner and music
- 14 languages, full controller support

## Play it

Download the Windows build from the itch.io page. Extract the zip and run `Lenticular.exe`. The build isn't code-signed, so Windows may warn you first.

Steam isn't needed for solo play, the Daily or bots.

## Controls

| | Keyboard |
|---|---|
| Run | W or Up |
| Turn | A / D or Left / Right |
| Turn around | S or Down |
| Shift to a dimension | 1 to 9 |
| Full map | M |
| Zoom | Mouse wheel |
| First person | Shift |
| Restart | R |
| Pause | Esc |

Everything can be rebound under CONTROLS. A controller works throughout.

## Run it from source

1. Install Unity **6000.6.6f1** (Windows).
2. Open this folder in Unity Hub and let it import.
3. Open `Assets/Scenes/ParallelRooms.unity` and press Play. (`Assets/Scenes/Boot.unity` is the splash screen a build starts on.)

On this branch, build for the **Web** platform (File > Build Profiles); the page around the game is `Assets/WebGLTemplates/Lenticular`.

The project uses Valve's test App ID (480).

## How it was made

Lenticular is my own idea, built by one person in spare hours around supporting a family. I used an AI assistant (Anthropic's Claude) to write the code and make the art, music, sound, text and translations under my direction, and to bounce ideas off, tailoring anything it suggested until it fit my game exactly. I used no other AI tools, and no AI runs while you play.

In this copy the run checks are a simple stand-in and the save keys are its own, so its saves are separate from any later release.

Third-party licences: `Assets/StreamingAssets/Licences.txt` (Nunito typeface, Steamworks.NET, FXAA).

Copyright (c) 2026 Deep Threat Studios. All rights reserved.
