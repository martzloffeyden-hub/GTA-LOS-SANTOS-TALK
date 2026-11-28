<p align="center"><img src="docs/media/banner.png" alt="Los Santos Talk - Talk to any pedestrian: real directions, real news, real consequences" width="100%"></p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-LOS-SANTOS-TALK/releases/latest"><img alt="download" src="https://img.shields.io/badge/download-v1.0.0-FFC24D?style=for-the-badge&labelColor=0B1220"></a>
  <a href="#status"><img alt="status" src="https://img.shields.io/badge/status-loaded%20in%20game-FFC24D?style=for-the-badge&labelColor=0B1220"></a>
  <img alt="tests" src="https://img.shields.io/badge/tests-24%20checks-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="warnings" src="https://img.shields.io/badge/warnings-0-7CFFB2?style=for-the-badge&labelColor=0B1220">
  <img alt="GTA V" src="https://img.shields.io/badge/GTA%20V-Legacy-E8F1FF?style=for-the-badge&labelColor=0B1220">
  <a href="#compatibility"><img alt="Enhanced" src="https://img.shields.io/badge/Enhanced-compiles-00D2E6?style=for-the-badge&labelColor=0B1220"></a>
  <a href="LICENSE"><img alt="license" src="https://img.shields.io/badge/license-MIT-E8F1FF?style=for-the-badge&labelColor=0B1220"></a>
</p>

<p align="center">
  <a href="https://github.com/martzloffeyden-hub/GTA-LOS-SANTOS-TALK/releases/latest"><b>Download</b></a> &nbsp;·&nbsp; <a href="#install">Install</a> &nbsp;·&nbsp; <a href="#controls">Controls</a> &nbsp;·&nbsp; <a href="#configuration">Configuration</a> &nbsp;·&nbsp; <a href="docs/ARCHITECTURE.md">Architecture</a> &nbsp;·&nbsp; <a href="https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER">City life mods in Los Santos Atelier</a>
</p>

---

**Los Santos Talk** · Walk up to a pedestrian, type a sentence and they answer as a person with a name, a job, a temper and a memory of you. They give real directions to the nearest hospital or gas station, talk about the gunshots they heard, and react to insults, threats and robberies. An optional local bridge can hand the reply to an LLM that you configure yourself.

## Highlights

- Every NPC has a stable name, job, temper and courage and remembers your first name
- Directions to real landmarks with compass direction, distance and street
- Replies use the real time, weather, wanted level, nearby cops, fires, bodies and recent gunshots
- Insults, threats and armed robbery have consequences: walk off, fight, flee, call the police, hand over cash
- Fights started by an insult are fists only and stop before the player can die
- Optional AI bridge: bring your own API key, loopback only, off by default

## Status

> [!NOTE]
> **Loaded in game, lightly played.** LosSantosTalk.log has 12 START lines over 2026-11-11 to 2026-11-16 and no conversation events or errors; the mod started in game on several days but no actual conversation is logged. Bug reports from longer sessions are very welcome.

## Install

**1. Script-mod basics** (GTA V Legacy, story mode):

|  | Version |  |
|---|---|---|
| ScriptHookV | matching your game build | [link](http://www.dev-c.com/gtav/scripthookv/) |
| ScriptHookVDotNet 3 | 3.7.0 nightly (built against nightly.188) | [link](https://github.com/scripthookvdotnet/scripthookvdotnet-nightly/releases) |
| Python 3 and an LLM provider API key (OPENAI_API_KEY) *(optional)* | only for the optional AI bridge, supplied by the user |  |

**2. [Download Los Santos Talk](https://github.com/martzloffeyden-hub/GTA-LOS-SANTOS-TALK/releases/latest)** (`GTA-LOS-SANTOS-TALK-v1.0.0.zip`), right-click the zip → *Properties* → *Unblock*, then copy its `scripts` folder into your GTA V folder. It adds:

```
scripts/LosSantosTalk.dll
scripts/LosSantosTalk.ini
```

**3. Play.** Load story mode and press <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>B</kbd> to approach / talk to the person you are looking at.

Uninstall: delete those files (or run `scripts\uninstall.ps1 -GameDir "<GTA V>"` from a clone, which moves them aside). Your existing `.ini` is never overwritten by `scripts\install.ps1`.

> [!WARNING]
> Single-player only. Never load script mods in GTA Online.

## Controls

| Keys | Action |
|---|---|
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>B</kbd> | Approach / talk to the person you are looking at |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>N</kbd> | Leave the conversation |
| <kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>M</kbd> | Mod on/off |

## How it works

DialogueBrain (pure, tested) normalises the typed sentence and matches keyword rules in a fixed priority order; NPC identity is derived from the entity handle so it never changes. NpcTalk reads the facts from the game, shows the reply as a subtitle and carries out the Reaction (walk away, fight, flee, call the police, arrest, give or take money). WatchFight disarms the opponent and ends the fight before the player's health reaches the death threshold. An optional bridge call to a local Python server can replace the answer with an LLM reply.

The full design (main loop, engine facts it relies on, decisions and their reasons) is in **[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)**.

**Player safety.** Insult fights are fists only: the opponent is disarmed every tick and walks away as soon as the player's health falls below half of the range above the death threshold, so the fight cannot kill the player. A threatened NPC, a robbed NPC or a cop can raise the wanted level to 1 star.

## Configuration

Everything lives in `scripts/LosSantosTalk.ini` (created by the zip, commented in English, never overwritten by the installer).

| Key | Default | Meaning |
|---|---|---|
| `[General]` `Enabled` | `true` | Enabled |
| `[AI]` `Enabled` | `false` | Optional local AI bridge (127.0.0.1 only), disabled by default. |

INI key names are kept from the original release so existing configurations keep working.

## Compatibility

|  |  |
|---|---|
| GTA V Legacy | supported (built and checked against game build 1.0.3889) |
| ScriptHookVDotNet | 3.7.0 nightly (built against nightly.188) |
| GTA V Enhanced | compiles against ScriptHookVDotNet Enhanced 3.9.0; not run in game yet |

Every PC owner of GTA V Enhanced also owns GTA V Legacy (Steam, Epic and Rockstar Launcher list both), which is where the script-mod ecosystem lives.

## Build from source

```powershell
.\scripts\build.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
.\scripts\install.ps1 -GameDir "C:\Path\To\Grand Theft Auto V"
```

The build uses the .NET Framework 4 compiler that ships with Windows, treats every warning as an error, runs the test benches, checks the script entry points by reflection and writes `build\BUILD_REPORT.txt` with SHA-256 hashes. The game folder is only read, for compile-time references. Add `-ShvdnEnhancedDir <folder>` to probe the API against ScriptHookVDotNet Enhanced.

**Test bench:** 24 automated checks in `tests/Tests.cs` - DialogueBrain: accent removal, sanitizer, stable identity, real directions and distance phrases, world facts, name memory, robbery, threats, insults, arrest, goodbye, gifts.

## Limitations

- Keyword matching is English only; other sentences get generic replies unless the AI bridge is used
- No real conversation logged yet
- Only the conversation opponent is controlled in a fight
- The AI bridge sends player text to a third-party provider while it runs

## Roadmap

- Pass the NPC's job to the AI bridge instead of its name
- More landmarks and richer small talk

## Credits

Concept, game design, rules and in-game testing by **[martzloffeyden-hub](https://github.com/martzloffeyden-hub)**. Code, test benches and documentation written with **[Claude](https://www.anthropic.com/claude)** (Anthropic) in Claude Code, as an AI pair-programmer. Decisions that shaped this mod:

- The project owner's rule: fights started by insults must never kill the player, hence the disarmed fists-only fight watcher
- The project owner asked for an optional AI bridge that is local only, disabled by default and never stores the key

Part of **[Los Santos Atelier](https://github.com/martzloffeyden-hub/LOS-SANTOS-ATELIER)**, an ecosystem of GTA V mods built by one player and Claude.

## Legal

Los Santos Talk is an independent, non-commercial fan project. It is not affiliated with or endorsed by Rockstar Games or Take-Two Interactive. *Grand Theft Auto* and *GTA V* are trademarks of Take-Two Interactive. This repository contains no game files; the mod uses the game you own at runtime. Code is released under the [MIT License](LICENSE).
