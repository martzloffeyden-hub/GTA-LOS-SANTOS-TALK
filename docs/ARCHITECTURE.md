# Los Santos Talk - architecture

## The problem

Pedestrians in GTA V say nothing useful. Los Santos Talk lets the player walk up to an NPC and talk to them by typing a
sentence. Every passer-by has a name, a job, a temper, a courage score and a memory of the player (including the first
name the player gave). Replies come from what is really going on around the two of them: the actual time and weather,
real directions to the nearest hospital, police station, gun shop, gas station, store, bar, beach or airport with distance
and street name, gunshots heard minutes ago, fires, bodies, cops. Words have consequences: insults make people walk off
or fight, threats make them flee or call the police, robbery at gunpoint makes them hand over cash and then report the
player, and a cop who recognises a wanted suspect arrests them.

One SHVDN3 script (`LosSantosTalk.NpcTalk`) plus a deterministic dialogue brain with no GTA types (`DialogueBrain.cs`),
and an optional local bridge to an LLM (`tools/ai_bridge.py`).

## Files

| File | Role |
| --- | --- |
| `src/DialogueBrain.cs` | Pure logic (tested): `NpcProfile` generation from a handle, role names, a list of real landmarks with GTA coordinates, directions (nearest landmark, compass word, distance phrase), text normalisation, keyword matching, replies, `Reaction` outcomes (None, WalkAway, Fight, Flee, CallPolice, Arrest, GiveMoney, TakeMoney), memory per NPC (trust, insults, threats, player name) |
| `src/NpcTalk.cs` | The script: targeting, the typing prompt, reactions in the world, fight watcher, 911 call, wanted level, optional bridge call, keys, logging |
| `tools/ai_bridge.py` | Optional local HTTP server (127.0.0.1:38987) that forwards one dialogue turn to an LLM provider |
| `tests/Tests.cs` | Test bench for `DialogueBrain` (24 checks) |

## Main loop

When the player stands near a pedestrian and looks at them, a help text offers Ctrl+Shift+B. The NPC stops, turns to
the player and keeps looking while the player types. `Talk` normalises the input (lower case, accents removed,
apostrophes turned into spaces), runs the keyword rules in a fixed priority order (armed robbery, threats, insults, a cop
and a wanted player, goodbye, thanks, names, greetings, time, weather, directions, news, mood, job, asking for
cigarettes or money, gifts, compliments, police, jokes, fallback) and returns a `Reply` with a text, an optional game
speech line and a `Reaction` that the script carries out. `Facts` (time, weather, wanted level, nearby cops, fires,
bodies, last shots, zone and street) are read from the game when the player speaks.

## Key design decisions

- **Deterministic first.** The brain works offline and is unit tested. A named NPC keeps the same name, temper and courage
  because `Profile` derives them from the entity handle with an integer hash.
- **Real places, not invented ones.** `Landmarks` holds hospitals, police stations, gun shops, gas stations, 24/7 stores,
  bars, beaches and airports with GTA coordinates; the answer picks the nearest, says which compass direction, how far
  and on which street, and a tourist NPC may not be local.
- **Consequences are limited and explicit.** Trust drops with insults and threats; a second insult from a brave, short-tempered
  NPC starts a fight; a timid NPC flees a threat and a bolder one calls the police.
- **The network never blocks the game.** The optional bridge call runs in a task and the brain's answer is shown as a
  fallback; when the bridge answers, the latest answer in the memory is replaced.

## Player safety: insult fights never kill the player

A fight started by an insult or a threat is a street fight, not a killing. In `WatchFight` the opponent is forced to
`Unarmed` every tick, and as soon as the player's health falls below half of the range above the death threshold
(100 for peds with more than 100 max health) the opponent clears tasks, wanders off
("He leaves you on the ground and walks away"; log `FIGHT_END player hurt`). The fight also expires after a timer.
Limit: only the opponent of the conversation is controlled; damage from other sources is not.

Other consequences that do touch the player, by design: a threatened NPC who calls the police, a robbed NPC who reports you
and a cop who arrests a wanted suspect raise the wanted level to 1 star when it is 0; giving money removes 20 dollars
(and says so if you do not have enough); robbing an NPC at gunpoint gives you their cash.

## Optional AI bridge

Disabled by default (`[AI] Enabled=false`). When enabled the script posts one JSON request per turn to
`http://127.0.0.1:38987/reply`. `tools/ai_bridge.py` is a local-only server (rate limited to 12 requests per minute, no
storage of messages) that builds an English prompt with the NPC's job, the facts and recent history, and sends it to an LLM
provider (the endpoint is OpenAI's public chat-completions URL). No key or secret is shipped: you supply your own by
setting `OPENAI_API_KEY` in the shell where you start the bridge, and optionally `LOS_SANTOS_TALK_MODEL` (default
`gpt-4.1-mini`). Without a key the bridge refuses to start and the mod keeps working offline. Messages typed to NPCs are
sent to the provider while it runs. `python tools/ai_bridge.py --self-test` checks the prompt builder without any network
request. Note: the script currently sends the NPC's name in the `role` field, which the bridge does not recognise, so
the bridge uses the default "Passerby" role.

## Interop

No AppDomain keys.

## Test bench

`tests/Tests.cs` (24 checks): accent removal and the subtitle sanitizer, a profile keeps its name, cops are not timid, real
directions (nearest hospital from Mission Row, sheriff in Sandy Shores, distance phrase, street name), a tourist does
not know the way, a directions question is understood, world facts (real gunfire and fires), the real time, the player's
name is learnt and remembered, armed robbery hands over money, a timid person flees a threat and a brave one fights, a
second insult starts a fight, a cop arrests a wanted suspect, goodbye, giving money.

## Limitations

- Keyword matching in English only; free-form sentences fall back to generic replies unless the AI bridge is used.
- Never played with real conversations in the logs: see `facts.json` status.
- The bridge sends player text to a third-party provider when you run it.
