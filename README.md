# SCP Secret Laboratory — Game Modes

**ManualSpawn** lets a server owner prepare roles in a playable lobby, then run Classic or a timed escape through a dark facility. Built for the bundled LabAPI. No client mods required.

**English** · [Українська](README.uk.md) · [Русский](README.ru.md)

![ManualSpawn v0.2.0](https://img.shields.io/badge/ManualSpawn-v0.2.0-315480) ![SCP SL 14.2.9](https://img.shields.io/badge/SCP%3ASL-14.2.9-343941) ![LabAPI 1.1.7](https://img.shields.io/badge/LabAPI-1.1.7-276054) ![.NET Framework 4.8](https://img.shields.io/badge/.NET_Framework-4.8-512BD4)

## Table of Contents

- [Features](#features)
- [Game Modes](#modes)
  - [Classic](#classic)
  - [Blackout](#blackout)
- [Lobby System](#lobby)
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

Find keycards on the map. Doors, exits and stations keep their normal permissions. Activation time and interruption are native. Only completed stations count. The plugin reads `Engaged` on activation and reconciles temporary lighting changes about once per second. No custom sabotage or shutdown.

| Stations | Default lighting and escape |
| --- | --- |
| 0/3 | All interior zones dark, escape blocked |
| 1/3 | Light Containment |
| 2/3 | Light Containment + Heavy Containment |
| 3/3 | All three zones including Entrance, escape allowed |

Escaping wins individually and moves the player to Spectator. Death, leaving before escape or running out of time loses. The round ends at timeout or when no humans remain. SCP wins only if nobody escaped. Otherwise the game reports Chaos as the winning side. Check the personal result message. Departing SCP-939 players are not replaced.

#### Equipment and SCP-914

Class-D start with one flashlight and one coin by default. No cards are granted. Weapons, ammunition and grenades are filtered from inventories, lockers and pickups. Medical supplies, cards, radios and armor are allowed. SCP-330 is blocked.

SCP-914 keeps its room access, settings and recipes. Only `Keycard*` items in the inventory or on the floor can be processed under native rules. Other items in mixed batches stay unchanged. Set `allow_keycard_upgrades: false` to block all item processing.

#### Flashlights and batteries

A held, lit flashlight lasts 300 seconds and flickers below 15%. Charge follows the item serial across drops and trades. Flip a coin to restore 50 percentage points (150 seconds, capped at full) to the least charged flashlight in your inventory. Without a usable target the coin stays with you.

Native loot stays. Each initial Class-D adds a target of 3 extra coins. For 8 Class-D the targets are 12 LCZ, 8 HCZ and 4 Entrance. Largest remainders win rounding ties in zone order. Checked surfaces near loot and clear floor spots are used. Shortfalls are logged by zone.

The HUD shows time, stations, survivors, escapes and charge (`--` if unavailable). Green means 51–100%, yellow 16–50%, red 0–15%. Only a full charge reads 100%.

> **Experimental · requires in-game testing.** With `hide_flashlights_from_scp939: true`, [BlackoutFlashlightVisibility](Modes/Blackout/BlackoutFlashlightVisibility.cs) sends OFF to each SCP-939 during toggles and flicker. Humans and spectators receive the real state. The filter restores states on role changes and shutdown. It leaves detection and hearing rules intact. Set `false` for native synchronization.

<a id="lobby"></a>

## Lobby System

ManualSpawn locks automatic starts, places players at the Tutorial spawn and enables god mode while waiting. Mirror temporarily hides StartRound. The HUD shows the server list name, mode, online count, SCP preference and mute status. Starting restores the panel and previous protection. The next waiting scene initializes a fresh lobby.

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
    └── blackout.yml
```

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

### `config.yml`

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

An empty name uses the server list name. Disabling the title also hides the mode. Keep native lobby hiding and server settings enabled for the custom HUD. The last two safeguards are configurable in Classic and mandatory in Blackout.

### [`classic.yml`](Modes/Classic/classic.yml)

```yaml
keep_team_sizes: true
```

Set `false` to reset team sizes each lobby.

### [`blackout.yml`](Modes/Blackout/blackout.yml)

```yaml
duration_seconds: 1200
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
```

Use positive durations, 0–7 starting coins and nonnegative zone percentages totaling 100. Set `batteries_per_player` to 0 to disable extra coins. Use each zone once, HUD size 12–36 and quoted HEX colors. Invalid placement settings revert to default placement in memory. Other validation failures restore all Blackout defaults.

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
| `ms set <scp> <guards> <scientists> <chaos>` | Classic team sizes |
| `ms scp [096 173]` | Classic SCP list. Omit arguments to clear the list only |
| `ms assign <id> <role> [confirm]` | Reserve by account using the current ID |
| `ms unassign <id>` | Remove a connected player’s reservation |
| `ms info` | Validate counts and assignments |
| `ms clear` | Clear reservations and SCP list, keep sizes |
| `ms reset` | Reset the selected plan, Classic returns to `1 1 1 0` |
| `ms start` | Request the selected round |

**Classic** · `049`, `096`, `106`, `173`, `939`, `guard`, `scientist`, `chaos`, `d`

**Blackout** · `939`, `d`

Use `ms assign 5 939 confirm` only to deliberately override an SCP opt-out. If the player opts out after assignment, confirm again or remove the reservation.

<a id="controls"></a>

## Player Controls

**O** · Toggle **Opt out of SCP**. The lobby choice overrides the native preference for the session. **L** · Toggle **Mute Lobby** to silence other players only for you while waiting. Rebind both in **Server-Specific Settings → ManualSpawn**. O may conflict with admin NoClipFogToggle.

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

<a id="structure"></a>

## Project Structure

```text
Plugin.cs · Adapter.cs · RoundCycle.cs · Plan.cs
LobbyController.cs · LobbySettings.cs · LobbyUi.cs · LobbyVisibility.cs
Modes/
├── GameMode.cs
├── Classic/   ClassicMode.cs · classic.yml
└── Blackout/  BlackoutMode.cs · BlackoutRules.cs · BlackoutItems.cs
               BlackoutLights.cs · BlackoutHud.cs · BatterySpawns.cs
               BlackoutFlashlightVisibility.cs · blackout.yml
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

- **v0.2.0** · Classic and Blackout modules, lobby recovery, 300-second flashlights, coin batteries, SCP-914 card filtering and experimental SCP-939 light filtering.
- **v0.1.1** · Custom lobby HUD, personal controls and SCP confirmation.
- **v0.1.0** · Manual round starts and role planning.
