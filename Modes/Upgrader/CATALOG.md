# Upgrader item catalog

SCP:SL 14.2.9 / LabAPI 1.1.7. All 71 enum values are listed, including two technical exclusions. Prices are game points only. Rarity follows the current price and the thresholds in upgrader.yml.

Native output eligibility additionally requires a registered item and pickup prefab. Conditional assets may be unavailable on a particular server. Ammo output is a 20-round floor pickup by default. Custom keycards can be exchanged as input, but their personalized permission payload is never synthesized. Keycards are protected from the initial loot cleanup.

## Native items

| ItemType | English name | Value | Rarity | Category | Input | Output | Natural map spawn* | Notes |
| --- | --- | ---: | --- | --- | --- | --- | --- | --- |
| `None` | None | 0 | — | technical | No | No | Excluded | Sentinel; no item |
| `KeycardJanitor` | Janitor Keycard | 50 | Uncommon | keycard | Yes | Yes | Protected | Native item |
| `KeycardScientist` | Scientist Keycard | 100 | Uncommon | keycard | Yes | Yes | Protected | Native item |
| `KeycardResearchCoordinator` | Research Coordinator Keycard | 150 | Rare | keycard | Yes | Yes | Protected | Native item |
| `KeycardZoneManager` | Zone Manager Keycard | 200 | Rare | keycard | Yes | Yes | Protected | Native item |
| `KeycardGuard` | Guard Keycard | 230 | Rare | keycard | Yes | Yes | Protected | Native item |
| `KeycardMTFPrivate` | MTF Private Keycard | 300 | Rare | keycard | Yes | Yes | Protected | Native item |
| `KeycardContainmentEngineer` | Containment Engineer Keycard | 350 | Rare | keycard | Yes | Yes | Protected | Native item |
| `KeycardMTFOperative` | MTF Operative Keycard | 420 | Epic | keycard | Yes | Yes | Protected | Native item |
| `KeycardMTFCaptain` | MTF Captain Keycard | 600 | Epic | keycard | Yes | Yes | Protected | Native item |
| `KeycardFacilityManager` | Facility Manager Keycard | 720 | Epic | keycard | Yes | Yes | Protected | Native item |
| `KeycardChaosInsurgency` | Chaos Insurgency Keycard | 550 | Epic | keycard | Yes | Yes | Protected | Native item |
| `KeycardO5` | O5 Keycard | 1000 | Legendary | keycard | Yes | Yes | Protected | Native item |
| `Radio` | Radio | 40 | Common | utility | Yes | Yes | Native | Native item |
| `GunCOM15` | COM-15 | 150 | Rare | firearm | Yes | Yes | Native | Native item |
| `Medkit` | Medkit | 75 | Uncommon | medical | Yes | Yes | Native | Native item |
| `Flashlight` | Flashlight | 25 | Common | utility | Yes | Yes | Native | Native item |
| `MicroHID` | Micro H.I.D. | 2500 | Mythic | special_weapon | Yes | Yes | Removed | Native item |
| `SCP500` | SCP-500 | 800 | Legendary | scp | Yes | Yes | Native | Native item |
| `SCP207` | SCP-207 | 450 | Epic | scp | Yes | Yes | Native | Native item |
| `Ammo12gauge` | 12 Gauge (20) | 90 | Uncommon | ammo | No | Yes | Native | Native item |
| `GunE11SR` | E-11-SR | 650 | Epic | firearm | Yes | Yes | Native | Native item |
| `GunCrossvec` | Crossvec | 350 | Rare | firearm | Yes | Yes | Native | Native item |
| `Ammo556x45` | 5.56x45mm (20) | 55 | Uncommon | ammo | No | Yes | Native | Native item |
| `GunFSP9` | FSP-9 | 250 | Rare | firearm | Yes | Yes | Native | Native item |
| `GunLogicer` | Logicer | 850 | Legendary | firearm | Yes | Yes | Native | Native item |
| `GrenadeHE` | HE Grenade | 220 | Rare | grenade | Yes | Yes | Native | Native item |
| `GrenadeFlash` | Flashbang | 90 | Uncommon | grenade | Yes | Yes | Native | Native item |
| `Ammo44cal` | .44 Caliber (20) | 95 | Uncommon | ammo | No | Yes | Native | Native item |
| `Ammo762x39` | 7.62x39mm (20) | 65 | Uncommon | ammo | No | Yes | Native | Native item |
| `Ammo9x19` | 9x19mm (20) | 35 | Common | ammo | No | Yes | Native | Native item |
| `GunCOM18` | COM-18 | 220 | Rare | firearm | Yes | Yes | Native | Native item |
| `SCP018` | SCP-018 | 700 | Epic | scp | Yes | Yes | Native | Native item |
| `SCP268` | SCP-268 | 950 | Legendary | scp | Yes | Yes | Native | Native item |
| `Adrenaline` | Adrenaline | 175 | Rare | medical | Yes | Yes | Native | Native item |
| `Painkillers` | Painkillers | 35 | Common | medical | Yes | Yes | Native | Native item |
| `Coin` | Coin | 10 | Common | utility | Yes | Yes | Native | Native item |
| `ArmorLight` | Light Armor | 125 | Uncommon | armor | Yes | Yes | Native | Native item |
| `ArmorCombat` | Combat Armor | 300 | Rare | armor | Yes | Yes | Native | Native item |
| `ArmorHeavy` | Heavy Armor | 600 | Epic | armor | Yes | Yes | Native | Native item |
| `GunRevolver` | Revolver | 450 | Epic | firearm | Yes | Yes | Native | Native item |
| `GunAK` | AK | 500 | Epic | firearm | Yes | Yes | Native | Native item |
| `GunShotgun` | Shotgun | 680 | Epic | firearm | Yes | Yes | Native | Native item |
| `SCP330` | SCP-330 Candy Bag | 250 | Rare | scp | Yes | Yes | Native | Output contains one standard candy |
| `SCP2176` | SCP-2176 | 380 | Rare | scp | Yes | Yes | Native | Native item |
| `SCP244a` | SCP-244-A | 425 | Epic | scp | Yes | Yes | Native | Native item |
| `SCP244b` | SCP-244-B | 425 | Epic | scp | Yes | Yes | Native | Native item |
| `SCP1853` | SCP-1853 | 380 | Rare | scp | Yes | Yes | Native | Native item |
| `ParticleDisruptor` | Particle Disruptor | 3500 | Mythic | special_weapon | Yes | Yes | Removed | Native item |
| `GunCom45` | COM-45 | 900 | Legendary | firearm | Yes | Yes | Native | Native item |
| `SCP1576` | SCP-1576 | 220 | Rare | scp | Yes | Yes | Native | Native item |
| `Jailbird` | Jailbird | 4000 | Exclusive | special_weapon | Yes | Yes | Removed | Native item |
| `AntiSCP207` | Anti-SCP-207 | 500 | Epic | scp | Yes | Yes | Native | Native item |
| `GunFRMG0` | FR-MG-0 | 3000 | Mythic | firearm | Yes | Yes | Removed | Native item |
| `GunA7` | A7 | 750 | Epic | firearm | Yes | Yes | Native | Native item |
| `Lantern` | Lantern | 45 | Common | utility | Yes | Yes | Native | Native item |
| `SCP1344` | SCP-1344 | 800 | Legendary | scp | Yes | Yes | Native | Native item |
| `Snowball` | Snowball | 15 | Common | seasonal | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `Coal` | Coal | 20 | Common | seasonal | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `SpecialCoal` | Special Coal | 200 | Rare | seasonal | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `SCP1507Tape` | SCP-1507 Tape | 350 | Rare | seasonal | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `DebugRagdollMover` | Debug Ragdoll Mover | 0 | — | technical | No | No | Excluded | Developer tool; excluded |
| `SurfaceAccessPass` | Surface Access Pass | 250 | Rare | keycard | Yes | Yes | Protected | Native item |
| `GunSCP127` | SCP-127 | 1200 | Legendary | firearm | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `KeycardCustomTaskForce` | Custom Task Force Keycard | 450 | Epic | keycard | Yes | No | Protected | Requires native card customization; input only |
| `KeycardCustomSite02` | Custom Site-02 Keycard | 400 | Epic | keycard | Yes | No | Protected | Requires native card customization; input only |
| `KeycardCustomManagement` | Custom Management Keycard | 700 | Epic | keycard | Yes | No | Protected | Requires native card customization; input only |
| `KeycardCustomMetalCase` | Custom Metal Case Keycard | 800 | Legendary | keycard | Yes | No | Protected | Requires native card customization; input only |
| `MarshmallowItem` | Marshmallow | 20 | Common | seasonal | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `SCP1509` | SCP-1509 | 1700 | Legendary | scp | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |
| `Scp021J` | SCP-021-J | 250 | Rare | seasonal | Yes | Yes | Native | Conditional: only if registered with a valid pickup prefab |

* Default initial-map policy. The configurable natural value limit is 2000. Native source generation and starter inventories otherwise remain unchanged.

## Custom items

| ID | English name | Base | Value | Rarity | Ability | Duration (s) | Cooldown (s) | Amount |
| --- | --- | --- | ---: | --- | --- | ---: | ---: | ---: |
| `super_medkit` | Super Medkit | `Medkit` | 600 | Epic | Full heal | 0 | 0 | 100 |
| `energy_shot` | Energy Shot | `Adrenaline` | 700 | Epic | Unlimited stamina | 30 | 0 | 0 |
| `ghost_light` | Ghost Light | `Flashlight` | 750 | Epic | Hidden from SCP-939 | 0 | 0 | 0 |
| `lucky_coin` | Lucky Coin | `Coin` | 790 | Epic | Next risky upgrade bonus | 0 | 0 | 10 |
| `stunner` | Stunner | `GunCOM15` | 1200 | Legendary | Immobilize SCP | 5 | 60 | 5 |
| `regeneration` | Regeneration | `Painkillers` | 1400 | Legendary | HP per second | 60 | 0 | 2 |
| `skeleton_key` | Skeleton Key | `KeycardJanitor` | 1500 | Legendary | Open door or lock with K | 15 | 30 | 3 |
| `flash_shield` | Flash Shield | `GrenadeFlash` | 1800 | Legendary | Damage protection | 5 | 0 | 0 |
| `vampire_rifle` | Vampire Rifle | `GunE11SR` | 3000 | Mythic | Heal percent of damage dealt | 0 | 0 | 20 |
| `phantom` | Phantom | `SCP268` | 3500 | Mythic | Invisibility | 20 | 90 | 0 |
| `second_life` | Second Life | `SCP500` | 3900 | Mythic | Survive lethal damage | 0 | 0 | 50 |
| `dragon_lore` | Dragon Lore | `GunRevolver` | 5000 | Exclusive | Powerful shot | 0 | 10 | 300 |
| `zeus` | Zeus | `MicroHID` | 6500 | Exclusive | Extra finite energy capacity | 0 | 0 | 1 |
| `immortality` | Immortality | `SCP500` | 8000 | Exclusive | Damage protection | 15 | 0 | 0 |
| `midas_touch` | Midas Touch | `Coin` | 10000 | Divine | Guaranteed upgrade up to x5 | 0 | 0 | 5 |
| `insurance` | Insurance | `Coin` | 900 | Legendary | Protect another item on failure | 0 | 0 | 0 |

All custom entries are upgrade inputs and outputs by default and have natural_spawn disabled. A zero duration, cooldown or amount marks a characteristic that does not apply to that item.
