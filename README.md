# Deep Waters

![Deep Waters](cover.png)

Take the Tidefin offshore, follow moving schools through five regions, and raise Fishing from 10 to 20. A SMAPI expansion for [Valley Skills](https://github.com/UpperMoon0/ValleySkills).

## First trip

Install SMAPI and Valley Skills, then unpack the DeepWaters folder into Mods. Bring any fishing rod to the Beach at Fishing 11 and press **B**. Change BoardKey in config.json to rebind it.

1. Select **Cast**. Click the water or use W/S to set your depth. Start at 8 m. The deeper shadows become reachable at level 12.
2. Choose **Hook** while a fish is gold. Hold Space or the left mouse button to reel. Release during surges or when tension nears the end of the bar. A full tension bar snaps the line. An empty landing bar or 55 seconds ends the fight.
3. **Keep** puts the catch in your backpack. **Release** gives 20% more Fishing XP. Either records the discovery in your field log.
4. On deck, walk with A/D. Open the chart with the cabin or the Chart button. The installed winch casts and the livewell opens when clicked. Tab cycles controls, Enter activates, Esc backs out. Leaving the boat ends that trip and resets the wake trail.

The expedition runs in a dedicated menu at the Beach. Travel spends energy. The game clock follows normal menu behavior. You can always return to shore for free. Each farm gets 15 sites with new currents, schools and a wreck each day. Rain strengthens currents. Each cast costs 5 energy. The rod stays in your inventory and ordinary tackle and bait remain untouched.

## Progression

Fishing 1–10, vanilla professions and Mastery stay with the base game. Valley Skills reads your permanent Fishing XP. Level 11 costs 5,000 more XP after level 10. Each subsequent rank adds 500 to that cost, reaching 87,500 total.

| Fishing | Reward |
| --- | --- |
| 11 | Coastal Waters, 15 m line, engine |
| 12 | 40 m sinker, reinforced hull |
| 13 | Coral Reefs, livewell |
| 14 | Sonar identifies fish and school species |
| 15 | Choose Marine Biologist (+25% offshore XP) or Deep Sea Angler (25% less tension gain) in Skills |
| 16 | Open Ocean, 80 m line, trawl |
| 17 | Power winch speeds reeling and adds a 142 m school in the Open Ocean |
| 18 | Midnight Waters, 160 m line, deck lights for wider hook range here and in the Abyss |
| 19 | The Abyss, 300 m line, daily wreck salvage |
| 20 | Specialization and seasonal leviathans |

Equipment is purchased once per farmer in the shipyard. The livewell holds one matching pair of regular offshore species. It produces one offspring every three days with room for one pending pickup. A trawl nets a minnow on the first successful arrival at each site each day.

### Level 20

Choose a permanent specialization on deck. Marine Biologists can become a Naturalist (daily offspring) or Oceanographer (extra school). Deep Sea Anglers can become a Hunter (free giant bait) or Captain (double trawl yield).

Find **Wake** on the chart. Sail there and use **Track wake** on deck. Follow all three clues in one trip, then sail to the indicated Abyss site. Set the lure to 285 m. The Tidekeeper takes a Lance Marlin in spring or summer. The Frost Maw takes a Beacon Squid in fall or winter. Hooking consumes the bait. Win three consecutive stages and keep or release the giant. Each farmer can record one giant per day.

## Build and checks

Build with the .NET SDK, Stardew Valley 1.6 and SMAPI installed.

    dotnet build -c Release "-p:GamePath=PATH_TO_GAME"

The normal build excludes checks. For a disposable game copy only, build with -p:SandboxChecks=true -p:EnableModZip=false and place a file named run-in-sandbox beside the test DLL. Launch SMAPI with only this build and Valley Skills in an isolated mods directory. The harness starts a temporary farm with saving disabled, runs assertions, captures screens and exits. Read result.txt beside the test DLL. Never distribute the test build.

Version 0.1.0 is a single-player preview. Offshore catches have custom inventory sprites and a separate field log. The boat is a side-view menu with deck movement and fixed equipment positions. Multiplayer, gamepad-only play and compatibility with other Fishing progression providers are unverified. Back up saves before testing or removing mods that supply custom items.
