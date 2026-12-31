using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
using StardewValley;

namespace DeepWaters;

// A route belongs to a single leg, never to a permanent skipper. Only the
// host advances the timer. Every affected screen must see the notice first.
internal sealed class Course
{
    public string Token {get;set;}=Guid.NewGuid().ToString("N");
    public Order Request {get;set;}=null!;
    public long Sailor {get;set;}
    public List<long> Crew {get;set;}=new();
    public HashSet<long> Confirmed {get;set;}=new();
    public int Seconds {get;set;}=-1;
    internal bool Home=>Request.Action=="return";
}

public sealed partial class ModEntry
{
    private static readonly PerScreen<string> shownCourse=new(()=>"");
    private long courseTimeout,departAt;

    internal static List<long> Occupants()=>Game1.getOnlineFarmers().Where(OnShip)
        .Select(f=>f.UniqueMultiplayerID).OrderBy(id=>id).ToList();

    private void ProposeCourse(Expedition trip,long sailor,Order cmd,List<long> crew)
    {
        trip.Course=new(){Request=cmd,Sailor=sailor,Crew=crew,Confirmed=new(){sailor}};
        courseTimeout=Environment.TickCount64+60000;
        departAt=0;
        Publish(trip);
    }

    private static void CancelCourse(Expedition trip,string reason)
    {
        if(trip.Course is not {} plan)return;
        trip.Course=null;
        RecordSailReply(plan.Sailor,plan.Request,false,reason);
        Publish(trip);
        foreach(var f in Game1.getOnlineFarmers().Where(f=>plan.Crew.Contains(f.UniqueMultiplayerID)))
            ocean?.Notice(f,reason);
    }

    private static void RespondToCourse(Farmer f,Order cmd)
    {
        var trip=Trip;
        long id=f.UniqueMultiplayerID;
        if(trip.Course is not {} plan||cmd.Item!=plan.Token||!plan.Crew.Contains(id)||!OnShip(f))return;
        if(cmd.Action=="veto")CancelCourse(trip,"Crossing cancelled by "+f.Name+".");
        else if(plan.Home&&plan.Confirmed.Add(id))Publish(trip);
    }

    private void ProgressCourse()
    {
        var trip=Trip;
        if(trip.Course is not {} plan)return;
        long now=Environment.TickCount64;
        if(plan.Request.Day!=Game1.Date.TotalDays||now>=courseTimeout)
        {CancelCourse(trip,"Course expired. Choose a route again.");return;}
        if(!plan.Crew.SequenceEqual(Occupants())||trip.Leg!=plan.Request.Count||trip.Id!=plan.Request.Trip)
        {CancelCourse(trip,"The crew or route changed. Choose a route again.");return;}
        // Ready tokens are specific to this notice. A cast in progress,
        // a warp, a pending transfer or sleep postpones the crossing.
        if(DepartureBlocker(trip)!=null)
        {
            if(departAt!=0){departAt=0;plan.Seconds=-1;Publish(trip);}
            return;
        }
        if(plan.Home)
        {
            if(!plan.Crew.All(plan.Confirmed.Contains))return;
        }
        else
        {
            if(departAt==0)departAt=now+10000;
            int left=(int)Math.Ceiling((departAt-now)/1000d);
            if(left>0)
            {
                if(plan.Seconds!=left){plan.Seconds=left;Publish(trip);}
                return;
            }
        }
        // Recheck unlocks, trip, stamina and unsettled fares at commit.
        var sailor=Game1.getOnlineFarmers().Single(f=>f.UniqueMultiplayerID==plan.Sailor);
        trip.Course=null;
        Publish(trip);
        ExecuteSail(sailor,plan.Request,true);
    }

    private static Course? LocalCourse()=>Context.IsWorldReady&&Game1.player!=null&&OnShip(Game1.player)
        &&Trip.Course is {} plan&&plan.Crew.Contains(Game1.player.UniqueMultiplayerID)?plan:null;

    private static Rectangle CoursePanel()=>new((Game1.uiViewport.Width-Math.Min(540,Game1.uiViewport.Width-12))/2,
        8,Math.Min(540,Game1.uiViewport.Width-12),76);

    private static void DrawCourse(SpriteBatch batch,Course plan)
    {
        var panel=CoursePanel();
        var font=Game1.smallFont;
        void Line(string text,int y,Color color)
        {
            var size=font.MeasureString(text);
            float scale=Math.Min(1f,Math.Min((panel.Width-16)/size.X,30f/size.Y));
            batch.DrawString(font,text,new Vector2(panel.Center.X,y),color,0,size/2,scale,SpriteEffects.None,1);
        }
        batch.Draw(Game1.staminaRect,panel,new Color(19,49,66)*.98f);
        string route=plan.Home?$"Return and sell all cargo?  {plan.Confirmed.Count}/{plan.Crew.Count}":
            Sea.Areas[plan.Request.Arg]+(plan.Seconds<0?"   Waiting for crew":$"   Sailing in {plan.Seconds}s");
        Line(route,panel.Y+20,Color.White);
        bool vote=plan.Home&&!plan.Confirmed.Contains(Game1.player.UniqueMultiplayerID);
        Line(vote?"Y / R3: Agree     N / L3: Cancel":"N / L3: Cancel",panel.Y+54,Color.Wheat);
        shownCourse.Value=plan.Token;
    }

    private void InstallHelm()
    {
        Helper.Events.Display.Rendered+=(_,e)=>{
            if(LocalCourse() is {} plan)DrawCourse(e.SpriteBatch,plan);
        };
        Helper.Events.Input.ButtonPressed+=(_,e)=>{
            if(!Helper.Input.IsSuppressed(e.Button)&&AnswerCourse(e.Button))Helper.Input.Suppress(e.Button);
        };
    }

    private static bool AnswerCourse(SButton button)
    {
        if(button is not (SButton.Y or SButton.N or SButton.LeftStick or SButton.RightStick)
            ||LocalCourse() is not {} plan||shownCourse.Value!=plan.Token||Game1.chatBox?.isActive()==true
            ||Game1.keyboardDispatcher?.Subscriber!=null)return false;
        bool agree=button is SButton.Y or SButton.RightStick;
        if(agree&&(!plan.Home||plan.Confirmed.Contains(Game1.player.UniqueMultiplayerID)))return false;
        Send(agree?"agree":"veto",item:plan.Token);
        return true;
    }
}
