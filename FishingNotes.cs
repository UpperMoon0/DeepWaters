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
        if(Game1.player.mailReceived.Contains(WoodsLetter))Learn("shore");
        if(IsPier()&&Near(Gangway))
        {
            Learn("pier");
            if(Started||Built)Learn("build");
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
        string[] iconKeys=("shore pier build board chart crew deck motion depth current habitat log release "+
            "cabin sleep bin sale gear keel pair lure guide young sonar branch trawl winch lights wreck career wake giant "+
            "area0 area1 area2 area3 area4 hazards").Split(' ');
        var icons=Helper.ModContent.GetInternalAssetName("assets/journal.png").BaseName;
        void Add(int level,string key,string title,string hint,string text,params (string scene,string caption)[] slides)
        {
            var frames=slides.Select(slide=>{
                var filename=slide.scene.StartsWith('+')?"note-"+slide.scene[1..]:"lesson-"+slide.scene;
                return new {Caption=slide.caption,Scene=Helper.ModContent.GetInternalAssetName("assets/"+filename+".png").BaseName,Sprites=Array.Empty<object>()};
            }).ToArray();
            entries.Add((level,new {Id="tidefin."+key,Title=title,Icon=key,IconTexture=icons,IconCell=Array.IndexOf(iconKeys,key),Level=level,Text=text,Frames=frames,Hidden=true,Hint=hint}));
        }
        const string pier="Visit the anchor sign on Willy's pier.", yard="Inspect the shipyard at this level.",
            helm="Open the chart aboard the Tidefin.", cabin="Enter the cabin on the fishing deck.",
            tank="Inspect the livewell.", line="Open Depth on the ship menu.";
        Add(10,"shore","Fishing letters","Read Willy's fishing letter.","Anglers write to you as you discover new waters. Check the mailbox for clues about where and when to cast. Reread old letters in Collections.",
            ("letter1","Check the time and location in the letter."),("pier","Willy also points you to the anchor sign."));
        Add(10,"pier","Willy's pier",pier,"Use the anchor sign east of the shop. Any farmer reaching Fishing 10 unlocks construction for the entire farm. Everyone can contribute to the same boat.",
            ("pier","Face the sign beside the lamp."),("donate","Donate what you have. Partial payments stay."),("materials","The green amount shows what you can add."));
        Add(10,"build","Building Tidefin","Contribute materials or visit a working berth.","New builds take ten nights. Stock the next phase while work continues. Pay all four to see launch day.",
            ("hull","Hull first. Bring wood, hardwood and iron."),("house","Cabin: deliver the materials on the sign."),("engine","Fit the engine with batteries, iron and iridium."),("boat","Pay the remaining gold to finish the ship."));
        Add(11,"board","Boarding","Visit the completed ship.","Once the boat is built, any player can board and travel. Bring a rod only if you want to fish. Keep the berth clear. The pier closes during festivals and the Night Market.",
            ("boat","Use the plank beside the lamp."),("map","Choose a flag to plan your crossing."));
        Add(11,"chart","Sea chart",helm,"Deeper regions cost more. Only the player who sets sail pays. Departing costs 40 extra. Returning is free.",
            ("map","Pick a flag or use the left and right keys."),("aim","Select a fish to set the depth on arrival."),("sail","Check the bolt for energy cost, then sail."));
        Add(11,"crew","Fishing together","Board with another fisher.","One ship serves the farm. Join only at the port. Anyone can steer. Cancel within 10 seconds with N or L3. The empty ship returns home.",
            ("crew","Check the crew count aboard."),("manifest","Each fisher can withdraw only their own fish."),("report","Shared wallets get one payment at port."));
        Add(11,"deck","Fishing on deck","Arrive at sea.","Choose Fish on deck and cast over the rail. Your rod, tackle, bait and fishing controls still work.",
            ("fish","Leave the menu with Fish on deck."),("cast","Hook a bite as you would at the beach."),("reel","Bright center: full speed. Pale edges: 35%."));
        Add(11,"hazards","Reeling hazards","Encounter a hazard while reeling offshore.","Only the bright center triggers hazards. Move it off the marker. The pale edges still reel at 35% speed.",
            ("mine","Leave the mine to cool it. A full fuse ends the catch."),
            ("jelly","The jelly slows your catch while covered."),
            ("vortex","The whirlpool pulls your bar toward the middle."));
        Add(11,"motion","Boat motion","Open the ship menu at sea.","The boat rolls with the waves. You can steady it for yourself without changing anyone else's view.",
            ("deck","The waves move the deck and the hull."),("motion","Set Boat motion to Off at the bottom of the menu."));
        Add(11,"depth","Line depth",line,"Drag the lure or use W and S. Gold assumes steady aim. Other fish can still bite.",
            ("depth","Today's school swims in a group. Hover for details."),("bottom","Lower the lure to favor deeper swimmers."),("school","Or pick a fish on the chart to set depth."));
        Add(11,"current","Ocean currents","Cast into moving water at sea.","Follow the green band. Low aim over the last 3 seconds favors common fish, even with bait.",
            ("+west","Tap D, Right or D-pad right to move right."),("+east","Tap A, Left or D-pad left to move left."),("+center","Watch your aim. Holding can overshoot."));
        Add(11,"habitat","Reading schools","Inspect the regional catch list.","Today's school gets +22% weight if eligible. Gold marks the best odds. Matching bait gives 6x weight.",
            ("+school","Hover over the blue school icon for details."),("aim","Dim fish are unavailable. Read the rule."),("scroll","Scroll to see the rest of the pool."));
        Add(11,"log","Catch research","Land an offshore species.","First discoveries earn extra Fishing XP. Use Field log to revisit your discoveries.",
            ("menu","Open Field log from the ship menu."),("logged","A recorded catch shows its name and home depth."));
        Add(11,"release","Release a catch","Land an offshore species.","Before your next catch or departure, return one matching fish for 20% more research XP.",
            ("caught","Choose Release one while you have the fish."),("choice","Check the XP reward, then keep or release."));
        Add(11,"cabin","Cabin and helm",cabin,"Enter under the cabin lantern. The model ship opens navigation. The helm stays in place.",
            ("deck","Use the wheelhouse door on the left."),("helm","Use the table with the model ship."),("door","Walk south to return to the deck."));
        Add(11,"sleep","Sleeping at sea",cabin,"Wake in the same waters. Each night offshore cuts sailing costs by 10%, up to 30% until port.",
            ("bed","Use the bunk. All players must end the day."),("helm","Keep your cargo. No new launch fee."));
        Add(11,"bin","Ship Bin","Inspect the blue cabin bin.","The bin starts with 120 slots per fisher and expands. Move it only inside the cabin. Your cargo stays safe.",
            ("bin","Use the blue chest in the cabin."),("pack","Click a fish stack or right-click for one."),("hold","Click stored fish to take them back."),("cargo","Z undoes a deposit here. Crew cargo shows totals."));
        Add(11,"sale","Selling at port","Pack a fish for sale.","Fish lock in +25% when packed. They sell on return or when the last sailor leaves, even in port.",
            ("hold","Check the total before heading home."),("port","All aboard agree to return with Y or R3."),("report","Only crew see the report. Split wallets pay by owner."));
        Add(11,"gear","Shipyard",yard,"Bring gold and materials aboard in port. You can fish and sleep, but nobody sails until work ends.",
            ("parts","Half sailing energy, not the launch fee."),("refit","Confirm materials, price and time in port."),("check","Green checks mean installed for everyone."));
        Add(12,"keel","Keel plates",yard,"At Fishing 12 your line reaches 40 m. Keel plates soften the current by one step.",
            ("install","Select keel plates and confirm the price."),("+center","Less drift makes it easier to stay centered."));
        Add(13,"pair","Stock a pair",tank,"Fit a livewell at port. Pick two matching regular offshore fish. Lower grades go in first.",
            ("+pairs","Choose a bright slot with at least two fish."),("+put","Check the species and put both fish in."),("+stock","Both remain aboard when you sell cargo."));
        Add(13,"lure","Predator lures","Stock a pair or open the lure guide.","Compare the bite chances with the lure off and on. The parents stay safe. Conditions change the target.",
            ("minnow","Coastal minnows draw Halibut at 33 m."),("mullet","Before 2 pm, mullet draw Flounder at 24 m."),("reef","On the reef, minnows draw Mosaic Ray at 35 m."));
        Add(13,"guide","Lure guide","Open Lure guide in Field log or Livewell.","Explore all 15 choices without removing your pair. Each region shows a target within line reach.",
            ("guide","Select any species, even one you do not own."),("targets","Compare targets and their preferred depths."));
        Add(13,"young","Raising young","Keep a pair in the livewell.","Sleep aboard for three nights, or one as a Naturalist. Only one young fish waits at a time.",
            ("+grow","Nights on land do not count."),("+ready","Take the young fish before removing the pair."),("+stock","Leave both parents to raise another."));
        Add(14,"sonar","Sonar",yard,"Pick a fish or use Q/E or LB/RB. The green brackets mark its best depths. Watch live odds as you cast.",
            ("devices","Fit sonar at the shipyard."),("odds","Top three bite chances assume steady aim."),("compare","X sets the best depth. Compare full drift."));
        Add(15,"branch","Fishing careers","Reach Fishing 15.","Biologists earn 25% more research XP. Anglers lose 25% less catch progress. Your choice sets your options at Fishing 20.",
            ("careers","Select Fishing 15 in Skills. Click twice to choose."));
        Add(16,"trawl","Trawl net",yard,"One local catch per region daily goes straight into the ship bin. Eligible schools give a pair. Captain doubles the haul.",
            ("deepgear","Fit the trawl at Fishing 16."),("trawl","Check the net preview for a school bonus."),("+pairs","Withdraw matching offshore pairs from the ship bin to breed."));
        Add(17,"winch","Power winch",yard,"The winch reaches 160 m early and widens the safe edges. It also reveals a deep school.",
            ("deepgear","Fit the winch at Fishing 17."),("shelf","Try 142 m in Open Ocean."),("reel","The wider bar helps on difficult catches."));
        Add(18,"lights","Deck lights",yard,"Lights narrow the spread around your chosen depth in Midnight Waters and the Abyss. Keel plates handle physical drift.",
            ("deepgear","Install deck lights at Fishing 18."),("fish3","Set the line near your target's depth."));
        Add(19,"wreck","Wreck salvage","Visit the Abyss.","Search the wreck once each day for a Wreck Medallion. Keep an inventory slot free.",
            ("wreck","Choose Salvage on the ship menu."),("medal","Find the medallion on the second log page."));
        Add(20,"career","Specialization","Open Specialize at Fishing 20.","Your Fishing 15 profession determines the pair of choices. Your selection is permanent.",
            ("biology","Breed nightly or add a neighboring school."),("angler","Skip giant bait or double the trawl catch."));
        Add(20,"wake","Tracking wakes","Visit Coral Reefs at Fishing 20.","Track three wakes on one trip. Start at the reef, then visit Open Ocean and Midnight Waters.",
            ("wake","Choose Track wake in the ship menu."),("trail","Follow the next region named on the chart."),("clue","After the third clue, sail to the Abyss."));
        Add(20,"giant","Leviathans","Follow all three wakes.","Set 285 m. Spring and summer cost a Lance Marlin, fall and winter a Beacon Squid. Hunters skip the bait.",
            ("clue","Check for the depth clue before sailing."),("giant","Hooking consumes bait. Expect three patterns."),("boss","Land one seasonal giant per day."));
        for(int i=0;i<5;i++)
            Add(Sea.Gates[i],"area"+i,Sea.Areas[i],"Visit this region.",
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
    internal void ObserveRegion(bool acceptedCrossing=false)
    {
        // A late joiner may have an active chart while still at Willy's pier.
        // Discover the region on physical arrival, or on the navigator's
        // accepted crossing that takes the boat there.
        if(Departing||(!acceptedCrossing&&!ModEntry.Aboard(Player.currentLocation.Name)))return;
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
            case View.Release: ModEntry.Learn("release");break;
            case View.Career: ModEntry.Learn("career");break;
        }
    }
}
