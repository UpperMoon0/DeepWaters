using StardewModdingAPI;
using StardewValley;
using System.Text.Json;

namespace DeepWaters;

public interface IFishingNotes
{
    void RegisterFieldNotes(string id,string json);
    bool DiscoverFieldNote(string id,string noteId);
}

public sealed partial class ModEntry
{
    private IFishingNotes? journal;
    partial void CheckCatalog(string json);
    internal static void Learn(string key)=>ocean?.journal?.DiscoverFieldNote("Fishing","tidefin."+key);
    internal static void LearnCurrent()=>Learn("current");

    private void ObserveFishing()
    {
        if(journal==null||!Context.IsWorldReady||Game1.currentLocation==null)return;
        int rank=api.GetLevel("Fishing");
        if(rank<10)return;
        if(Game1.player.CurrentTool is StardewValley.Tools.FishingRod)Learn("shore");
        if(IsPier()&&Near(Gangway))
        {
            Learn("pier");
            if(Stage>0||Pending||Built)Learn("build");
            if(Built)Learn("board");
        }
        if(rank>=15)Learn("branch");
        if(Game1.currentLocation.Name==Cabin){Learn("cabin");Learn("sleep");}
        if(Active.Value==null||!Trip.Includes(Game1.player.UniqueMultiplayerID))return;
        if(Trip.Crew.Count>1)Learn("crew");
        if(Trip.Cargo.Any(l=>l.Owner==Game1.player.UniqueMultiplayerID))Learn("sale");
        if(Game1.currentLocation.Name==Boat)Learn("deck");
        Active.Value.ObserveRegion();
    }
    private void RegisterNotes()
    {
        const string provider="NsTut.ValleySkills";
        if(Helper.ModRegistry.Get(provider)?.Manifest.Version.IsOlderThan("0.1.0")!=false)return;
        journal=Helper.ModRegistry.GetApi<IFishingNotes>(provider);
        if(journal==null)return;
        Helper.Events.GameLoop.OneSecondUpdateTicked+=(_,_)=>ObserveFishing();
        var entries=new List<(int Level,object Note)>();
        void Add(int level,string key,string title,string icon,string hint,string text,params (string scene,string caption)[] slides)
        {
            var frames=slides.Select(slide=>{
                var filename=slide.scene.StartsWith('+')?"note-"+slide.scene[1..]:"lesson-"+slide.scene;
                return new {Caption=slide.caption,Scene=Helper.ModContent.GetInternalAssetName("assets/"+filename+".png").BaseName,Sprites=Array.Empty<object>()};
            }).ToArray();
            entries.Add((level,new {Id="tidefin."+key,Title=title,Icon="(O)"+icon,Level=level,Text=text,Frames=frames,Hidden=true,Hint=hint}));
        }
        const string pier="Visit the anchor sign on Willy's pier.", yard="Inspect the shipyard at this level.",
            helm="Open the chart aboard the Tidefin.", cabin="Enter the cabin on the fishing deck.",
            tank="Inspect the livewell.", line="Open Depth on the ship menu.";
        Add(10,"shore","Rare fishing","686","Equip a rod at Fishing 10.",$"Press {settings.GuideKey} with your rod equipped. Land each species once per day.",
            ("info0","Check the water and feeding hours."),("info1","Read the movement hint before casting."),("info2","The swamp also requires access past the guard."));
        Add(10,"rare0","Mirage Veil",Rarity.All[0].ItemId,"Hook a rare fish in the desert.","Fish the northwest pond from 10 am to 6 pm. Ignore the faint reflections.",
            ("info0","Look for the brightest fish."),("fight0","A second decoy joins halfway through."));
        Add(10,"rare1","Bramble Pike",Rarity.All[1].ItemId,"Hook a rare fish in the Secret Woods.","Cast in the woods before noon. The pike coils away from its next dash.",
            ("info1","Watch the leaves beside the pike."),("fight1","Follow their direction before it bursts away."));
        Add(10,"rare2","Wickfin",Rarity.All[2].ItemId,"Hook a rare fish in the swamp.","Cast after 6 pm in the Witch's Swamp. The blue flame briefly shrinks your catch bar.",
            ("info2","Leave room on both sides of the fish."),("fight2","Keep the fish centered through each pulse."));
        Add(10,"pier","Willy's pier","388",pier,"Use the anchor sign east of the shop. Everyone can contribute to the same boat.",
            ("pier","Face the sign beside the lamp."),("donate","Donate what you have. Partial payments stay."),("materials","The green amount shows what you can add."));
        Add(10,"build","Building Tidefin","709","Contribute materials or visit a working berth.","Finish each delivery and sleep. The next stage appears in the morning.",
            ("hull","Hull first. Bring wood, hardwood and iron."),("house","Cabin next. Bring wood, refined quartz and gold."),("engine","Fit the engine with batteries, iron and iridium."),("boat","Pay 25,000g for final assembly."));
        Add(11,"board","Boarding","787","Visit the completed ship.","Bring a rod at Fishing 11. Keep the berth clear. The pier closes during festivals and the Night Market.",
            ("boat","Use the plank beside the lamp."),("map","Choose a flag to plan your crossing."));
        Add(11,"chart","Sea chart","102",helm,"Choose a region, then a fish. The captain spends energy based on distance. Returning is free.",
            ("map","Pick a flag or use the left and right keys."),("aim","Select a fish to set the depth on arrival."),("sail","Check the bolt for energy cost, then sail."));
        Add(11,"crew","Fishing together","128","Board with another fisher.","One ship serves the farm. Join at the pier. The first connected crew member leads the trip.",
            ("crew","Check the crew count aboard."),("manifest","Each fisher can withdraw only their own fish."),("report","Shared wallets get one payment at port."));
        Add(11,"deck","Fishing on deck","131","Arrive at sea.","Choose Fish on deck and cast over the rail. Your rod, tackle, bait and fishing controls still work.",
            ("fish","Leave the menu with Fish on deck."),("cast","Hook a bite as you would at the beach."),("reel","Keep the green bar behind the fish."));
        Add(11,"motion","Boat motion","372","Open the ship menu at sea.","The boat rolls with the waves. You can steady it for yourself without changing anyone else's view.",
            ("deck","The waves move the deck and the hull."),("motion","Set Boat motion to Off at the bottom of the menu."));
        Add(11,"depth","Line depth","686",line,"Drag the lure or use W and S. Gold shows the best bet. Other fish can still bite.",
            ("depth","The brass pointers mark your chosen depth."),("bottom","Lower the lure to favor deeper swimmers."),("school","Or pick a fish below the ship to set depth."));
        Add(11,"current","Ocean currents",Sea.Id(6),"Cast into moving water at sea.","The top arrow shows the pull. Follow the lower arrow to bring your lure back down.",
            ("+west","Pulled left? Hold D or right on the D-pad."),("+east","Pulled right? Hold A or left on the D-pad."),("+center","Keep the float inside the green stripe."));
        Add(11,"habitat","Reading schools","151","Inspect the regional catch list.","Seasons, rain and time change the pool. A daily school gets a boost. Matching targeted bait increases its fish's weight sixfold.",
            ("aim","Dim fish are unavailable. Read the rule."),("scroll","Scroll to see the rest of the pool."),("school","Compare preferred depths before casting."));
        Add(11,"log","Catch research","102","Land an offshore species.","First discoveries earn extra Fishing XP. Use Field log to revisit your discoveries.",
            ("menu","Open Field log from the ship menu."),("logged","A recorded catch shows its name and home depth."));
        Add(11,"release","Release a catch",Sea.Id(8),"Land an offshore species.","Before your next catch or departure, return one matching fish for 20% more research XP.",
            ("caught","Choose Release one while you have the fish."),("choice","Check the XP reward, then keep or release."));
        Add(11,"cabin","Cabin and helm","709",cabin,"Enter under the cabin lantern. The model ship opens navigation. The helm stays in place.",
            ("deck","Use the wheelhouse door on the left."),("helm","Use the table with the model ship."),("door","Walk south to return to the deck."));
        Add(11,"sleep","Sleeping at sea","184",cabin,"Use the bed to sleep aboard. In co-op everyone must finish the day. Packed fish stay aboard overnight.",
            ("bed","Use the bunk on the left and confirm sleep."),("helm","Resume the trip from the cabin next morning."));
        Add(11,"bin","Ship Bin","130","Inspect the blue cabin bin.","The bin starts with 120 slots per fisher and expands. Move it only inside the cabin. Your cargo stays safe.",
            ("bin","Use the blue chest in the cabin."),("pack","Click a fish stack or right-click for one."),("hold","Click stored fish to take them back."),("cargo","Open Crew cargo or press Z to undo a deposit."));
        Add(11,"sale","Selling at port","800","Pack a fish for sale.","All raw fish in the bin earn 25% extra, including vanilla catches. The price locks when packed.",
            ("hold","Check the total before heading home."),("port","Finish fishing. The captain confirms return."),("report","Only crew see the report. Split wallets pay by owner."));
        Add(11,"gear","Shipyard","335",yard,"The boat already has an engine and hull. Choose a fitting, check its price and confirm once for the farm.",
            ("parts","The propeller halves the energy fare."),("install","Confirm the selected fitting to spend gold."),("check","Green checks mean installed for everyone."));
        Add(12,"keel","Keel plates","334",yard,"At Fishing 12 your line reaches 40 m. Keel plates soften the current by one step.",
            ("install","Select keel plates and confirm the price."),("+center","Less drift makes it easier to stay centered."));
        Add(13,"pair","Stock a pair",Sea.Id(0),tank,"Install a livewell. Pick two matching regular offshore fish. Lower grades go in first.",
            ("+pairs","Choose a bright slot with at least two fish."),("+put","Check the species and put both fish in."),("+stock","Both remain aboard when you sell cargo."));
        Add(13,"lure","Predator lures",Sea.Id(5),"Stock a pair or open the lure guide.","Compare the bite chances with the lure off and on. The parents stay safe. Conditions change the target.",
            ("minnow","Coastal minnows draw Halibut at 33 m."),("mullet","Before 2 pm, mullet draw Flounder at 24 m."),("reef","On the reef, minnows draw Mosaic Ray at 35 m."));
        Add(13,"guide","Lure guide",Sea.Id(1),"Open Lure guide in Field log or Livewell.","Explore all 15 choices without removing your pair. Each region shows a target within line reach.",
            ("guide","Select any species, even one you do not own."),("targets","Compare targets and their preferred depths."));
        Add(13,"young","Raising young",Sea.Id(4),"Keep a pair in the livewell.","Sleep aboard for three nights, or one as a Naturalist. Only one young fish waits at a time.",
            ("+grow","Nights on land do not count."),("+ready","Take the young fish before removing the pair."),("+stock","Leave both parents to raise another."));
        Add(14,"sonar","Sonar","337",yard,"Sonar identifies fish on the sounder. The three bars show the most likely bites at this depth.",
            ("devices","Fit sonar at the shipyard."),("odds","Check the leading fish near the surface."),("compare","Compare the same pool at 40 m."));
        Add(15,"branch","Fishing careers","74","Reach Fishing 15.","Pick a profession under Skills. It sets your permanent choices at Fishing 20.",
            ("biology","Biologists gain 25% more research XP."),("angler","Anglers lose 25% less catch progress."));
        Add(16,"trawl","Trawl net",Sea.Id(0),yard,"A trawl nets a Spray Minnow on the captain's first arrival in each region per day. Keep backpack space free.",
            ("deepgear","Fit the trawl at Fishing 16."),("map","Sail to a new region to check the net."),("+pairs","Save two minnows for the livewell."));
        Add(17,"winch","Power winch","787",yard,"The winch reaches 160 m early and widens the green bar by 12 pixels. It also reveals a deep school.",
            ("deepgear","Fit the winch at Fishing 17."),("shelf","Try 142 m in Open Ocean."),("reel","The wider bar helps on difficult catches."));
        Add(18,"lights","Deck lights",Sea.Id(10),yard,"Lights narrow the spread around your chosen depth in Midnight Waters and the Abyss. Keel plates handle physical drift.",
            ("deepgear","Install deck lights at Fishing 18."),("fish3","Set the line near your target's depth."));
        Add(19,"wreck","Wreck salvage",Sea.Id(17),"Visit the Abyss.","Search the wreck once each day for a Wreck Medallion. Keep an inventory slot free.",
            ("wreck","Choose Salvage on the ship menu."),("medal","Find the medallion on the second log page."));
        Add(20,"career","Specialization","74","Open Specialize at Fishing 20.","Your Fishing 15 profession determines the pair of choices. Your selection is permanent.",
            ("biology","Breed nightly or add a neighboring school."),("angler","Skip giant bait or double the trawl catch."));
        Add(20,"wake","Tracking wakes",Sea.Id(7),"Visit Coral Reefs at Fishing 20.","Track three wakes on one trip. Start at the reef, then visit Open Ocean and Midnight Waters.",
            ("wake","Choose Track wake in the ship menu."),("trail","Follow the next region named on the chart."),("clue","After the third clue, sail to the Abyss."));
        Add(20,"giant","Leviathans",Sea.Id(15),"Follow all three wakes.","Set 285 m. Spring and summer cost a Lance Marlin, fall and winter a Beacon Squid. Hunters skip the bait.",
            ("clue","Check for the depth clue before sailing."),("giant","Hooking consumes bait. Expect three patterns."),("boss","Land one seasonal giant per day."));
        for(int i=0;i<5;i++)
            Add(Sea.Gates[i],"area"+i,Sea.Areas[i],Sea.Id(i*3),"Visit this region.",
                new[]{"Start at 15 m. Fishing 12 unlocks 40 m. Try the deeper flounder and halibut lanes later.",
                    "Rose Seahorse feeds before noon. Try 35 m for Mosaic Ray.",
                    "The line reaches 80 m. Try Lance Marlin in dry weather and Crown Tuna deeper down.",
                    "At 160 m you can reach Starjaw after 8 pm. Beacon Squid favors 88 m.",
                    "At 300 m you can reach Vault Lobster. Ember Nautilus appears after 6 pm."}[i],
                ("area"+i,"Check visiting fish and feeding times."),
                ("fish"+i,"Compare likely bites at the example depth."));
        string catalog=JsonSerializer.Serialize(entries.OrderBy(e=>e.Level).Select(e=>e.Note));
        journal.RegisterFieldNotes("Fishing",catalog);
        CheckCatalog(catalog);
    }
}

internal sealed partial class Voyage
{
    internal void ObserveRegion()
    {
        if(Departing)return;
        ModEntry.Learn("area"+index);
        if(Here.Wreck)ModEntry.Learn("wreck");
        if(Rank>=20&&index==1)ModEntry.Learn("wake");
        if(track==3)ModEntry.Learn("giant");
    }
    private void ObserveMenu()
    {
        switch(view)
        {
            case View.Chart: ModEntry.Learn("chart");ModEntry.Learn("habitat");break;
            case View.Deck: if(!Departing)ModEntry.Learn("motion");break;
            case View.Cast: ModEntry.Learn("depth");if(Has(3))ModEntry.Learn("sonar");break;
            case View.Yard:
                ModEntry.Learn("gear");
                if(Rank>=12)ModEntry.Learn("keel");
                if(Rank>=14)ModEntry.Learn("sonar");
                if(Rank>=16)ModEntry.Learn("trawl");
                if(Rank>=17)ModEntry.Learn("winch");
                if(Rank>=18)ModEntry.Learn("lights");
                break;
            case View.Guide: ModEntry.Learn("guide");ModEntry.Learn("lure");break;
            case View.Tank:
                ModEntry.Learn("pair");
                if(Pair>=0){ModEntry.Learn("lure");ModEntry.Learn("young");}
                break;
            case View.Log: ModEntry.Learn("log");break;
            case View.Release: ModEntry.Learn("release");break;
            case View.Career: ModEntry.Learn("career");break;
        }
    }
}
