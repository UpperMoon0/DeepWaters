using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private static readonly Color Ink=new(16,30,55), Paper=new(255,235,183), Aqua=new(99,239,208),
        Gold=new(255,194,94), Panel=new(26,56,81), Dim=new(164,190,204);
    private float scale;
    private int left,top;
    private void Layout()
    {
        scale=Math.Min(1.35f,Math.Min(Game1.uiViewport.Width/980f,Game1.uiViewport.Height/590f));
        left=(int)((Game1.uiViewport.Width-960*scale)/2);
        top=(int)((Game1.uiViewport.Height-570*scale)/2);
    }
    private Point Local(int x,int y) => new((int)((x-left)/scale),(int)((y-top)/scale));
    private Rectangle R(int x,int y,int w,int h) => new(left+(int)(x*scale),top+(int)(y*scale),(int)Math.Ceiling(w*scale),(int)Math.Ceiling(h*scale));

    public override void draw(SpriteBatch b)
    {
        Layout();
        void Box(int x,int y,int w,int h,Color c) => b.Draw(Game1.staminaRect,R(x,y,w,h),c);
        void Text(string s,int x,int y,Color c,int max=880,float size=1)
        {
            var font=Game1.smallFont;
            float z=scale*Math.Min(size,max/Math.Max(1,font.MeasureString(s).X));
            b.DrawString(font,s,new Vector2(left+(int)(x*scale),top+(int)(y*scale)),c,0,Vector2.Zero,z,SpriteEffects.None,1);
        }
        void Icon(int id,int x,int y,int size,Color? tint=null) =>
            b.Draw(icons,R(x,y,size,size),new Rectangle(16*id,0,16,16),tint??Color.White);
        void Water(int x,int y,int w,int h) =>
            b.Draw(sea,R(x,y,w,h),new Rectangle(0,Here.Area*120,220,120),Color.White);
        void Meter(string name,float value,int y,Color color)
        {
            Text(name,100,y,Paper);
            Box(258,y-2,594,26,Dim);
            Box(260,y,590,22,Panel);
            Box(260,y,Math.Clamp((int)(value*5.9f),0,590),22,color);
        }

        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.62f);
        Box(-5,-5,970,580,Ink);
        Box(-2,-2,964,574,Gold);
        Box(0,0,960,570,Ink);
        Box(5,5,950,55,Panel);
        string title=view switch {
            View.Deck=>"Tidefin",View.Yard=>"Shipyard",View.Log=>"Field log",View.Chart=>"Sea chart",
            View.Cast=>"Depth fishing",View.Reel=>"On the line",View.Landed=>"Catch",View.Tank=>"Livewell",_=>"Specialization"
        };
        Text(title,32,15,Gold,258,1.28f);
        Text($"{Sea.Areas[Here.Area]}  /  {(char)('A'+index%3)}",310,20,Paper,285);
        Text($"Fishing {Rank}     {Math.Floor(Player.Stamina)} energy     {Player.Money}g",610,20,Aqua,315);
        switch(view)
        {
            case View.Deck:
                Water(20,72,920,295);
                int bob=(int)(Math.Sin(clock*2)*3);
                for(int i=0;i<3;i++) Icon(Here.Area*3+i,(int)Swim(i)+120,305+14*i,34,Color.White*.55f);
                b.Draw(boat,R(60,72+bob,840,316),Color.White);
                void Fixture(int id,int x,int y,int size)
                {
                    if(Has(id)) b.Draw(equipment,R(x,y+bob,size,size),new Rectangle(id*24,0,24,24),Color.White);
                }
                Fixture(0,68,239,84);
                Fixture(1,456,280,66);
                Fixture(2,581,200,78);
                Fixture(3,335,191,84);
                Fixture(4,783,244,87);
                Fixture(5,681,192,84);
                Fixture(6,740,104,60);
                bool was=FarmerRenderer.isDrawingForUI;
                try
                {
                    FarmerRenderer.isDrawingForUI=true;
                    int frame=pose==2?0:6+(int)(clock*8)%4;
                    Player.FarmerRenderer.draw(b,new FarmerSprite.AnimationFrame(frame,0,false,pose==3),frame,
                        new Rectangle(frame%6*16,frame/6*32,16,32),new Vector2(left+(deckX-31)*scale,top+(148+bob)*scale),
                        Vector2.Zero,.8f,pose,Color.White,0,scale,Player);
                }
                finally {FarmerRenderer.isDrawingForUI=was;}
                Box(34,85,282,36,Ink*.85f);
                Text($"Current  {new[]{"Calm","Steady","Rough","Storm"}[Current]}   /   {MaxDepth} m line",45,92,Paper,260);
                if (Giant) Box(376,85,550,36,Ink*.85f);
                if (Giant) Text($"Giant at 285 m   /   Bait: {(BaitCost==0?"Free":Sea.Species[Bait].Name)}",390,92,Gold,510);
                if (notice=="") Text("A / D to walk    Tab to select    Enter to use    Esc to disembark",38,519,Dim);
                break;
            case View.Chart:
                Text(Sea.Areas[region],326,80,Gold);
                for(int i=0;i<3;i++)
                {
                    int n=region*3+i, y=112+i*94;
                    var site=sites[n];
                    Box(310,y,614,79,Panel);
                    Text($"{(char)('A'+i)}    {new[]{"Calm","Steady","Rough","Storm"}[CurrentAt(site)]} current",332,y+10,Paper);
                    bool wake=Rank>=20 && Read("giant")!=day.ToString() && n==(track+1)*3+Trail;
                    string school=Has(3)?Sea.Species[region*3+site.School].Name:Sea.Depth(region,site.School)+" m";
                    Text((wake?"Wake!   ":"")+(site.Wreck?"Wreck    ":"")+"School  "+school,332,y+42,Aqua,410);
                }
                if(Rank==20) Text(Read("giant")==day.ToString()?"Giant recorded today.":track==3?
                    $"Giant at Abyss {(char)('A'+Trail)}. Fish at 285 m. Bait: {(BaitCost==0?"Free":Sea.Species[Bait].Name)}":
                    $"Follow the wake to {Sea.Areas[track+1]} {(char)('A'+Trail)}. Choose Track wake on deck.  {track}/3",36,421,Gold);
                Text(Game1.isRaining?"Rain adds one current level before hull protection.":"Sites change each morning. Sailing costs energy.",36,514,Dim,680);
                break;
            case View.Yard:
                for(int i=0;i<Sea.Parts.Length;i++)
                {
                    var part=Sea.Parts[i];
                    Box(36,70+56*i,888,48,Panel);
                    b.Draw(equipment,R(45,73+56*i,42,42),new Rectangle(i*24,0,24,24),Color.White);
                    Text(part.Name,98,81+56*i,Gold,130);
                    Text(part.Effect,235,81+56*i,Paper,465);
                }
                if(notice=="") Text("Select a price to install permanent equipment.",36,513,Dim,695);
                break;
            case View.Log:
                for(int i=0;i<9;i++)
                {
                    int id=page*9+i,x=36+300*(i%3),y=87+130*(i/3);
                    bool seen=Read("seen"+id)!="";
                    Box(x,y,286,115,Panel);
                    Icon(id,x+10,y+17,70,seen?Color.White:Ink);
                    Text(seen?Sea.Species[id].Name:"???",x+85,y+16,Gold,190);
                    Text(id<15?Sea.Areas[id/3]:id==17?"Wreck":"Migration",x+85,y+48,Paper,190);
                    Text(id<15?Sea.Depth(id/3,id%3)+" m":id==17?"Salvage":id==15?"Spring / Summer":"Fall / Winter",x+85,y+77,Aqua,190);
                }
                Text($"{Enumerable.Range(0,18).Count(i=>Read("seen"+i)!="")}/18 recorded",400,514,Dim);
                break;
            case View.Cast:
                Water(34,94,640,390);
                for (int i=0;i<=4;i++)
                {
                    int y=109+i*350/4;
                    Box(34,y,640,1,Paper*.4f);
                    Text($"{Floor*i/4}m",40,y,Paper);
                }
                int hookY=109+(int)(depth*350/Floor);
                int target=Target();
                for(int i=0;i<7;i++)
                {
                    if(!Visible(i)) continue;
                    int x=(int)Swim(i),y=109+(int)(LaneDepth(i)*350/Floor);
                    int size=i==3?88:48;
                    Icon(Fish(i),x-size/2,y-size/2,size,LaneDepth(i)>MaxDepth?Ink*.24f:i==target?Gold:Has(3)?Color.White:Ink*.87f);
                }
                int range=Has(6)&&Here.Area>=3?128:85;
                Box(354-range,hookY-26,range*2,52,(target>=0?Gold:Aqua)*.28f);
                Box(353,94,2,hookY-94,Paper);
                Box(349,hookY-5,10,10,Gold);
                Text($"{(int)depth} / {MaxDepth} m",709,97,Gold,200,1.35f);
                Text("Click water or use",709,162,Paper,212);
                Text("W / S to set depth.",709,191,Paper,212);
                Text("Hook when gold.",709,236,Paper);
                if (MaxDepth<Floor) Text("40 m at Fishing 12",709,264,Gold,210);
                Text(target<0?"Waiting...":Has(3)?Sea.Species[Fish(target)].Name:"Hook now!",709,308,Aqua,210);
                break;
            case View.Reel:
                Water(35,78,890,198);
                Icon(hooked,390+(int)(Math.Sin(clock*4)*95),102,150);
                Box(48,93,310,44,Ink*.76f);
                Box(592,209,320,48,Ink*.76f);
                Text(Sea.Species[hooked].Name+(hooked>=15?$"   {stage}/3":""),58,101,Paper,310,1.2f);
                Text(fight.Surge?"SURGE! Release":"Hold to reel",605,215,Gold,300,1.2f);
                Meter("Tension",fight.Tension,320,fight.Tension>75?Color.Salmon:Gold);
                Meter("Landed",fight.Progress,375,Aqua);
                Text("Hold Space or left mouse to reel. Release before tension fills.",96,447,Paper);
                Text("Keep some progress or the fish escapes.",96,487,Dim);
                break;
            case View.Landed:
                Icon(hooked,400,95,160);
                Text(Sea.Species[hooked].Name+"    "+Sea.Species[hooked].Price+"g base",327,280,Gold,465,1.2f);
                Text(Sea.Species[hooked].Note,230,338,Paper,580);
                break;
            case View.Career:
                Text("Permanent specialization",95,125,Gold,700,1.3f);
                if (Spec!="") Text("Chosen: "+Spec,95,200,Aqua);
                else if (Career==null) Text("Choose a Fishing 15 profession in the Skills tab first.",95,200,Paper);
                else
                {
                    Text(Career=="biology"?"Breed every morning":"Giants require no bait",95,250,Paper,360);
                    Text(Career=="biology"?"Find a hidden bonus school":"Double trawl yield",505,250,Paper,355);
                }
                BackButtonHint();
                break;
            case View.Tank:
                int stock=int.TryParse(Read("pair"),out int fish)?fish:SelectedPair;
                if(stock>=0) Icon(stock,395,90,165);
                Text(stock<0?"Bring two matching offshore fish.":Read("pair")==""?$"Stock 2 x {Sea.Species[stock].Name} from your backpack.":
                    $"{Sea.Species[stock].Name} pair   /   Next offspring in {Math.Max(0,int.Parse(Read("spawn"))-day)} day(s)",210,286,Paper,610);
                BackButtonHint();
                break;
        }
        void BackButtonHint() { if(notice=="") Text("Esc to return to deck",36,515,Dim); }
        if(notice!="") Text(notice,36,515,Gold,730);
        Point mouse=Local(Game1.getMouseX(),Game1.getMouseY());
        for(int i=0;i<commands.Count;i++)
        {
            var cmd=commands[i];
            var r=cmd.Rect;
            bool hot=cmd.Enabled && (i==selected || r.Contains(mouse));
            Box(r.X,r.Y,r.Width,r.Height,hot?Gold:cmd.Enabled?Aqua:Panel);
            Box(r.X+2,r.Y+2,r.Width-4,r.Height-4,hot?new Color(111,62,42):Panel);
            Text(cmd.Label,r.X+14,r.Y+9,hot?Gold:cmd.Enabled?Paper:Dim,r.Width-26);
        }
        drawMouse(b);
    }
}
