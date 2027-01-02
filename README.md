# SCP Secret Laboratory — Game Modes

**ManualSpawn** lets a server owner prepare roles in a playable lobby, then run Classic, Blackout, Zombie Apocalypse or Upgrader. Built for the bundled LabAPI. No client mods required.

**English** · [Українська](README.uk.md) · [Русский](README.ru.md)

![ManualSpawn v0.5.0-beta.1](https://img.shields.io/badge/ManualSpawn-v0.5.0--beta.1-315480) ![SCP SL 14.2.9](https://img.shields.io/badge/SCP%3ASL-14.2.9-343941) ![LabAPI 1.1.7](https://img.shields.io/badge/LabAPI-1.1.7-276054) ![.NET Framework 4.8](https://img.shields.io/badge/.NET_Framework-4.8-512BD4) ![C#](https://img.shields.io/badge/C%23-239120) ![Status: Beta](https://img.shields.io/badge/Status-Beta-E0A52B)

<a id="overview"></a>

## Mode comparison

| Mode | Description | Goal | Selection / start | Roles | Special rules | Victory | Status |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Classic | Native round with a manual roster | Complete the native faction objective | [Commands](#mode-commands) | SCPs 049/096/106/173/939, guards, scientists, Chaos, Class-D | Manual or random roster, native loadout and reinforcements | Native RoundSummary | Base mode |
| Blackout | Dark facility survival | Restore 3 stations and escape | [Commands](#mode-commands) | Class-D, SCP-939 · optional Facility Support | Batteries, Stunner, power progression, gated escape | Individual escapes · humans win if anyone escapes | Beta |
| Zombie Apocalypse | Infection survival | Escape before conversion or timeout | [Commands](#mode-commands) | Class-D, SCP-049-2 | Preparation, infection, cures, respawn waves, outages | Humans win if anyone escapes · otherwise zombies | Beta |
| Upgrader | Classic round with item economy | Play the native objective and upgrade gear | [Commands](#mode-commands) | Same roster as Classic | Five SCP-914 exchanges, rare and custom items | Native RoundSummary | Experimental beta |

<a id="mode-commands"></a>

**Mode selection and start**

Choose one mode, then enter `ms start`.

```text
ms mode classic
ms mode blackout
ms mode zombie
ms mode upgrader

ms start
```

<a id="quick-start"></a>

## Quick Start

Prepare the dedicated server and [requirements](#requirements), stop LocalAdmin, clone the repository and run the installer as the server account. Enter the owner ID only on the local prompt.

```bash
git clone https://github.com/Lil-up/SCP-Secret-Laboratory-Game-Mode.git
cd SCP-Secret-Laboratory-Game-Mode
bash setup.sh install
```

After installation, start the server normally, wait for at least two players and enter the following commands in Remote Admin.

```text
ms mode classic
ms set 1 0 0 0
ms info
ms start
```

The two-player example reserves one SCP and leaves one Class-D. Adjust sizes for a larger lobby. Use `ms mode list` to see the other modes. Facility Support is an optional Blackout extension and is disabled in the distributed template.

## Table of Contents

- [Mode comparison](#overview)
- [Quick Start](#quick-start)
- [Features](#features)
- [Game Modes](#modes)
  - [Classic](#classic)
  - [Blackout](#blackout)
    - [Facility Support (beta)](#support)
  - [Zombie Apocalypse](#zombie)
  - [Upgrader (beta)](#upgrader)
- [Lobby System](#lobby)
- [Requirements](#requirements)
- [Installation](#install)
- [Updating](#update)
- [Configuration](#config)
- [Administrator Commands](#commands)
- [Player Controls](#controls)
- [Troubleshooting](#trouble)
- [Known Limitations](#limits)
- [Project Structure](#structure)
- [Building from Source](#build)
- [Changelog](#changes)
- [Uninstallation](#uninstall)
- [Contributing](#contributing)
- [Bug reports](#bug-reports)

<a id="features"></a>

## Features

- **Remote Admin** · Reserve roles by player ID, respect SCP opt-outs and check the roster before starting.
- **Lobby** · Wait as protected Tutorial players with personal voice controls and a live HUD.
- **Modes** · Each mode has its own YAML file, roster and round lifecycle. Only the configured owner can use `ms`.

<a id="modes"></a>

## Game Modes

Each new lobby defaults to **Classic** and clears reservations. Switch modes only before requesting a start. Switching within a lobby preserves each plan.

<a id="classic"></a>

### Classic

At least two players and two opposing sides are required. Default slots are 1 SCP, 1 guard, 1 scientist and 0 Chaos Riflemen. Remaining players become Class-D. Each SCP type can appear once. Reservations use existing slots. Unreserved roles are randomized.

For two players use `ms set 1 0 0 0`. For eight players this example leaves three Class-D. Replace `5` with a connected player’s ID.

```text
ms mode classic
ms set 2 2 1 0
ms scp 096 173
ms assign 5 096
ms info
ms start
```

In Classic and Upgrader, run `ms scp` without arguments to clear the SCP type list and let the remaining slots be randomized.

<a id="blackout"></a>

### Blackout

**20 minutes · 2+ players · 3 Emergency Power Stations.** One SCP-939 hunts the Class-D by default. Keep at least one human. SCP opt-outs always apply to the draw. The mode blocks reinforcement waves, respawns, LCZ decontamination, the Alpha Warhead and normal early round endings.

```text
ms mode blackout
ms mode info
ms assign 5 939
ms info
ms start
```

#### Power and escape

Find keycards on the map. Doors, exits and stations keep their normal permissions. Activation time and interruption are native. Blackout counts each of the three stations once, on `GeneratorActivated` with `Engaged` set. Starting or interrupting activation gives no credit. Forced `Engaged` flags without a completion event are cleared on the next lighting check (about once a second) so the station can still be activated.

With `lock_surface_elevators: true`, both ends of Gate A and Gate B stay locked through 2/3, including remote SCP-079 calls. Internal lifts keep their normal rules. At 3/3 Blackout releases its own locks and preserves administrative locks. Even with lift locking disabled, reaching Surface early cannot grant escape or an escape role change.

With locking enabled, `show_elevator_messages: true` shows the caller **POWER FAILURE** with current progress and sends living Class-D **POWER RESTORED** for five seconds at 3/3. These personal broadcasts leave the HUD intact. Exterior panel feedback depends on the Mirror interaction command in 14.2.9 and needs client testing. It does not control access.

| Stations | Default lighting and escape |
| --- | --- |
| 0/3 | All interior zones dark, escape blocked |
| 1/3 | Light Containment |
| 2/3 | Light Containment + Heavy Containment |
| 3/3 | All three zones including Entrance, escape allowed |

Escaping wins individually and moves the player to Spectator. Death, leaving before escape or running out of time loses. The round ends at timeout or when no humans remain. SCP wins only if nobody escaped. Otherwise the game reports Chaos as the winning side. Check the personal result message. Departing SCP-939 players are not replaced.

A last-Class-D death can trigger Last Chance when Facility Support is enabled.

#### Equipment and SCP-914

Class-D start with one flashlight and one coin by default. No cards are granted. Weapons, ammunition and grenades are filtered from inventories, lockers and pickups. Medical supplies, cards, radios and armor are allowed. SCP-330 is blocked.

SCP-914 keeps its room access, settings and recipes. Only `Keycard*` items in the inventory or on the floor can be processed under native rules. Other items in mixed batches stay unchanged. Set `allow_keycard_upgrades: false` to block all item processing.

#### Flashlights and batteries

A held, lit flashlight lasts 300 seconds and flickers below 15%. Charge follows the item serial across drops and trades. Flip a coin to restore 50 percentage points (150 seconds, capped at full) to the least charged flashlight in your inventory. Without a usable target the coin stays with you.

Allowed native loot stays. Each initial Class-D adds a target of 3 extra coins. For 8 Class-D the targets are 12 LCZ, 8 HCZ and 4 Entrance. Largest remainders win rounding ties in zone order. Checked surfaces near loot and clear floor spots are used. Shortfalls are logged by zone.

The HUD shows time, stations, survivors, escapes and charge (`--` if unavailable). Green means 51–100%, yellow 16–50%, red 0–15%. Only a full charge reads 100%.

> **Experimental · requires in-game testing.** With `hide_flashlights_from_scp939: true`, [BlackoutFlashlightVisibility](Modes/Blackout/BlackoutFlashlightVisibility.cs) sends OFF to each SCP-939 during toggles and flicker. Humans and spectators receive the real state. The filter restores states on role changes and shutdown. It leaves detection and hearing rules intact. Set `false` for native synchronization.

#### Generator weakening

Every living SCP-939 gets a private **POWER RESTORED** notice when the number of engaged stations increases. With 0 / 1 / 2 / 3 stations, ground movement speed is 100 / 95 / 90 / 85% of normal. Claw, direct lunge and secondary lunge damage scale to 100 / 90 / 80 / 70% before native damage processing. A stun keeps movement locked until expiry. The current station penalty then applies.

Hearing stays native. SCP:SL 14.2.9 evaluates sound sources separately. LabAPI 1.1.7 exposes no common hearing radius multiplier. The plugin leaves voice and visibility alone.

#### Proximity detector

A held, lit flashlight pulses according to the nearest living SCP-939 in 3D, even through walls. No location is displayed. Beyond 20 m there is no proximity pulse. Above 10 through 20 m the light goes dark for 0.1 s every 4 s. Above 5 through 10 m it goes dark for 0.2 s every 2 s. At 5 m or closer it goes dark for 0.4 s every 1.5 s. Low charge and proximity share one pulse using the shorter interval and longer outage. Dark time costs no charge. Clicking during a pulse keeps the light off. Timing follows server ticks.

#### Last Survivor

The last living Class-D still inside the facility gets +15% movement speed, +30% stamina recovery and half flashlight drain, even when starting alone. A full flashlight gives 600 lit seconds. The bonus follows the player. Picking up or trading a light preserves its charge. Only the survivor sees the five-second notice and gold HUD label.

The recovery bonus adjusts the player's private `FpcStateProcessor` curve. Verify it after game updates. If access fails the plugin logs a warning. Existing speed effects from other plugins take priority. Test stamina, pulse timing, movement during stuns and filtered light with real clients.

Each feature has its own enable switch. Use four non-increasing positive multipliers starting at 1, with whole percentage points for speed. Set close < medium < far, each duration at least 0.1 s and shorter than its interval. Survivor bonuses accept 0–100%, battery multiplier above 0 through 1. The gold label requires both HUD switches.

#### Stunner

30% of the initial Class-D are chosen at random (round halves up, at least one if present). They keep the same role, health, flashlight and coin and receive an empty COM-15. With seven starting coins the last coin drops at their feet. Only registered devices survive the weapon filter. Reloading, ammunition and SCP-914 processing are blocked.

Aim at SCP-939 and left-click. The server checks the first collider along the camera ray within 5 m. A hit deals zero damage and locks movement, jumping, lunging and attacks for 15 s. Another hit resets that target's countdown to 15 s. Camera, hearing and voice remain available. The target sees **ELECTROCUTED** and a countdown.

Any Class-D can pick up the device after a drop or death. It starts with 2/2 charges. Even a miss spends one. Each charge takes 90 s in sequence, including on the floor. The second shot keeps the first deadline. Coins only refill flashlights. The held device shows charges and readiness or recharge time. Feedback reads **TARGET IMMOBILIZED** or **MISSED**.

Set `stunner_enabled: false` to restore the previous rules. The three switches for misses, refresh and attacks control charge consumption on misses, resetting an active stun and attack blocking. Movement stays locked during a stun. The Stunner overlay requires both HUD switches. Test native dry clicks, hitboxes, doors, client prediction during a lunge and HUD layout in game. The COM-15 keeps its native appearance.

<a id="support"></a>

#### Facility Support (beta)

**Experimental — Facility Support is disabled by default.** Enable it in `support.yml` only on a test server. It is part of Blackout.

The first eligible dead Class-D becomes Operator once Spectator is initialized, provided the round continues. On departure the next eligible waiting player can take over. Other dead Class-D choose one available physical support role or remain Spectator for possible revival. A role can be occupied once at a time. The initial Class-D count determines physical slots: 1–2 = 0, 3–5 = 1, 6–8 = 2, 9–11 = 3, 12+ = 4. Operator is separate. A player who has served cannot select another role after death or reconnect.

| Role | Spawn / HP | Abilities |
| --- | --- | --- |
| Operator | SCP-079 | Maximum tier and replenished AUX, camera travel, opening unlocked doors, available elevators, camera speech, generator status and SCP-939 tracking |
| Engineer | HCZ / 75 | 1.5× native active generator progression within 3 m, checkpoint override every 90 s |
| Supplier | LCZ / 80 | One coin battery per successful activation after 120 s, resource transfer |
| Electrician | HCZ / 75 | Room light for 20 s (90 s cooldown), +1 charge to held Stunner (120 s), +50% to held flashlight (60 s) |
| Medic | Entrance / 80 | Heal another living human by 40 HP (60 s), one team-wide revival within 30 s of death, 50 HP |

| Role | HP | Start kit | Controls |
| --- | ---: | --- | --- |
| Operator | Native SCP-079 | Native camera interface | Native camera / voice controls |
| Engineer | 75 | Flashlight, radio | J: checkpoint · passive generator boost |
| Supplier | 80 | 3 coins, 2 medkits, flashlight, radio | J: supply |
| Electrician | 75 | Flashlight, radio | J: light · K: Stunner · L: flashlight |
| Medic | 80 | 3 medkits, 2 adrenaline, flashlight, radio | J: heal · K: revive |

All physical helpers are Scientists. All receive a flashlight and radio. Supplier additionally receives three coins and two medkits. Medic receives three medkits and two adrenaline. No weapons, Stunner use or escape. Helpers can use keycards, standard generators and battery-powered lights. They do not affect initial item budgets or the Last Survivor count. Recharge and healing target the nearest eligible player within 3 m. The Supplier keeps a single ready activation at most. Revival requires an unconsumed Class-D ragdoll and a safe nearby floor, with no duplicate starter inventory. If the last Class-D dies and a living Medic can still revive them, Last Chance remains open for up to 30 s within the round deadline. A Class-D escape ends the mode normally when no survivors remain. Support wins when at least one Class-D escapes.

Operator cannot close doors, lock them, use lockdown, blackouts, Tesla, pings or Scanner. The server disables its scanner update and routes native elevator commands through a per-role guard that respects all landing locks. The `Recontaining` event protects Operator from native killing. The guard also reconciles native Overcharge door changes on the next tick and leaves confirmed generator progress in charge of lighting and evacuation. Native announcements and short transient effects can still occur. The native teammate map uses SCP-079 tier and client-side indicators. `operator_track_scp939` controls the additional private room-status HUD. Native map indicators cannot be independently hidden by this switch. With maximum tier enabled, native high-tier tracking should be available. Verify it in game. Set `operator_enabled: false` for physical helpers only if SCP-079 integration fails.

Support global voice uses the existing RoundSummary playback channel per recipient, with native speaker identity and mute processing. Operator camera speech remains native. The experimental channel, SSS menu in Spectator, native map, scanner, recontainment, door and ragdoll interactions require real-client testing. Tests exercise server logic and simulated events.

Global support voice excludes SCP-939. Physical support and Class-D use the normal local channel. Operator can use the native camera speech control to talk to nearby humans. To try support, merge `facility_support_enabled: true` into the server's `support.yml` while stopped, then restart and select Blackout.

<a id="zombie"></a>

### Zombie Apocalypse

**60 seconds of preparation, then 20 minutes to escape.** At least two players are required. The initial SCP-049-2 count is 20% rounded to the nearest integer, with at least one zombie and one human. All zombies are players. SCP opt-out applies to the initial draw only. Use `ms assign 5 zombie confirm` to override an opt-out deliberately. Omit the assignment for a random draw.

```text
ms mode zombie
ms mode info
ms assign 5 zombie
ms info
ms start
```

- **Preparation.** Class-D start with one unlimited flashlight. Find weapons, ammunition, cards, armor and medicine on the map. SCP-914 retains all recipes. Zombies wait at the Tutorial spawn, protected and unable to hurt others. They enter at separate HCZ points with 500 HP and native movement and attacks. Unsafe spawns are deferred.
- **Infection.** A damaging bite starts a private 60-second timer. Further bites deal normal damage without resetting it. The HUD changes from green to yellow, orange and red at 26%, 51% and 76%. Vision blurs above 50% and movement slows above 75%. At 100% you drop your gear and turn on the spot if safe. Otherwise the mode finds a safe HCZ point.
- **Cure.** Use SCP-500 before conversion. Ordinary medicine does not cure infection. You can be infected again. Ten extra pills are requested in addition to native loot (5 LCZ, 3 HCZ, 2 Entrance). The log shows actual placement.
- **Waves.** Dead zombies and infected humans return together every 60 seconds after release. Uninfected casualties stay spectators. No MTF or Chaos waves. Late joiners cannot enter the queue. The round continues even if every zombie leaves.
- **Facility.** Friendly fire is enabled among humans. Zombies cannot damage each other or use items. Interior lights go out for 60 seconds after each 120–180 seconds of light. Flashlights still work. LCZ decontamination is disabled.
- **Escape.** No generators required. Infected humans may escape before turning. Escape grants a personal victory and Spectator status. A single escape secures the human side’s win, but play continues until no humans remain or time expires. Otherwise zombies win. The warhead starts automatically with 90 seconds left. Manual starts and cancellations are blocked.

**Voice chat.** Use the normal voice key. Living zombies hear each other anywhere on the map through the native SCP team channel (`ScpChat`), including during preparation, after conversion and after a respawn wave. Zombies and Class-D hear each other within 18 m in either direction, measured in 3D. Class-D to Class-D voice and personal mutes follow the game’s rules. Spectators and queued players have no zombie team access.

Set `zombie_human_voice_range` to a positive distance in metres. With `zombie_global_voice: false`, this limit also applies between zombies. No extra key binding is needed.

<a id="upgrader"></a>

### Upgrader (beta)

Experimental Classic-based economic mode. Select `ms mode upgrader`, review `ms info` and run `ms start`. Native roles, reinforcements, starting kits, combat and victory conditions are retained. LCZ decontamination uses the native synchronized time offset minus 600 seconds by default. High-value natural map pickups and deferred locker contents are removed at round start (default threshold 2000). Keycards and exit passes are protected for map access. Native dropped or awarded items later in the round are unaffected.

The catalog covers all 71 values of the 14.2.9 ItemType enum and 16 serial-bound custom items. See the [complete catalog with prices and rarity](Modes/Upgrader/CATALOG.md), [items.yml](Modes/Upgrader/items.yml) and [custom_items.yml](Modes/Upgrader/custom_items.yml). None and DebugRagdollMover are excluded. Personalized custom keycards can be upgrade inputs but are never synthesized. Seasonal or version-dependent types are available as outputs only if the game registers a compatible pickup prefab. Ammo is valued in 20-round packs and delivered on the floor. SCP-330 output contains one blue candy. All amounts are game points.

SCP-914 retains native doors, sounds, timing and player teleportation. At the native processing event each player has one held-item snapshot (owner, serial, setting). The next mode tick verifies ownership, held item and arrival at the output. Every native inventory and floor recipe is vetoed. Output pickups are allocated before input removal, then transferred to the inventory or placed at the exit. Armor, ammo, candy and non-equippable pickups use native floor collection. Fresh upgrade firearms are emptied on first inventory acquisition to avoid generating free reloadable ammunition.

| Setting | Exchange |
| --- | --- |
| Rough | Two cheaper random items, combined price ≤ input, or return the input |
| Coarse | Random output 30–80% of input |
| 1:1 | Prefer another equal-price item, otherwise nearest cheaper within 80–100% |
| Fine | Target x2, best result within budget, 50% success |
| Very Fine | Weighted two-decimal multiplier, 100 / actual multiplier percent success |

| Mystic band | Weight |
| --- | --- |
| 1.01–1.50 | 35% |
| 1.51–2.00 | 25% |
| 2.01–3.00 | 18% |
| 3.01–5.00 | 12% |
| 5.01–10.00 | 6% |
| 10.01–25.00 | 3% |
| 25.01–100.00 | 1% |

**Mystic probability.** `target_value = input_value * rolled_multiplier`. The final ratio is `actual_multiplier = total_output_value / input_value`. Very Fine uses `min(100, 100 / actual_multiplier)` percent before Lucky/Midas. Fine uses its configured 50% default regardless of rounding. The following examples concern the actual ratio, excluding the independent Jackpot roll and bonuses.

| Actual multiplier | Very Fine success |
| --- | --- |
| x2 | 50% |
| x3 | 33.33% |
| x5 | 20% |
| x10 | 10% |
| x20 | 5% |
| x50 | 2% |
| x100 | 1% |

| Rarity | Value (points) | Color |
| --- | --- | --- |
| Common | 1–49 | `#FFFFFF` |
| Uncommon | 50–149 | `#4ADE80` |
| Rare | 150–399 | `#3B82F6` |
| Epic | 400–799 | `#A855F7` |
| Legendary | 800–1999 | `#F59E0B` |
| Mythic | 2000–3999 | `#EF4444` |
| Exclusive | 4000–9999 | `#FFD700` |
| Divine | 10000+ | `#FF69B4` |

If the target exceeds the maximum item, output the highest-priced item and the best item within the remainder, up to two. Failed risky upgrades destroy the input 80% of the time or attempt a 10–50% Burnout output 20% of the time. One independent 0.1% Jackpot roll replaces the normal result with one maximum-value item. Insurance can protect another item and consumes one policy on failure. Lucky Coin and Midas Touch are activated before the next eligible risky exchange. Midas remains armed until an actual multiplier ≤5. Both can apply together. Their costs count in the economy statistics.

The upper-right HUD displays the held item's value, rarity and ability status. Fine and Very Fine show an animated personal result until the native cycle finishes. The server commits the result once after processing. The inventory may reveal it before the animation ends. Successful x10+ exchanges and Jackpots are announced with queued personal broadcasts. At round end the mode reports valuable items, multipliers, losses, successful/failed upgrades, luck, total upgrades and destroyed value.

Exact baseline expectations from the default output catalog (all eligible prefabs assumed available). 100% means break-even in expected value. Coin farming is especially sensitive to the 0.1% Jackpot, while insurance is much more valuable for expensive input. No guaranteed increase exists through Rough or 1:1. A two-item result is capped at 20,000 at the default maximum price. See the full [economic analysis](docs/economy.en.md) for the 720,000 simulated risky exchanges, bonus costs and comparisons.

| Input value | Fine expected return | Very Fine expected return |
| --- | --- | --- |
| 10 | 199.90% | 199.90% |
| 150 | 109.23% | 108.83% |
| 500 | 105.09% | 104.68% |
| 1000 | 93.86% | 103.34% |
| 4000 | 102.20% | 101.76% |
| 10000 | 102.54% | 101.85% |

| Custom item | Value | Base model | Ability / duration / cooldown | Activation |
| --- | --- | --- | --- | --- |
| Super Medkit | 600 | Medkit | Restores full HP | J, consumed |
| Energy Shot | 700 | Adrenaline | Native Invigorated, no stamina consumption for 30 s | J, consumed |
| Ghost Light | 750 | Flashlight | Light filtered for SCP-939 | Flashlight toggle |
| Lucky Coin | 790 | Coin | +10 percentage points, capped at 100% | J, consumed |
| Stunner | 1200 | COM-15 | 5 m, physical SCP immobilized for 5 s, cooldown 60 s | LMB (dry shot) |
| Regeneration | 1400 | Painkillers | +2 HP/s for 60 s | J, consumed |
| Skeleton Key | 1500 | Janitor Keycard | Open unlocked ordinary doors · lock for 15 s, 30 s cooldown, 3 m | Interact / K |
| Flash Shield | 1800 | Flashbang | Damage protection 5 s | J, consumed |
| Vampire Rifle | 3000 | E-11-SR | Heal 20% of actual total damage dealt | LMB |
| Phantom | 3500 | SCP-268 | Native invisibility 20 s, cooldown 90 s | J |
| Second Life | 3900 | SCP-500 | Survive lethal damage with 50 HP | Passive, consumed |
| Dragon Lore | 5000 | Revolver | Base damage 300, 10 s shot interval | LMB |
| Zeus | 6500 | Micro H.I.D. | Finite extra 100% energy reserve | Native firing |
| Immortality | 8000 | SCP-500 | Damage protection 15 s | J, consumed |
| Midas Touch | 10000 | Coin | Guarantee eligible risky exchange up to actual x5 | J, consumed |
| Insurance | 900 | Coin | Preserve other input on failure · one policy spent | Passive |

The global standard SCP-127 behavior, if its prefab is available, remains native. Rebind J/K in Server-Specific Settings. The native WarheadDamageHandler and decontamination damage bypass protection. A direct round/role transition is unaffected. Phantom uses the native visibility rules, and Stunner targets physical SCPs with a first-person movement module.

**Live testing required.** Verify SCP-914 events, inventory delivery, ammo clearing and floor pickup behavior, native custom items, SSS and Hint positioning, Ghost Light equip flashes, native invisibility, SCP ability interactions, Zeus charge meter/reserve and decontamination timing. The tests simulate engine boundaries and also validate the actual local ItemType enum and deserialize all Upgrader YAML using the bundled YamlDotNet library.

Round statistics include Most Valuable Item, Highest Multiplier, Biggest Loss, Most Successful Upgrades, Most Failed Upgrades, Luckiest Player, Total Upgrades and Total Value Destroyed.

<a id="lobby"></a>

## Lobby System

ManualSpawn locks automatic starts, places players at the Tutorial spawn and enables god mode while waiting. Mirror temporarily hides StartRound. The HUD shows the server list name, mode, online count, SCP preference and mute status. Starting restores the panel and previous protection. The next waiting scene initializes a fresh lobby.

Use `ms mode list`, choose a mode, then use `ms info` to validate the roster. For Classic and Upgrader, adjust team sizes using `ms set` and SCP types using `ms scp`. Reservations attach to account identity and can be cleared with `ms clear`. Mode selection and assignments are available in the lobby before arming a start. Lobby voice mute is personal and ends with the lobby. If native panel hiding fails, the plugin leaves it available and avoids duplicate lobby elements.

<a id="requirements"></a>

## Requirements

| Dependency | Supported target |
| --- | --- |
| Dedicated server | SCP:SL 14.2.9 on Linux, initialized once |
| API | Bundled LabAPI 1.1.7 and the server’s Mirror assemblies |
| Build | .NET 10 SDK, targeting .NET Framework 4.8, C# |
| Local tools | Bash, Git, `ss` (installation), NuGet access or cached reference assemblies |

The scripts expect game libraries under `$HOME/Servers/scpsl/SCPSL_Data/Managed` and the LabAPI server port directory `7777`. Tests additionally reference the bundled YamlDotNet.dll. For a different installation path or port adjust the corresponding paths in the project, installer and owner lookup before building. The plugin uses the game’s bundled API and does not require client mods.

<a id="install"></a>

## Installation

**Linux · UDP 7777.** Use the server account. Install the [build prerequisites](#build) and initialize the server once to create LabAPI folders. Stop LocalAdmin with `exit` before installing.

```bash
git clone https://github.com/Lil-up/SCP-Secret-Laboratory-Game-Mode.git
cd SCP-Secret-Laboratory-Game-Mode
bash setup.sh install
```

Enter the owner’s 17-digit SteamID64 without `@steam` when prompted. The installer preserves an existing `owner.txt`. Start the server normally and check the ManualSpawn log. Keep the owner file private.

```text
~/.config/SCP Secret Laboratory/LabAPI/
├── plugins/7777/ManualSpawn.dll
└── configs/7777/ManualSpawn/
    ├── owner.txt
    ├── config.yml
    ├── classic.yml
    ├── blackout.yml
    ├── support.yml
    ├── zombie.yml
    ├── upgrader.yml
    ├── items.yml
    └── custom_items.yml
```

The installer builds and tests the plugin, checks conflicting legacy plugins and the UDP 7777 socket, and copies only ManualSpawn.dll (plus creating the private owner file if absent). It does not start the server or copy mode templates. The server creates/loads configuration files through LabAPI on plugin initialization. Copy the public examples below to the config directory if you need to preconfigure a fresh server. Keep unrelated server files and existing settings when updating.

<a id="update"></a>

## Updating

Stop the server. Back up the DLL and the entire configuration directory outside the checkout. From a clean `main` run the commands below. The installer backs up the old DLL only. Merge new keys into existing YAML before restarting. Check `flashlight_seconds` on older installations.

```bash
git pull --ff-only origin main
bash setup.sh install
```

<a id="config"></a>

## Configuration

LabAPI loads these files when the plugin starts. Defaults follow. The installer does not copy mode templates. Use the linked files to preconfigure modes.

All public templates are listed below. The owner file is private and is never included in the repository. The sample lobby configuration is a public example derived from LobbyUi defaults.

### [`config.yml`](docs/config.example.yml)

```yaml
show_server_name: true
custom_server_name: ''
server_name_color: '#F5AB42'
server_name_size: 30
hide_native_lobby: true
show_player_count: true
show_scp_opt_out: true
show_mute_lobby: true
ui_text_color: '#FFFFFF'
ui_text_size: 22
on_color: '#4ADE80'
off_color: '#EF4444'
key_color: '#F5AB42'
enable_server_settings: true
enable_keybinds: true
scp_key: O
mute_key: L
respect_scp_opt_out: true
require_scp_override_confirmation: true
```

An empty name uses the server list name. Disabling the title also hides the mode. Keep native lobby hiding and server settings enabled for the custom HUD. The last two safeguards are configurable in Classic and mandatory in Blackout and Zombie Apocalypse.

### [`classic.yml`](Modes/Classic/classic.yml)

```yaml
keep_team_sizes: true
```

Set `false` to reset team sizes each lobby.

### [`blackout.yml`](Modes/Blackout/blackout.yml)

<details>
<summary>View default YAML</summary>

```yaml
duration_seconds: 1200
lock_surface_elevators: true
show_elevator_messages: true
initial_charge: 100
flashlight_seconds: 300
battery_restore: 50
hide_flashlights_from_scp939: true
allow_keycard_upgrades: true
starting_batteries: 1
batteries_per_player: 3
battery_spawn_lcz_percent: 50
battery_spawn_hcz_percent: 35
battery_spawn_ez_percent: 15
scp939_count: 1
light_order:
- LightContainment
- HeavyContainment
- Entrance
show_hud: true
hud_size: 22
title_color: '#F5AB42'
text_color: '#FFFFFF'
good_color: '#4ADE80'
low_color: '#FACC15'
critical_color: '#EF4444'
stunner_enabled: true
stunner_percentage: 30
stunner_minimum_count: 1
stunner_range: 5
stunner_duration: 15
stunner_max_charges: 2
stunner_initial_charges: 2
stunner_recharge_seconds: 90
stunner_consume_on_miss: true
stunner_refresh_duration: true
stunner_block_attacks: true
stunner_show_hud: true

generator_weakening_enabled: true
generator_speed_multipliers:
- 1.00
- 0.95
- 0.90
- 0.85
generator_damage_multipliers:
- 1.00
- 0.90
- 0.80
- 0.70

proximity_detector_enabled: true
proximity_far_distance: 20
proximity_medium_distance: 10
proximity_close_distance: 5
proximity_far_interval: 4.0
proximity_medium_interval: 2.0
proximity_close_interval: 1.5
proximity_far_duration: 0.1
proximity_medium_duration: 0.2
proximity_close_duration: 0.4

last_survivor_enabled: true
last_survivor_speed_bonus: 15
last_survivor_stamina_bonus: 30
last_survivor_battery_multiplier: 0.5
last_survivor_show_hud: true
```

</details>

Use positive durations, 0–7 starting coins and nonnegative zone percentages totaling 100. Set `batteries_per_player` to 0 to disable extra coins. Use each zone once, HUD size 12–36 and quoted HEX colors. Invalid placement settings revert to default placement in memory. Other validation failures restore all Blackout defaults.

### [`support.yml`](Modes/Blackout/Support/support.yml)

Facility Support configuration is separate. The default template keeps the experiment disabled. Set the master switch to true and restart the server for a test. Invalid values disable the experiment in memory. Keys are Unity KeyCode names, distinct across both lists. Helper thresholds must be four strictly increasing player counts (1–255). Kits accept up to eight items from Coin, Flashlight, Medkit, Radio and Adrenaline. Health and heal amounts are 1–100, cooldowns 1–3600 s, revival window up to 30 s, ability range up to 10 m. The revival count is 0 or 1. The default controls below can be rebound in Server-Specific Settings.

<details>
<summary>View default YAML</summary>

```yaml
facility_support_enabled: false
operator_enabled: true
engineer_enabled: true
supplier_enabled: true
electrician_enabled: true
medic_enabled: true
global_support_voice: true
show_support_hud: true
operator_infinite_energy: true
operator_max_tier: true
operator_allow_door_opening: true
operator_allow_elevators: true
operator_track_scp939: true
engineer_health: 75
engineer_generator_multiplier: 1.5
engineer_generator_range: 3
engineer_checkpoint_cooldown: 90
supplier_health: 80
supplier_battery_cooldown: 120
electrician_health: 75
electrician_light_duration: 20
electrician_light_cooldown: 90
electrician_stunner_cooldown: 120
electrician_flashlight_cooldown: 60
medic_health: 80
medic_heal_amount: 40
medic_heal_cooldown: 60
medic_revives_per_round: 1
medic_revive_window: 30
medic_revive_health: 50
last_chance_enabled: true
last_chance_duration: 30
helper_thresholds: [3, 6, 9, 12]
ability_range: 3
engineer_inventory: [Flashlight, Radio]
supplier_inventory: [Coin, Coin, Coin, Medkit, Medkit, Flashlight, Radio]
electrician_inventory: [Flashlight, Radio]
medic_inventory: [Medkit, Medkit, Medkit, Adrenaline, Adrenaline, Flashlight, Radio]
selection_keys: [Alpha1, Alpha2, Alpha3, Alpha4, Alpha5]
ability_keys: [J, K, L]
```

</details>

### [`zombie.yml`](Modes/ZombieApocalypse/zombie.yml)

<details>
<summary>View default YAML</summary>

```yaml
duration_seconds: 1200
preparation_seconds: 60
zombie_percentage: 20
zombie_health: 500
zombie_respawn_seconds: 60
zombie_global_voice: true
zombie_human_voice_range: 18
infection_seconds: 60
infection_curable: true
infection_symptoms: true
infected_escape_allowed: true
extra_scp500_count: 10
scp500_lcz_percent: 50
scp500_hcz_percent: 30
scp500_ez_percent: 20
infinite_flashlights: true
friendly_fire: true
enable_scp914: true
blackout_enabled: true
blackout_min_interval: 120
blackout_max_interval: 180
blackout_duration: 60
warhead_enabled: true
warhead_seconds_before_end: 90
disable_decontamination: true
show_hud: true
hud_size: 22
title_color: '#F5AB42'
text_color: '#FFFFFF'
healthy_color: '#4ADE80'
warning_color: '#FACC15'
danger_color: '#F97316'
critical_color: '#EF4444'
```

</details>

Use 1–100% zombies, 1–65535 HP, 0–1000 extra pills and nonnegative zone percentages totaling 100. Preparation can be zero. Other timers must be positive, the minimum interval cannot exceed the maximum and the enabled countdown must fit the round. HUD size is 12–36. Invalid values restore defaults in memory. With `infinite_flashlights: false`, lights have 300 seconds of use without recharging. With `enable_scp914: false`, activation is blocked.

### Upgrader YAML

Use [upgrader.yml](Modes/Upgrader/upgrader.yml) for rarity thresholds, Mystic weights, probabilities, HUD, keys, decontamination delay and natural loot limit. [items.yml](Modes/Upgrader/items.yml) contains the full native catalog. [custom_items.yml](Modes/Upgrader/custom_items.yml) contains the custom catalog and all applicable prices, base models, duration, cooldown and amount settings. The templates are loaded as separate LabAPI configurations.

<a id="commands"></a>

## Administrator Commands

Open **Remote Admin → Text-Based Remote Admin** as the configured owner. Enter one command per line. The alias is `manualspawn`. Most responses are in Ukrainian.

> **`ms start` vs `start`** · Use `ms start` to validate the roster, prepare the mode and release the lobby lock. A direct game start (`start` or a forced start) bypasses preparation. The game may keep native roles or immediately draw. Only if the requested start stalls, follow the plugin prompt to use `forcestart` within 15 seconds.

| Command | Purpose |
| --- | --- |
| `ms help` | Show syntax and roles |
| `ms mode list` | List modes |
| `ms mode info` | Describe selection |
| `ms mode classic` | Select Classic |
| `ms mode blackout` | Select Blackout |
| `ms mode zombie` | Select Zombie Apocalypse |
| `ms mode upgrader` | Select Upgrader |
| `ms set <scp> <guards> <scientists> <chaos>` | Classic / Upgrader team sizes |
| `ms scp [096 173]` | Classic / Upgrader SCP list. Omit arguments to clear the list only |
| `ms assign <id> <role> [confirm]` | Reserve by account using the current ID |
| `ms unassign <id>` | Remove a connected player’s reservation |
| `ms info` | Validate counts and assignments |
| `ms clear` | Clear reservations and SCP list, keep sizes |
| `ms reset` | Reset the selected plan, Classic / Upgrader returns to `1 1 1 0` |
| `ms start` | Request the selected round |

**Classic / Upgrader** · `049`, `096`, `106`, `173`, `939`, `guard`, `scientist`, `chaos`, `d`

**Blackout** · `939`, `d`

**Zombie Apocalypse** · `zombie`, `d`

Use `ms assign 5 939 confirm` only to deliberately override an SCP opt-out. If the player opts out after assignment, confirm again or remove the reservation.

<a id="controls"></a>

## Player Controls

**O** · Toggle **Opt out of SCP**. The lobby choice overrides the native preference for the session. **L** · Toggle **Mute Lobby** to silence other players only for you while waiting. Rebind both in **Server-Specific Settings → ManualSpawn**. O may conflict with admin NoClipFogToggle.

**Blackout · Left click** with a Stunner equipped to stun SCP-939.

**Facility Support (experimental)** · 1 Engineer, 2 Supplier, 3 Electrician, 4 Medic, 5 Remain Spectator. J = primary ability, K = secondary, L = third. Engineer and Supplier use J. Electrician uses J (light), K (Stunner), L (flashlight). Medic uses J (heal) and K (revive). Bindings are displayed by native keybind hints. Operator uses native SCP-079 controls and regular voice for support, with the native camera voice control for humans.

**Upgrader (beta)** · J activates the held custom ability. K locks an aimed door with Skeleton Key. Other controls are listed in the Upgrader section. The bindings can be changed in Server-Specific Settings.

<a id="trouble"></a>

## Troubleshooting

| Symptom | Check |
| --- | --- |
| `Missing or invalid owner.txt` | Check the port directory and 17 digits. Invalid ownership disables startup. |
| `ms info` | Check eligible SCP candidates and three stations in Blackout. If a reserved player left, use `ms clear` and reassign. |
| `StartRound` | Check logs for `Mirror StartRound ready` and `HUD active`. Check distinct keys, setting IDs 731100–731104 and other lobby plugins. |

<a id="limits"></a>

## Known Limitations

Mirror incompatibility can leave the native panel visible. Hints may overlap other plugins. Roles apply at `RoundStarted`. A late roster change may leave native roles in Classic or abort Blackout.

The game broadcasts ON before equip correction. Brief flashes or different switch sounds are possible. Filtered toggles skip the native `ToggledFlashlight` event. Test rapid swaps, high latency, flicker, spectator transitions and consecutive rounds with real clients.

**Zombie Apocalypse needs live testing.** Check Tutorial isolation, HCZ clearance, voice playback, effects and warhead timing. Zombie audio may lack spatial attenuation. Cough and heartbeat are omitted.

Upgrader, Facility Support and the client-facing parts of the other modes have server-side and simulated regression coverage. Native SCP-079 recontainment, camera map and voice routing. Physical safe spawns and ragdoll revival. SCP-914 delivery/roulette. Item effects and timing still require real-client validation. The output catalog filters unavailable seasonal/conditional prefabs at runtime. Personalized keycard variants are input-only, and technical item types are excluded. The SSS settings, Hints and native effects may conflict with other plugins. The installer is currently specific to Linux and UDP 7777.

<a id="structure"></a>

## Project Structure

```text
Plugin.cs · Adapter.cs · RoundCycle.cs · Plan.cs
LobbyController.cs · LobbySettings.cs · LobbyUi.cs · LobbyVisibility.cs
Modes/
├── GameMode.cs
├── Classic/   ClassicMode.cs · classic.yml
├── Blackout/  BlackoutMode.cs · BlackoutRules.cs · BlackoutItems.cs
               BlackoutLights.cs · BlackoutHud.cs · BatterySpawns.cs
│              BlackoutBalance.cs · BlackoutBalanceRules.cs
│              BlackoutStunner.cs · BlackoutStunnerRules.cs · BlackoutStunnerHud.cs
│              BlackoutFlashlightVisibility.cs · BlackoutElevators.cs · blackout.yml
│   └── Support/  SupportController.cs · SupportConfig.cs · SupportSelection.cs
│                 SupportAbilities.cs · SupportOperator.cs · SupportElevatorGuard.cs
│                 OperatorRecontainmentGuard.cs · support.yml
├── ZombieApocalypse/  ZombieMode.cs · ZombieRound.cs · ZombieRules.cs
                      ZombieInfection.cs · ZombieSpawns.cs · ZombieEvents.cs
                      ZombieLights.cs · ZombieHud.cs · zombie.yml
└── Upgrader/  UpgraderMode.cs · UpgradeEconomy.cs · UpgradeTransactions.cs
               UpgraderCatalog.cs · UpgraderConfig.cs · UpgraderAbilities.cs
               UpgraderSpecialWeapons.cs · UpgraderHud.cs · UpgradeStatistics.cs
               upgrader.yml · items.yml · custom_items.yml
docs/          config.example.yml · economy reports
tests/         Test.csproj
ManualSpawn.csproj · setup.sh
```

<a id="build"></a>

## Building from Source

Use Bash, Git, .NET 10 SDK, NuGet access for first restore and `ss` for installation. Reference the dedicated server assemblies in `$HOME/Servers/scpsl/SCPSL_Data/Managed`. Target versions are SCP:SL 14.2.9 and LabAPI 1.1.7.

```bash
bash setup.sh test
bash setup.sh
```

The first command runs offline tests. The second repeats them and builds `bin/Release/net48/ManualSpawn.dll` without installing. Tests simulate host events and connections. They cannot verify client rendering or live networking.

<a id="changes"></a>

## Changelog

The complete version history is in [CHANGELOG.md](CHANGELOG.md). These are development versions. Beta features require live-client testing.

- **v0.5.0-beta.1** · Experimental Upgrader mode, complete item catalog, SCP-914 economy, 16 custom items and 720,000 simulated risky upgrades.
- **v0.4.0-beta.1** · Experimental Facility Support for Blackout, five roles, selectable physical helpers, shared revival, Last Chance and per-recipient voice routing. Disabled by default.
- **v0.3.3** · Blackout surface elevator locks and independent evacuation checks based on three unique station completions.
- **v0.3.2** · Generator weakening, proximity flicker and Last Survivor in Blackout.
- **v0.3.1** · Blackout Stunner, transferable charges and independent SCP-939 stun timers.
- **v0.3.0** · Zombie Apocalypse — infection, SCP-500 cures, shared waves and timed evacuation.
- **v0.2.0** · Classic and Blackout modules, lobby recovery, 300-second flashlights, coin batteries, SCP-914 card filtering and experimental SCP-939 light filtering.
- **v0.1.1** · Custom lobby HUD, personal controls and SCP confirmation.
- **v0.1.0** · Manual round starts and role planning.

<a id="uninstall"></a>

## Uninstallation

Stop LocalAdmin and verify that the server is stopped. Move ManualSpawn.dll from the port-specific LabAPI plugins directory to a backup directory outside the plugin search path. Keep the configuration directory if you intend to reinstall. Otherwise archive it outside LabAPI, including the private owner file. Restart the server manually. Native round management resumes. For rollback replace the DLL and restore the matching previously backed-up configuration directory.

<a id="contributing"></a>

## Contributing

Create a branch from main, keep game libraries and local ownership/configuration files out of Git, and include regression tests for mode-specific behavior. Make changes using the bundled LabAPI and native APIs. Run `bash setup.sh` and `git diff --check` before opening a pull request. Update the English, Ukrainian and Russian documentation together when mechanics or settings change.

<a id="bug-reports"></a>

## Bug reports

Open an [issue](https://github.com/Lil-up/SCP-Secret-Laboratory-Game-Mode/issues) with the plugin version, SCP:SL and LabAPI versions, selected mode, player count, steps to reproduce, expected and observed results. Include sanitized relevant log excerpts and, for UI or voice issues, whether real clients reproduce them. Remove account IDs, server addresses, configuration secrets and owner.txt.
