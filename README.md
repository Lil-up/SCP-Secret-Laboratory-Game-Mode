# ManualSpawn

**English** · [Русский](README.ru.md)

ManualSpawn is a [LabAPI](https://github.com/northwood-studios/LabAPI) plugin for **SCP: Secret Laboratory**. Keep everyone together in a playable lobby, choose how many players join each team, and start the round when your group is ready. Let the plugin draw roles at random or reserve specific roles for individual players.

**Version 0.1.0** · C# · .NET Framework 4.8 · Experimental

## Run a round

Open **Remote Admin** with **M**, select **Text-Based Remote Admin**, and enter one command per line. Only the configured owner can use `ms`.

### Eight players, random roles

```text
ms set 1 2 1 0
ms info
ms start
```

The numbers are **SCPs, guards, scientists, Chaos Riflemen**, in that order. With eight players, this gives you one SCP, two guards, one scientist and four Class-D. Check the counts with `ms info` before starting. The plugin draws the actual roster when you run `ms start`.

### Choose two SCPs and assign one to a player

```text
ms set 2 2 1 0
ms scp 096 173
ms assign 5 096
ms info
ms start
```

Replace `5` with the player's current ID from Remote Admin. That player gets SCP-096 and a random player gets SCP-173. Both use the two existing SCP slots. Skip the `ms assign` line to choose both players randomly.

## Commands

| Command | Effect |
| --- | --- |
| `ms set <scp> <guards> <scientists> <chaos>` | Set team sizes. All remaining players become Class-D. |
| `ms scp 096 173` | Include these SCPs. The plugin fills any remaining SCP slots randomly. |
| `ms scp` | Clear the list of selected SCPs. Individual assignments remain. |
| `ms assign <id> <role>` | Reserve a role for a player. The assignment follows the account. |
| `ms unassign <id>` | Remove one connected player's assignment. |
| `ms info` | Show player count, team sizes, selections and validation errors. |
| `ms clear` | Clear all assignments and SCP selections. Keep team sizes. |
| `ms reset` | Clear selections and assignments and restore `1 1 1 0`. |
| `ms start` | Validate the roster and request a round start. |
| `ms help` | List commands and roles. |

**Role names** are `049`, `096`, `106`, `173`, `939`, `guard`, `scientist`, `chaos` and `d`. Each SCP can appear once. A round needs at least two players on opposing sides. For a two-player game, use `ms set 1 0 0 0`.

Team sizes carry over between rounds while the plugin stays loaded. Each new lobby clears individual assignments and SCP selections. If a player with a reserved role leaves before the start, run `ms clear` and reapply any assignments you want to keep.

## Install from source

The included installer targets **Linux, port 7777**. Run it as the server user. It expects Bash, Git, `ss`, the .NET 10 SDK, NuGet access for the first restore, and an SCP:SL dedicated server with LabAPI under `~/Servers/scpsl`. Start the server once to create the LabAPI folders.

```bash
git clone https://github.com/Lil-up/SCP-Secret-Laboratory-ManualSpawn.git
cd SCP-Secret-Laboratory-ManualSpawn
bash setup.sh
```

The script tests the role planner and builds `bin/Release/net48/ManualSpawn.dll` against your server's assemblies. To run only the planner tests, use `bash setup.sh test`. These tests do not start the game.

After a successful build, enter `exit` in LocalAdmin. Then run the following in the project directory.

```bash
bash setup.sh install
```

Enter the owner's **17-digit SteamID64** without `@steam` when prompted. Start the server again.

```bash
cd ~/Servers/scpsl && ./LocalAdmin 7777
```

Look for `[ManualSpawn] Enabled` and `[ManualSpawn] Lobby locked` in the server log. Join the lobby and run `ms info`.

## Configuration

| File under `~/.config/SCP Secret Laboratory/` | Purpose |
| --- | --- |
| `LabAPI/configs/7777/ManualSpawn/owner.txt` | Owner's SteamID64. Edit it and restart the server to change owners. |
| `LabAPI/plugins/7777/ManualSpawn.dll` | Installed plugin. Stop the server and move this file outside the plugins directory to uninstall. |
| `config/7777/config_gameplay.txt` | The lobby reads `max_players` here. Set `late_join_time: 0` to keep late arrivals out of the initial roster. |

The owner also needs access to Remote Admin. A missing or invalid owner file disables the plugin's lobby controls. The installer leaves gameplay settings unchanged. Port 7777 is also used in the source code, so changing only the installation folder is insufficient for another port.

## Lobby behavior and limits

- Players wait as Tutorial characters at the standard tower spawn. The **WWQ SECRET LAB** broadcast updates the player count about every three seconds. The lobby text and most command responses are in Ukrainian.
- Use `ms start` for a custom roster. Starting a round directly with the game's controls skips roster preparation. If the plugin requests a manual start after `ms start`, enter `forcestart` within 15 seconds.
- The plugin applies the roster on `RoundStarted`. Players may briefly see their original roles. If a selected player disconnects during startup, the game keeps its original assignments.
- If the log reports `No automatic lock`, check the lobby state. The built-in `ll` command toggles the lock. Release a manual lock before using `ms start`.
- Avoid running another lobby or starting-role plugin at the same time. Test the first round with a small group after a server update.
