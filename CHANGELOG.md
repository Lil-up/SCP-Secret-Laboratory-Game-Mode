# Changelog

Development history of **ManualSpawn** for SCP Secret Laboratory — Game Modes. Versions below describe the local development milestones reflected in the source and documentation. They are not dated GitHub Releases. The current target is SCP:SL 14.2.9 with LabAPI 1.1.7 before any future compatibility updates.

## v0.5.0-beta.1 — Upgrader (experimental)

### Added

- Upgrader, a fourth selectable mode extending Classic.
- Complete ItemType catalog, configurable prices and rarity thresholds, 16 serial-bound custom item definitions.
- SCP-914 held-item economy (Rough, Coarse, 1:1, Fine, Very Fine), two-item budgets, Mystic weighted multipliers, Burnout, Jackpot, Insurance, Lucky Coin and Midas Touch.
- Personal value and ability HUD, upgrade animation, global result announcements and round statistics.
- Configurable natural loot filter and additional 600 seconds before LCZ decontamination.
- YAML validation against the local game enum, economy simulations and transaction, ability and lifecycle regression tests.

### Changed

- Classic-based role management is reusable by Upgrader. Other modes retain their own lifecycles.
- Output firearms are emptied on first acquisition to prevent free reloadable ammunition. Floor delivery handles category limits and overflow.
- Multilingual documentation and changelog cover the accumulated development milestones.

### Fixed

- The server deduplicates a processing player's transaction, validates the held serial and ownership, and stages outputs before removing the input.
- The test fixture uses a fixed allowed lighting interval for scripted Zombie Apocalypse timestamp assertions. Production timing remains random.

### Removed

- None.

### Known Issues

- Upgrader requires live testing of SCP-914 teleportation and pickup delivery, the roulette HUD, keybinds, item effects and the native warhead/decontamination timing.
- Seasonal or conditional items require registered prefabs. Technical types and synthetic personalized-keycard outputs are excluded.
- Ghost Light equip correction can briefly flash. Phantom uses native visibility, Stunner targets physical SCPs and Zeus has a native meter plus a finite reserve.
- The default Jackpot creates high expected return on cheap inputs. No probability changes have been applied.

## v0.4.0-beta.1 — Facility Support (experimental)

### Added

- Optional Blackout expansion with Operator, Engineer, Supplier, Electrician and Medic.
- SSS role selection, per-role cooldowns and initial roster-based physical slot limits.
- Private support voice, checkpoint and generator assistance, batteries, temporary lighting, recharging, healing, shared revival and Last Chance.
- Operator recontainment and guarded remote elevator commands.

### Changed

- Physical helpers are Scientists and do not enter the living Class-D count or Last Survivor calculations. The support master switch defaults to false.

### Fixed

- The mode restores its resources and removes support-specific SSS entries, ability state and voice routes on cleanup.
- A failed role assignment releases its reservation. A failed revival does not spend the shared revival.

### Removed

- None.

### Known Issues

- The SCP-079 role, client map tracking, native Overcharge callbacks, SSS in Spectator, global playback channel and safe ragdoll revival need live verification.
- Native SCP-079 map indicators cannot be independently hidden with the private tracking HUD switch. If necessary, disable Operator independently.

## v0.3.3 — Elevator and voice fixes

### Added

- Gate A and Gate B surface elevator locks until three distinct completed Emergency Power Station activations.
- Per-recipient team voice for zombies globally and proximity voice to/from Class-D within 18 m by default.

### Changed

- Blackout generator progress uses confirmed completion events. Administrative landing locks are preserved when power is restored.

### Fixed

- Early surface access cannot award a Blackout escape or escape role change.
- Forced Engaged flags without native generator completion no longer count toward escape.

### Removed

- Raw Engaged-only progression.

### Known Issues

- Exterior panel feedback depends on the current Mirror interaction command. Real client voice playback needs verification.

## v0.3.2 — Blackout balance

### Added

- Generator Weakening, Proximity Detector and Last Survivor.
- Configurable station speed and attack multipliers, proximity pulse intervals and survivor bonuses.

### Changed

- Low battery and proximity effects use one flashlight pulse mechanism. The last survivor drains the battery at half the normal rate.

### Fixed

- The current generator speed penalty remains after Stunner immobilization. Per-player effects are cleared on round transitions.

### Removed

- None.

### Known Issues

- Partial SCP-939 hearing distance reduction is unavailable through a common server API. Hearing remains native.
- Stamina recovery uses a per-player native curve. Movement, pulse timing and light filtering need real-client tests.

## v0.3.1 — Blackout Stunner

### Added

- A configurable fraction of Class-D receives registered COM-15 Stunners with serial-bound charges and cooldowns.
- Zero-damage hitscan, immobilization, attack blocking and status HUD.
- Sequential two-charge recovery by default and charge persistence during transfers.

### Changed

- Only registered Stunner serials are exempt from Blackout's firearm filter.

### Fixed

- Repeated hits refresh the stun deadline. Role transitions and round cleanup release movement locks.

### Removed

- None.

### Known Issues

- Native dry-click handling, hitboxes, lunge prediction, effect cleanup and client HUD need live testing.

## v0.3.0 — Zombie Apocalypse

### Added

- Third game mode with preparation, player-controlled SCP-049-2, private infection progress, SCP-500 treatment and shared zombie respawn waves.
- Infection symptoms available through native effects, extra SCP-500 placement, timed outages, friendly fire among humans and automatically timed warhead.
- Personal escape outcomes and round control.

### Changed

- Mode-specific role selection supports initial zombie opt-out. Infections later in the round are independent of that preference.

### Fixed

- Role, infection, cure and wave states are reset between rounds.

### Removed

- None.

### Known Issues

- Cough and heartbeat were omitted. Native effects, voice, isolation, spawn clearance and warhead timing require in-game validation.

## v0.2.0 — Game Modes and Blackout

### Added

- Mode registry, Classic and Blackout, manual selection and mode-specific YAML.
- Battery-powered flashlights, coin recharge, extra battery placement, generator-based lighting and evacuation, custom inventory filtering and outcome HUD.
- Experimental per-recipient SCP-939 flashlight visibility filtering.

### Changed

- Blackout uses native Emergency Power Stations and standard keycard recipes in SCP-914, with a 300-second default held-lit flashlight duration in the final v0.2.0 implementation.
- Class-D find keycards and equipment on the map.

### Fixed

- Lobby recovery after round endings and forced restarts, elapsed-time flashlight drain and battery persistence after dropping.

### Removed

- Starting keycard grants, all-item SCP-914 processing in Blackout and the earlier unrestricted light state distribution for filtered held flashlights.

### Known Issues

- Native map generation and safe extra item placement may produce a logged shortfall. Filtered flashlight equip can briefly flash on real clients.

## v0.1.1 — Lobby UI and role management

### Added

- Automatic server name, configurable lobby HUD, player count, personal SCP opt-out and Mute Lobby.
- Server-Specific Settings and user-remappable default O/L keys.
- Explicit admin confirmation when assigning SCP to an opted-out player.

### Changed

- Native waiting UI is hidden through Mirror observer management where available. The lobby HUD clears as the round starts.

### Fixed

- Removed duplicate waiting notices and restored native observer visibility and voice/protection state during transitions.

### Removed

- Experimental native StartRound repositioning and scaling.

### Known Issues

- If native panel hiding fails, the plugin retains the standard interface. Other plugins can conflict with hint or settings layout.

## v0.1.0 — ManualSpawn

### Added

- Physical Tutorial lobby with protection, automatic-start blocking, owner-only manual start, role counts and manual or random role assignment.

### Changed

- None.

### Fixed

- None recorded for this initial milestone.

### Removed

- None.

### Known Issues

- The installer and private ownership lookup currently target Linux, port 7777.
