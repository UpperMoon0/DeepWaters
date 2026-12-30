using StardewModdingAPI;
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
    internal static void LearnLivewell()
    {
        var notes=ocean?.journal;
        if(notes==null)return;
        notes.DiscoverFieldNote("Fishing","tidefin.pair");
        notes.DiscoverFieldNote("Fishing","tidefin.lure");
        notes.DiscoverFieldNote("Fishing","tidefin.young");
    }
    private void RegisterNotes()
    {
        const string provider="NsTut.ValleySkills";
        if(Helper.ModRegistry.Get(provider)?.Manifest.Version.IsOlderThan("0.1.0")!=false)return;
        var notes=Helper.ModRegistry.GetApi<IFishingNotes>(provider);
        if(notes==null)return;
        object Photo(string name,string caption)=>new {
            Caption=caption,Scene=Helper.ModContent.GetInternalAssetName($"assets/note-{name}.png").BaseName,
            Sprites=Array.Empty<object>()
        };
        object Example(int stock,int target,string caption)
        {
            object Fish(int id,int x,int y,int size)=>new {
                Item="(O)"+(id<18?Sea.Id(id):id.ToString()),X=x,Y=y,Size=size,Motion="bob"
            };
            return new {Caption=caption,Sprites=new[]{Fish(stock,0,0,2),Fish(stock,1,2,2),Fish(target,4,0,4)}};
        }
        object Entry(string key,string title,int icon,string text,params object[] frames)=>new {
            Id="tidefin."+key,Title=title,Icon="(O)"+Sea.Id(icon),Level=13,Text=text,Frames=frames,
            Hidden=true,Hint="Open the livewell aboard the Tidefin."
        };
        notes.RegisterFieldNotes("Fishing",JsonSerializer.Serialize(new[]{
            Entry("pair","Stock a pair",0,"Install a livewell. Pick two matching offshore fish from your backpack.",
                Photo("pairs","Choose a bright slot with at least two fish."),
                Photo("put","Check the species and put both fish in."),
                Photo("stock","Both stay aboard, even after you sell cargo.")),
            Entry("lure","Predator lures",5,"A live pair makes one predator bite more often. Check the lure guide as conditions change.",
                Example(0,708,"Spray Minnows draw coastal Halibut at 33 m."),
                Example(1,267,"Before 2 pm, Copper Mullet draw Flounder at 24 m."),
                Example(0,5,"On the reef, minnows draw Mosaic Ray at 35 m.")),
            Entry("young","Raising young",4,"Sleep at sea for three nights, or one as a Naturalist. The lure never consumes the parents.",
                Photo("grow","Only nights aboard count toward growth."),
                Photo("ready","Take the young fish before removing the pair."),
                Photo("stock","Leave both parents aboard to raise another."))
        }));
        journal=notes;
    }
}
