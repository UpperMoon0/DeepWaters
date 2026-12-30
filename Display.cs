using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

internal sealed partial class Voyage
{
    private static readonly Color Ink=new(16,30,55), Paper=new(82,40,25), Aqua=new(32,101,78),
        Gold=new(140,60,26), Panel=new(255,231,177), Dim=new(122,75,48);
    private Texture2D? waves;
    private float scale;
    private int left,top;
    private void Layout()
    {
        int w=view is View.Chart or View.Deck?1120:960,h=view is View.Chart or View.Deck?640:570;
        scale=Math.Min(1.35f,Math.Min(Game1.uiViewport.Width/(w+20f),Game1.uiViewport.Height/(h+20f)));
        left=(int)((Game1.uiViewport.Width-w*scale)/2);
        top=(int)((Game1.uiViewport.Height-h*scale)/2);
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
        void Icon(int id,int x,int y,int size,Color? tint=null)
        {
            var data=ItemRegistry.GetDataOrErrorItem("(O)"+(id<18?Sea.Id(id):id.ToString()));
            b.Draw(data.GetTexture(),R(x,y,size,size),data.GetSourceRect(),tint??Color.White);
        }
        void Water(int x,int y,int w,int h)
        {
            b.Draw(sea,R(x,y,w,h),new Rectangle(0,Here.Area*120,220,120),Color.White);
            waves??=helper.ModContent.Load<Texture2D>("assets/surface.png");
            var frame=ModEntry.SurfaceFrame();
            frame.Width=w/2;
            frame.Height=h/2;
            b.Draw(waves,R(x,y,w,h),frame,Color.White*(view==View.Deck ? .5f : .2f));
        }
        b.Draw(Game1.staminaRect,new Rectangle(0,0,Game1.uiViewport.Width,Game1.uiViewport.Height),Color.Black*.62f);
        if(view is View.Chart or View.Deck){DrawChart(b,Water);drawMouse(b);return;}
        var panel=R(-6,-5,972,580);
        drawTextureBox(b,panel.X,panel.Y,panel.Width,panel.Height,Color.White);
        Box(26,60,908,3,new Color(190,122,61));
        string title=view switch {
            View.Deck=>"Tidefin",View.Yard=>"Shipyard",View.Log=>"Field log",View.Chart=>"Sea chart",
            View.Cast=>"Set line depth",View.Release=>"Release",View.Tank=>"Livewell",_=>"Specialization"
        };
        Text(title,32,15,Gold,258,1.28f);
        Text(Departing?"Stardew Valley":Sea.Areas[Here.Area],310,20,Paper,285);
        Text($"Fishing {Rank}     {Math.Floor(Player.Stamina)} energy     {Player.Money}g",610,20,Aqua,315);
        switch(view)
        {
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
                    Box(34,y,640,1,Color.White*.4f);
                    Text($"{Floor*i/4}m",40,y,Color.White);
                }
                int hookY=109+(int)(depth*350/Floor);
                int target=Nearest(true);
                for(int i=0;i<9;i++)
                {
                    if(!Visible(i)) continue;
                    int x=(int)Swim(i),y=109+(int)(LaneDepth(i)*350/Floor);
                    int size=i==3?88:48;
                    Icon(Fish(i),x-size/2,y-size/2,size,LaneDepth(i)>MaxDepth?Ink*.24f:i==target?Color.Gold:Has(3)?Color.White:Ink*.87f);
                }
                int range=85;
                Box(354-range,hookY-26,range*2,52,(target>=0?Color.Gold:Aqua)*.28f);
                Box(353,94,2,hookY-94,Color.White);
                Box(349,hookY-5,10,10,Color.Gold);
                Text($"{(int)depth} / {MaxDepth} m",709,97,Gold,200,1.35f);
                Text("Click water or use",709,162,Paper,212);
                Text("W / S to set depth.",709,191,Paper,212);
                Text("Gold marks target",709,236,Paper);
                if (MaxDepth<Floor) Text("40 m at Fishing 12",709,264,Gold,210);
                Text(Has(3)?ItemRegistry.GetDataOrErrorItem("(O)"+(Fish(target)<18?Sea.Id(Fish(target)):Fish(target).ToString())).DisplayName:"School selected",709,308,Aqua,210);
                break;
            case View.Release:
                Icon(last,410,100,140);
                Text($"Release one {Sea.Species[last].Name} from your pack for {releaseXp} Fishing XP?",180,265,Paper,635);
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
        if(view==View.Cast&&notice=="") Text("Choose a depth, then cast with your rod on the boat. Currents can bring other fish.",36,515,Paper);
        if(notice!="") Text(notice,36,515,Gold,view==View.Deck?656:730);
        Point mouse=Local(Game1.getMouseX(),Game1.getMouseY());
        for(int i=0;i<commands.Count;i++)
        {
            var cmd=commands[i];
            var r=cmd.Rect;
            bool hot=cmd.Enabled && (i==selected || r.Contains(mouse));
            Box(r.X,r.Y,r.Width,r.Height,hot?Aqua:new Color(190,122,61));
            Box(r.X+2,r.Y+2,r.Width-4,r.Height-4,hot?new Color(255,246,204):cmd.Enabled?Panel:new Color(220,177,123));
            Text(cmd.Label,r.X+14,r.Y+9,hot?Gold:cmd.Enabled?Paper:Dim,r.Width-26);
        }
        drawMouse(b);
    }
}
