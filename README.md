# Prospector Plus

**StellarDrive Demo · v4.2.10 · Reaper954**

Build a Mining Upgrade Station and spend iron and glass to improve your handheld laser and carry more ore. Each branch has its own progression. With normal pricing enabled, the first tier in each branch costs 5 iron.

![Preview render of the Mining Upgrade Station](assets/StationPreview.png)

## Upgrading from Rich Mining

Close the game and move **RichMining.dll** out of the Mods folder before installing **ProspectorPlus.dll**. Keep your existing preferences. Your placed stations and upgrade levels carry over. Never load both DLLs together.

## Install on Windows

1. Back up your world and close the game. The development setup uses StellarDrive Demo 0.8.3, [MelonLoader](https://github.com/LavaGang/MelonLoader/releases) 0.7.3 (Mono) and [SDModKit](https://jollyname.dev/mods/01a21e22-f7f2-76cc-b603-ddc6ad644f28) 1.3.3. Install both dependencies first.
2. Get **ProspectorPlus.dll** from [Releases](https://github.com/Reaper954/ProspectorPlus/releases). Put it in the game's `Mods` folder beside `SDModKit.dll`. Alternatively, extract **ProspectorPlus.zip** into the game directory. Use one method and keep only one copy of the mod.
3. Launch the game. Look for **Prospector Plus v4.2.10** in `MelonLoader/Latest.log`. If upgrading from a previous build, replace the old DLL while the game is closed.

Avoid running Krunk's Upgrade Table alongside this mod. Both change mining rewards and laser behavior.

## Use the station

Open **Build → Parts** and look near the Research Table. The station normally costs 10 iron. Place it, face the console and use **Interact** (default F). The station opens the menu. There is no F6 shortcut.

| Branch | Starting value | Maximum | Increase per purchase |
| --- | ---: | ---: | --- |
| Laser speed | 1.5× | 5× | 0.5× |
| Material yield | 1.5× | 10× | 0.5× |
| Beam reach | 10 m | 50 m | 5 m |
| Stack capacity | 20 | 255 | 20 until 240, then 15 |

Click a tier to inspect it in the right panel. Buy tiers in order. Grey tiles are locked. Use the Activate button to switch between unlocked speed, yield and reach levels. Stack capacity always uses the highest purchased tier.

Use ↑ and ↓ to change branches, ← and → to change the active tier, and the Close button to leave the station. The purchase panel counts your backpack and toolbar together. A receipt shows the combined totals before and after payment.

- The first five upgrades in each branch cost iron alone. Glass enters the recipe at the sixth purchase.
- At 1.5× yield, two one-iron drops give three iron in total. Half-units carry forward per material until you leave the world. A single drop caps at 255. Recycling receives no bonus.
- Stack upgrades affect eligible solid materials in the host's inventory and toolbar. They do not upgrade containers, tools, gases or liquids.

### Free upgrades

As the host, press F2 in a world to make station upgrades free. Press F2 again to restore normal costs. Unlock tiers in order. The game starts in paid mode, and free unlocks save like other upgrades.

## Saves and compatibility

Progress is shared across worlds on this installation through the `RichMiningTree` section of `UserData/MelonPreferences.cfg`. Purchases require solo play or the local host. Multiplayer synchronization and dedicated servers are unverified. The station uses part ID 4819.

Before uninstalling, back up your saves and preferences, remove placed stations and split large stacks back to the game's normal limits. Save, quit, then remove `Mods/ProspectorPlus.dll`. Keep the backup until you've verified the world loads.

If the station is missing, check the log for SDModKit loading, the station registration and any conflicting part IDs. When reporting a bug, include the game and mod versions, steps to reproduce and only the relevant log lines. Remove personal details first.

## Build and test

Use Windows PowerShell or PowerShell 7 with the 64-bit .NET Framework 4 compiler and the dependencies installed in the game directory. From the repository root run

```powershell
.\Build.ps1 -Test
```

For another Steam library, use `.\Build.ps1 -GameDir 'D:\SteamLibrary\steamapps\common\StellarDrive Demo' -Test`. The script extracts the mesh and base color from the bundled GLB, embeds them, then compiles `build/ProspectorPlus.dll`. Tests simulate inventory transactions, including insufficient materials and incorrect charges. Local test dependencies stay under `build/tests`. Distribute only the mod DLL.

## Credits and license

Prospector Plus by Reaper954. Inspired by Krunk’s Upgrade Table. The station uses the StellarDrive mining laser mesh with custom colors and hazard markings. The bundled station GLB is used for builds. To regenerate it, run node Station.cjs "<path to MiningLaser.glb>" with Node.js 22 or later.

The Prospector Plus code is licensed under [GNU GPL version 3 only](LICENSE). The underlying mining laser mesh, StellarDrive and the separately installed dependencies belong to their respective creators. This independent community mod is provided without warranty.
