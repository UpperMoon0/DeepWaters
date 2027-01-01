# Deep Waters

![Deep Waters](cover.png)

Take the Tidefin offshore, follow feeding bands through five regions, and raise Fishing from 10 to 20. A SMAPI expansion for [Valley Skills](https://github.com/UpperMoon0/ValleySkills).

**[Download on CurseForge](https://www.curseforge.com/stardewvalley/mods/deep-waters)** · [First trip](#first-trip) · [Sea chart](#sea-chart) · [Co-op](#overnight-expeditions-and-co-op)

## Aboard the Tidefin

![A farmer aboard the Tidefin with the cabin, sonar and fishing gear on deck](assets/lesson-deck.png)

Walk aboard at Willy’s pier. The table inside the cabin opens the sea chart. Once you reach your fishing grounds, set your line depth and cast straight from the deck.

## Fishing Field Notes

With [Valley Skills 0.1.0](https://github.com/UpperMoon0/ValleySkills) or later, select **Skills > Fishing > Notes**. Press N with Fishing selected or use Y on a controller. Each farmer discovers the 38 lessons independently through Fishing ranks and first encounters. The 98 replayable frames show the actual game, from fishing letters and construction to co-op cargo, livewell breeding and tracking wakes. Pause or step through a demonstration to study a particular control.

Cast in moving water for the current lesson. Visit each region to record its fishing grounds. Reaching Fishing 20 alone does not reveal the final encounter. On existing saves, revisit the relevant place or repeat an action to discover newly added notes.

## Rare fish at Fishing 10

Willy writes at Fishing 10 with a lead in the Secret Woods and an invitation to the pier. Sandy writes once the bus is repaired, and the Wizard writes after the swamp guard leaves. Each farmer gets one tip at a time. Read the previous letter to receive another on a later morning. Revisit letters in Collections. Fish directly in these waters, even before unlocking the boat. The three species use the native fishing bar. Catching them is optional for vanilla collection completion.

| Fish | Where and when | Difficulty | Base price | How to land it |
| --- | --- | ---: | ---: | --- |
| Mirage Veil | Desert, northwest pond, 10 am to 6 pm | 108 | 3,200g | Follow the fully opaque fish. One reflection becomes two at 50% progress. Only the real one counts. |
| Bramble Pike | Secret Woods pond, 6 am to noon | 96 | 2,650g | The pike coils backward for 0.3 seconds, then lunges in the direction of the green arrows over 0.2 seconds. Start moving when the arrows appear. |
| Wickfin | Witch’s Swamp, 6 pm to 2 am, after the henchman leaves | 112 | 3,800g | A blue flame warns that your green bar will contract by 30%. Keep the fish centered until the bar recovers. |

All three appear in every season at permanent Fishing 10 or above. The base spawn roll is 12%, or 20% with a Curiosity Lure, before other catch selection rules. Training rods are excluded. Each species stops biting for that farmer after a successful catch until the next day. Misses have no daily limit.

## First trip

Install SMAPI and Valley Skills, then unpack the DeepWaters folder into Mods. Once any farmer reaches permanent Fishing 10, the shipyard unlocks permanently for the entire farm. Any farmer can walk east on the pier outside Willy's Fish Shop and contribute, regardless of individual Fishing level. Use the anchor sign beside the lamp to see the current stage and confirm a delivery. Each payment takes up to the amount still needed from your backpack or wallet. Partial payments carry over. The work float holds plans and lumber until the first stage is ready.

| Stage | Delivery | Nights | Visible when complete |
| --- | --- | ---: | --- |
| Hull | 400 Wood, 150 Hardwood, 15 Iron Bars | 3 | Exposed framing |
| Cabin | 250 Wood, 50 Hardwood, 15 Refined Quartz, 10 Gold Bars | 3 | Wheelhouse with a green roof |
| Engine | 5 Battery Packs, 15 Iron Bars, 5 Iridium Bars | 2 | Smokestack and portholes |
| Final assembly | 100,000g | 2 | Flag, life rings and boarding plank |

Once a delivery is complete, check the sign again to stock the following stage while work continues. Each phase starts automatically once its supplies and the previous phase are complete. Fund everything on Spring 1 and the Tidefin launches on Spring 11. The sign shows the next completion date, then the launch date when fully funded. A build already underway under the original agreement keeps its old materials, price and one-night stages. Existing ships are unaffected. Your first boarding after launch gets a brief christening from Willy without interrupting play.

Once the boat is complete, walk east onto its gangplank to board the shared Tidefin deck, regardless of personal Fishing level or whether you carry a rod. You can also interact with the gangplank. While docked you can fish in local Beach waters, use the cabin, sleep, pack fish and manage installed equipment. Walk west off the gangplank to return to the pier.

Offshore, the water changes color by region. The Tidefin rocks gently as waves pass the bow. Select **Boat motion** along the bottom of the ship menu to switch between Low and Off. Off holds the deck, docked boat and menu preview steady while the water and spray continue moving. Each farmer has their own setting. Cabin windows glow at dusk as the deck cools to moonlight. The docked hull uses the same weather and lighting pass on both sides of the gangway. Boarding and entering the cabin keep the Beach soundtrack and the deck still looks out over the Beach water. Sunny Harbor starts only when you set sail, loops on deck and in the cabin using the game's music volume, and yields to the Beach when you return. The custom wave and hull sounds use the game's ambient volume slider and soften while you reel in a fish.

There is one Tidefin per farm. Everyone sees the same construction stages and completed boat, contributes to the same construction stages and shares installed equipment. Existing completed boats and equipment are merged on load. The pier closes during the Night Market and festivals. Clear crab pots or other obstructions from the berth to let the boat dock.

1. Pick a fish on the chart before sailing to set its offshore depth. To fine-tune it at sea, choose **Ship menu** and then **Depth**. Click in the water, drag the lure, or use W/S. The brass pointers mark your line depth. The illuminated band widens with the current. Dark water below the dotted limit is beyond your line. Gold marks the most likely catch with steady aim. Without Sonar the three silhouettes have relative bars only. Sonar names them and shows steady-aim bite percentages.
2. Walk up the gangway at port, or select **Fish on deck** from the ship menu to return to the deck. Use your fishing rod exactly as you would at the Beach. Charge your cast, wait for the bite, hook the fish and keep the green bar behind it. Stardew handles energy, timing, bait, tackle, treasure, quality, perfect catches and the inventory handoff.
3. Use the door under the cabin lantern to enter the wheelhouse. Use the oak table with the model ship for navigation, equipment and depth controls. Walk through the south doorway to return to the deck. Tab cycles menu controls, Enter selects and Esc backs out.
4. Each landed offshore species enters your field log and earns research XP in addition to ordinary Fishing XP. **Release one** lets you return one matching fish from your backpack for another 20% of the research XP. This option lasts until the next catch or departure.

In **Line depth**, look for five matching fish swimming together at today's school depth. Hover over the group for the +22% weight bonus and current requirements. A dim group is unavailable. No Sonar is needed for this hint. Gold marks the best predicted bite, which may be a different species.

Each of the five regions has one fishing spot. Each regular pool has ten species, including three regional fish, visitors from other regions and vanilla ocean species. The offshore rules can differ from shore fishing. Check [FishingPools.cs](FishingPools.cs) for every condition. The daily current and favored school change each morning.

**Today’s school** on the chart identifies one favored species per unlocked region, with its preferred depth and conditions. The blue three-fish mark stays distinct from the green selection check and gold best bite. Scroll the catch list and hover the marked fish or focus it with the arrow keys or D-pad. No Sonar is needed. A favored species gets **22% more weight**, not 22 extra percentage points, in the normal bite roll. It still needs the right season, weather, time, rod and line length. Check **Reading schools** in the Fishing Field Notes after inspecting the chart at Fishing 11. Rain strengthens currents. A training rod or a short line can bring up seaweed when the fish is out of reach.

### Reeling offshore

![A farmer reels in a fish from the Tidefin using the fishing bar](assets/lesson-cast.png)

Keep the fish inside the **bright center** for full reel speed. The **pale edges** still earn 35% progress but ignore hazards. The bright section is 96 pixels tall and shifts toward the ends of the track so you can reach fish hugging the surface or bottom. Every two pixels of bar size above 176 add one pixel offshore. A 256-pixel bar becomes 216. Fishing on land or at port is unchanged.

A mine, jellyfish or whirlpool can show up while you reel in any fish offshore. Watch the pointer on the left. When a fish or treasure crosses the hazard, its icon moves aside so you can still see the target. Each warning lasts half a second before the hazard becomes active. Move just the bright center away from the pointer to avoid the effect. Your first encounter unlocks **Reeling hazards** in Fishing Field Notes.

* **Mine** ticks while covered. A full fuse costs the catch and consumes bait and tackle as on a normal escape. Move off it to cool the fuse twice as fast as it fills.
* **Jellyfish** slows progress toward landing the fish, up to a full stall.
* **Whirlpool** pulls the green bar toward the middle. Counter it with your usual press or release.

Fish below difficulty 45 get no hazards. Above that threshold the chance rises from 12% to 60% at difficulty 100, then stops increasing. A fishing blessing reduces effective difficulty. Difficulty 45–77 allows one hazard, 78–94 up to two, and 95 or higher up to three. They come one at a time and a quick catch can skip later ones. The fuse shortens from about 2.4 to 1.3 seconds. The odds apply only to offshore casts.

### Offshore prices and difficulty

Base prices exclude quality, professions and the Ship Bin premium. Offshore species are tuned for repeat catches and the 25% Ship Bin premium. For example, a Vault Lobster pays 700g through the bin at difficulty 105, compared with 700g for a normally shipped vanilla Lava Eel at 90. Visiting vanilla fish keep their usual difficulty. Movement style and special moves also affect difficulty.

| Fish | Base price | Difficulty | Special move |
| --- | ---: | ---: | --- |
| Spray Minnow | 100g | 65 | |
| Copper Mullet | 140g | 71 | |
| Bell Crab | 180g | 76 | |
| Sunstripe | 160g | 75 | |
| Rose Seahorse | 200g | 80 | |
| Mosaic Ray | 240g | 85 | |
| Skipfin | 240g | 85 | |
| Lance Marlin | 300g | 89 | |
| Crown Tuna | 360g | 92 | |
| Moon Jelly | 320g | 90 | |
| Beacon Squid | 380g | 94 | |
| Starjaw | 440g | 98 | |
| Ghost Ribbon | 400g | 96 | Faint echoes trace its previous positions. Follow the solid fish. |
| Ember Nautilus | 480g | 101 | Swings away and returns to its starting depth. |
| Vault Lobster | 560g | 105 | Pinches both ends of the bar twice. |
| Tidekeeper | 5,000g | 110 | A swell pushes the bar one way, then reverses. |
| Frost Maw | 6,000g | 120 | Ice dampens bar speed. Start moving early. |

### Current and line drift

Offshore, choose your depth and watch the **moving green band** while you wait for a bite. This is your feeding zone for the cast, not the daily bonus species. The top arrow shows the current. Follow the lower arrow with short taps of A/D, Left/Right or the D-pad. Holding too long pulls the line through the band and out the other side. Keel plates reduce the current by one step. Calm water and fishing at the pier need no steering.

**Aim** measures how well you stayed with the band over the last three seconds of the cast (or since splashdown for shorter casts). Green gives full credit, amber gives partial credit and outside gives none. The score freezes at the bite. It is not a catch percentage. With perfect aim you get the normal bite roll. At zero aim, 74% of bites instead come from ordinary eligible fish in the region. You can still catch a rare fish, but a late tap or extra depth won’t cancel sustained drift.

The **Now** reading shows the depth of your lure. A taut line lifts it by up to about 12% in a storm even if the visible float is pressed against the hull. Your selected depth does not change. Each player steers independently. The first offshore cast in moving water unlocks **Ocean currents** in Fishing Field Notes at Fishing 11. Reeling uses the usual fishing bar.

### How depth affects a bite

![Five orange fish cluster in the highlighted band near 20 metres](assets/lesson-depth.png)

Each eligible fish has a preferred depth. Its chance rises smoothly as the line approaches that depth, with a small bonus for the nearest species. Current broadens the range. Every active fish within your line limit retains a chance, even at a different setting. Time, weather, season and rod restrictions still apply. Targeted bait multiplies the matching species’ weight by six before the odds are calculated. A prepared leviathan encounter at 285 m still takes priority.

| Region | Examples of returning ocean species |
| --- | --- |
| Coastal Waters | Herring, sardine, halibut, flounder |
| Coral Reefs | Tilapia, sea cucumber, pufferfish |
| Open Ocean | Albacore, tuna, squid |
| Midnight Waters | Midnight squid, spook fish, super cucumber |
| The Abyss | Blobfish, spook fish, midnight squid |

## Cabin layout

The cabin uses the same interior tiles, walls, flooring and furniture system as a farmhouse. The host furnishes the cabin once per save. Furniture you take or move stays that way. The navigation table stays fixed. The crew can pick up the **Ship Bin** and place it on two adjacent floor tiles inside the Tidefin cabin only. Moving the bin leaves all packed fish in the shared hold. To upgrade an old blue station chest, leave it empty in its original spot (11, 7) until morning. It will turn into a Ship Bin.

## Sea chart

![The sea chart shows the Tidefin between the pier, reef, lighthouse and wreck](assets/lesson-map.png)

Walk aboard at the pier and use the model ship in the cabin to open the chart. Hover over the flags or landmarks for names. Pick a region and confirm the crossing. Anyone aboard can set the course. Only the player who starts the crossing spends stamina. The chart shows the total by the lightning bolt. Returning to Stardew Valley is always free. The whole crew travels together. New passengers can board only at port. Select **Return to port** or the home pier to confirm returning the crew and selling the catch. Choose **Ship menu** for gear, line depth and the field log.

### Reading the chart

Use the region arrows or Left and Right on the keyboard or D-pad. Scroll with the wheel, drag the handle, or click the track to page through the fish. Up and Down select a reachable fish and keep it in view. Enter or controller A focuses the sail button, then a second press confirms. Esc or B opens the ship menu. Y opens the return prompt.

### Plan a multi-day voyage

| From port | Energy | With bronze propeller |
| --- | ---: | ---: |
| Coastal Waters | 60 | 50 |
| Coral Reefs | 100 | 70 |
| Open Ocean | 140 | 90 |
| Midnight Waters | 180 | 110 |
| The Abyss | 220 | 130 |

Every departure includes 40 energy for launching. Sailing costs 20 plus 40 per region deeper, or 10 per region shallower, following the order above. The bronze propeller halves the sailing portion, not the launch. The sailor starting a crossing needs more energy than the fare. There is no shared stamina pool or daily travel limit. The trip home is free even if everyone is exhausted.

**Sleep in the cabin at sea** to wake in the same region without paying again. Offshore crossings get 10% cheaper per night, up to 30% after three nights. A one-region trip deeper costs 60, then 54, 48 and 42 energy on successive days before the propeller. The game rounds the final cost up once. The crew keeps the discount even when someone else takes the helm until returning to port. Nights spent docked don't count.

The wave, sounding weight and lightning bolt show current strength, maximum depth and travel energy. Dim portraits indicate fish unavailable in this season, time or weather. Red depths exceed your line length. Sonar identifies targets on the depth sounder.

### Editing the chart

Edit [assets/chart.json](assets/chart.json) and restart the game. The map uses a 672 by 444 canvas with its origin at the top left.

- The upper strip comes from the installed world map at runtime. The Tidefin marker sits on the east end of the Fish Shop pier when departing and moves to the current site at sea. The source rectangle in ChartLayout.Coast uses the vanilla Beach coordinates.
- Each character in **Water** selects a color from **Palette**, starting at 0. Keep all rows the same length. The renderer blends the boundaries and adds pixel-scale ripples.
- **Landmarks** are drawn in list order. Add a transparent PNG named `assets/map-<sprite>.png` and a row with its sprite name, top-left X and Y, Width, Height and Area. One sprite pixel spans three layout units. The original sprite definitions are in [tools/chart-art.cjs](tools/chart-art.cjs). To rebuild them, run `node tools/chart-art.cjs` with pngjs installed. Multiple landmarks can link to one area. Use area -1 for the return port.
- **Regions** sets one pin center per area. **Port** sets the pier route origin. Labels, route dots, player position and hitboxes follow these coordinates. IDs 0 through 4 follow the order in Sea.cs. Adding a new playable region also requires its gameplay data, unlock and fish pool.

## Overnight expeditions and co-op

Install matching versions of Deep Waters and Valley Skills on the host and each client. The completed Tidefin is open to every farmer, including passengers without a rod. Walk aboard the gangplank at Stardew Valley port; no menu or course selection is necessary. The shared deck and cabin are fully usable while docked. Boarding order doesn’t matter. Anyone can use the helm and install unlocked fittings. Everyone physically aboard, including cabin occupants, sails together; farmers on shore are not passengers. Finish casts, sleep prompts and pending cargo transfers before departure. Return to port keeps the same passengers aboard while settling the old voyage, and each can walk off independently. New passengers cannot board offshore. If every sailor leaves or disconnects at sea, the ship automatically returns and settles accepted cargo, including departed sailors’ shares. Previously saved crew have bounded reconnect/resume handoffs. Farm-wide region and fitting unlocks remain shared; line depth, catches, professions and special encounters remain individual.

* Sleep in the bed to spend the night offshore. Normal farm sleep rules apply to everyone, including players on shore. The crew wakes in the cabin with the same region and cargo. Schools and currents refresh daily.
* The Ship Bin shows your cargo above your backpack. Click to transfer a stack in either direction, or right-click to move one. Use the wheel, Page Up/Down or the scrollbar. Each fisher starts with 120 cargo slots, with extra rows added as needed. Crew cargo shows everyone's deposits. You can retrieve your own stacks in any order. **Fish still in the Ship Bin sell on return or when the last sailor leaves or disconnects, even if the boat never sailed.** Take back any fish you want to keep before then. The sale price is recorded when packed. The Ship Bin adds **25% to every shippable raw fish** after quality, professions and farm margin, rounded down per fish. Vanilla fish, inland rares, livewell offspring and fish brought aboard all qualify. Previously packed cargo keeps its recorded quote. See [prices by species, quality and profession](PRICES.md).
* Controller controls use the D-pad for slots, A for a stack, X for one, shoulders to scroll and Y to undo the last deposit. Keyboard Z also undoes the last deposit.
* Sailing alone is immediate. With other farmers aboard, everyone sees a **10-second departure notice**. Press **N** or click the **left stick** to cancel. If someone starts fishing during the countdown, the boat waits and the countdown restarts once everyone is ready. Changing crew or waiting a minute cancels the request without charging anyone.
* Anyone can choose **Return to port** at the chart table. The proposer confirms in the dialog. Everyone else aboard presses **Y** or clicks the **right stick** to agree, or cancels with **N** or the **left stick**. The ship returns for free and sells the cargo once everyone agrees. Finish casting and leave the sleep prompt first. The shared wallet receives one combined payment. With separate wallets each fisher receives their own sales. Only crew members see the report. A disconnected crew member can read their report after reconnecting.

## Tracking with Sonar

Once the farm reaches Fishing 14, one **65,000g** installation equips the whole boat. Each fisher sees their own forecast, not the navigator's. It uses the rod you have selected (or the first rod in your backpack), your bait, active livewell lure, personal line limit, today's school and current conditions.

- **Track:** click a fish, its school, or one of the three named rows in Line depth. Use the two arrow buttons, Q/E or the controller bumpers to cycle through fish, including those waiting for different weather or a longer line. Tracking does not move the lure.
- **Tune:** green brackets show the continuous range around the best whole-meter setting where the target retains at least 95% of its peak steady-aim chance. Choose **Set best** or press X to move your own line to the peak. An unavailable target shows what it needs instead.
- **Compare:** the two percentages are for your current setting, not the suggested one. Full drift models a line pushed as far as this current allows after three seconds completely outside the band. Calm water has no drift penalty. Common bycatch may become *more* likely.
- **Cast:** watch **Bite now** change with line lift and recent aim until the bite. These are odds of hooking that species, not winning the reel fight. Sonar never changes a roll. The livewell keeps its separate lure-off versus lure-on comparison.

## Progression

Fishing 1–10, vanilla professions and Mastery stay with the base game. Valley Skills reads your permanent Fishing XP. Level 11 costs 5,000 more XP after level 10. Each subsequent rank adds 500 to that cost, reaching 87,500 total.

| Fishing | Reward |
| --- | --- |
| 10 | Tidefin construction |
| Launch | Coastal Waters, 15 m starting line and the option to buy the bronze propeller. Completing the ship gives the farm at least rank 11 for routes and fittings, not personal Fishing XP. |
| 11 | Personal Fishing Field Notes for schools and ocean currents become available after discovery |
| 12 | 40 m sinker, keel plates |
| 13 | Coral Reefs, livewell |
| 14 | Sonar: target tracking, best depths, steady and drifting bite odds |
| 15 | Choose Marine Biologist (+25% research XP) or Deep Sea Angler (25% less progress loss when the fish leaves the green bar) in Skills |
| 16 | Open Ocean, 80 m line, trawl |
| 17 | Power winch adds 12 pixels before diminishing returns (6 above the threshold) and adds a 142 m school in the Open Ocean |
| 18 | Midnight Waters, 160 m line, deck lights narrow the bite spread here and in the Abyss |
| 19 | The Abyss, 300 m line, daily wreck salvage |
| 20 | Specialization and seasonal leviathans |

### Livewell

Open **Lure guide** from the field log or livewell. Select any of the 15 species to see its current targets and their preferred depths across all five regions. Browsing keeps your pair and breeding progress intact. The guide checks conditions and your line limit. A level beside a region means you still need to unlock it.

On the coast, Spray Minnows draw Halibut at 33 m. Copper Mullet draw Flounder at 24 m before 2 pm. In the afternoon their scent draws another available fish. The same pair can attract a different target after you sail. Compare the off and on percentages before stocking. These preview the normal bite roll with steady aim at the current depth.

Inspect the livewell to learn stocking. Stock a pair to discover predator lures and raising young. Open Lure guide to record how to compare regions.

Select an available species in the backpack grid and choose **Put 2 in livewell**. Only the 15 regular Deep Waters species can breed. If several grades are available, the lowest grades go in first. A stocked pair can lure a local predator without consuming either parent. Toggle the lure to double that species’ relative weight when it is available at your location and within line reach. The livewell compares bite chances at your selected depth with and without the lure. The sounder includes the active bonus in its predictions.

After three nights aboard, including nights in port (one for a Naturalist), use **Take young fish** to move one normal-quality offspring to your backpack. Only one offspring waits at a time. Collect it before using **Take both parents** to retrieve both parents. Newly stocked fish retain their grades. Older saves recorded only species, so pairs from early development builds return at normal quality.

The pair and any uncollected young remain in the livewell between trips. Nights ashore do not advance breeding. To sell any of them, retrieve them and place them in the Ship Bin.

### Fittings

Construction includes the working engine and hull. All seven optional fittings cost **500,000g** together, separate from the 100,000g build. See the [shipyard price list and fishing income examples](PRICES.md#shipyard-budget). A bronze propeller improves travel efficiency and keel plates reduce the effective current by one step. Existing engine and hull upgrade purchases carry over automatically. Preview any fitting in **Shipyard** to see the materials in your backpack, gold cost and time in port. At the pier, board the ship and confirm with **Install**. One farmer supplies the full order. The crew can still board, fish, use the cabin and sleep aboard, but **nobody can depart** until the fitting is ready. Only one fitting can be installed at a time. The chart shows the completion date. The effect starts that morning. A green check marks equipment already installed for the whole farm. The seven original fitting sprites are drawn from [tools/gear.cjs](tools/gear.cjs) with Node and pngjs. Each crew member has a personal livewell once the farm buys the upgrade.

### Trawling

Check the net in the chart header before sailing. The first qualifying crossing to each region each day gives the navigator one common local catch. If the daily school is a net species within your reach and active when you sail, you get **two of that species**. The Fishing 20 Captain specialty doubles either haul. The trawl never grants special fights, submarine fish, fishing XP or research credit.

The haul goes straight into the navigator’s section of the Ship Bin, even with a full backpack. Withdraw it there, or leave it to sell at the normal ship-bin premium when the voyage ends. If no fish is eligible, the boat still sails and another crossing can claim that region later. Switching drivers or returning to port cannot duplicate a haul.

### Level 20

Choose a permanent specialization on deck. Marine Biologists can become a Naturalist (offspring each night aboard, including in port) or Oceanographer (extra school). Deep Sea Anglers can become a Hunter (free giant bait) or Captain (double trawl yield when steering). This profession grants no exclusive controls.

Find **Wake** on the chart. Sail there and use **Track wake** on deck. Follow all three clues in one trip, then sail to the Abyss. Set the lure to 285 m. The Tidekeeper takes a Lance Marlin in spring or summer. The Frost Maw takes a Beacon Squid in fall or winter. Hooking consumes the bait. Follow three movement patterns in one continuous catch and keep or release the giant. Each farmer can record one giant per day.

## Build and checks

Build with the .NET SDK, Stardew Valley 1.6 and SMAPI installed.

    dotnet build -c Release "-p:GamePath=PATH_TO_GAME"

The normal build excludes checks. For a disposable game copy only, build with -p:SandboxChecks=true -p:EnableModZip=false and place a file named run-in-sandbox beside the test DLL. Launch SMAPI with only this build and Valley Skills in an isolated mods directory. The harness starts a temporary farm with saving disabled, runs assertions, captures screens and exits. Read result.txt beside the test DLL. For the two-player overnight test add a second marker named `crew-test` and leave the local co-op port free. Never distribute the test build.

In the isolated test directory, add the `verify-notes` marker to open all lessons and capture each frame, `capture-lessons` to stage gameplay examples, or `check-mail` to verify the letters and their prerequisites. Use the `test-mine` marker for a forced escape check. Rebuild the hazard sprites with `node tools/hazards.cjs`, then rebuild the journal icons with `node tools/journal.cjs` and the five menu seabeds with `node tools/sea.cjs` and pngjs.

Version 0.0.1 includes progressive Fishing Field Notes and co-op expeditions. Offshore catches have custom inventory sprites and a separate field log. The side-view menu handles planning and equipment. The walkable fishing deck is a custom map. Only bites on this map use the offshore selection rules. Two-player split-screen was tested with both wallet modes. Separate network clients, gamepad-only play and other Fishing progression providers remain unverified. Back up saves before testing or removing mods that supply custom items.
