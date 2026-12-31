using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.WorldMaps;
using StardewValley.Tools;

namespace DeepWaters;

internal sealed class ChartLayout
{
    // World map coordinates at native resolution, with the fish shop pier ending at (210,161).
    internal static readonly Rectangle Coast=new(76,121,224,48);
    internal const string WaterAsset="Mods/NsTut.DeepWaters/ChartWater";
    public record Art(string Sprite,int Area,int X,int Y,int Width,int Height);
    public record Pin(int Area,int X,int Y);
    public string[] Water {get;set;}=null!;
    public string[] Palette {get;set;}=null!;
    public Art[] Landmarks {get;set;}=null!;
    public int[] Port {get;set;}=null!;
    public Pin[] Regions {get;set;}=null!;

    // The chart and host use the same pin coordinates for passage costs.
    internal int Cost(int from,int to,bool engine)
    {
        if(to<0||from==to)return 0;
        Vector2 PointFor(int area)
        {
            if(area<0)return new(Port[0],Port[1]);
            var p=Regions.Single(r=>r.Area==area);
            return new(p.X,p.Y);
        }
        int cost=(int)Math.Ceiling(Vector2.Distance(PointFor(from),PointFor(to))/32);
        return engine?(cost+1)/2:cost;
    }
    public Texture2D RenderWater()
    {
        var colors=Palette.Select(hex=>new Color(Convert.ToInt32(hex[..2],16),
            Convert.ToInt32(hex[2..4],16),Convert.ToInt32(hex[4..],16))).ToArray();
        int w=224,h=148;
        var pixels=new Color[w*h];
        Color Tile(int x,int y)=>colors[Water[Math.Clamp(y,0,Water.Length-1)][Math.Clamp(x,0,Water[0].Length-1)]-'0'];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float u=x*(float)Water[0].Length/w-.5f+.35f*MathF.Sin(y*.23f)+.13f*MathF.Sin((x+y)*.56f);
            float v=y*(float)Water.Length/h-.5f+.29f*MathF.Cos(x*.32f);
            int i=(int)MathF.Floor(u),j=(int)MathF.Floor(v);
            var c=Color.Lerp(Color.Lerp(Tile(i,j),Tile(i+1,j),u-i),
                Color.Lerp(Tile(i,j+1),Tile(i+1,j+1),u-i),v-j);
            var nearShore=x>171+MathF.Sin(y*.31f)*6?new Color(55,84,158):new Color(60,128,193);
            float offshore=Math.Clamp((y-Coast.Height)/24f,0,1);
            pixels[y*w+x]=Color.Lerp(nearShore,new Color((int)c.R/5*5,(int)c.G/8*8,(int)c.B/6*6),offshore);
        }
        var rng=new Random(314);
        // Small groups of broken wave crests instead of evenly spaced sparkles.
        for(int group=0;group<52;group++)
        {
            int cx=rng.Next(w-19),cy=rng.Next(h-7);
            for(int j=0;j<3;j++)
            {
                int start=cx+rng.Next(11)+(cy+j*2)*w;
                for(int offset=0;offset<7;offset++)
                {
                    int k=start+offset+(offset==1||offset==2||offset==5?w:0);
                    pixels[k]=Color.Lerp(pixels[k],new Color(125,219,243),.35f);
                    pixels[k+w]=Color.Lerp(pixels[k+w],new Color(21,57,139),.18f);
                }
            }
        }
        for(int n=0;n<375;n++)
        {
            int x=rng.Next(w-7),y=rng.Next(h-2),start=x+y*w;
            int length=rng.Next(1,5);
            for(int k=0;k<length;k++)
                pixels[start+k]=Color.Lerp(pixels[start+k],new Color(21,57,139),.47f);
            for(int k=0;k<length-1;k++)
                pixels[start+w+k+1]=Color.Lerp(pixels[start+w+k+1],Color.White,.32f);
        }
        var texture=new Texture2D(Game1.graphics.GraphicsDevice,w,h);
        texture.SetData(pixels);
        return texture;
    }
}

internal sealed partial class Voyage
{
    private ChartLayout? chart;
    private int destinationSite,aim=-1;
    private int DestinationArea=>destinationSite;
    private const int PageSize=5,FishListTop=186,FishRowPitch=70,FishRowHeight=65;
    private const int SchoolBonusPercent=22;
    private static readonly Rectangle SchoolSummary=new(730,130,360,51);
    private PoolFish DailySchool(int area)=>FishingPools.Areas[area][sites[area].School];
    private bool IsDailySchool(int area,int row)=>sites[area].School==row;
    private static string SchoolStatus(PoolFish fish,int lineLimit,FishingRod? rod)=>
        !fish.Active?"Inactive now":fish.Depth>lineLimit?"Beyond your line":
        rod==null?"Need a rod":!RodAllows(rod,fish.Id)?"Change training rod":"Active now";
    private string SchoolTip(PoolFish fish,int lineLimit)=>
        $"Today's school: {fish.Name} at {fish.Depth} m\n+{SchoolBonusPercent}% encounter weight when eligible\n{SchoolStatus(fish,lineLimit,PreviewRod)} ({fish.Rule})"
        +(fish.Depth>lineLimit?$"\nYour line limit: {lineLimit} m.":"");
    private int firstFish,dragOffset;
    private bool draggingList;
    private PoolFish[] ChartPool=>FishingPools.Areas[DestinationArea];
    private int MaxFirst=>Math.Max(0,ChartPool.Length-PageSize);
    private static readonly Rectangle ScrollTrack=new(1066,FishListTop,24,FishRowPitch*(PageSize-1)+FishRowHeight);
    private Rectangle Thumb
    {
        get
        {
            int height=Math.Max(40,ScrollTrack.Height*PageSize/ChartPool.Length);
            return new(ScrollTrack.X,ScrollTrack.Y+(ScrollTrack.Height-height)*firstFish/Math.Max(1,MaxFirst),ScrollTrack.Width,height);
        }
    }
    private void ScrollList(int first)
    {
        if(view!=View.Chart||!ModEntry.RouteUnlocked(DestinationArea))return;
        firstFish=Math.Clamp(first,0,MaxFirst);
        Actions();
    }
    public override void receiveScrollWheelAction(int direction)=>ScrollList(firstFish-Math.Sign(direction));
    public override void leftClickHeld(int x,int y)
    {
        if(draggingDepth&&view==View.Cast){SetLine(Local(x,y).Y);return;}
        if(!draggingList||view!=View.Chart)return;
        int pos=Local(x,y).Y-ScrollTrack.Y-dragOffset;
        ScrollList((int)Math.Round((double)pos*MaxFirst/Math.Max(1,ScrollTrack.Height-Thumb.Height)));
    }
    public override void releaseLeftClick(int x,int y)=>draggingList=draggingDepth=false;
    private const int MapX=28,MapY=90;
    internal void OpenChart()
    {
        Go(View.Chart);
        Game1.activeClickableMenu=this;
    }

    private bool Departing=>index<0;
    private int ChartHit(Point p)
    {
        int button=commands.FindIndex(c=>c.Rect.Contains(p));
        if(button>=0)return button;
        if(new Rectangle(MapX+chart!.Port[0]-72,MapY+chart.Port[1]-44,109,67).Contains(p))
            return chart.Regions.Length+7;
        foreach(var a in chart.Landmarks.Reverse())
            if(new Rectangle(MapX+a.X,MapY+a.Y,a.Width,a.Height).Contains(p))
                return a.Area<0?chart.Regions.Length+7:Array.FindIndex(chart.Regions,pin=>pin.Area==a.Area);
        return -1;
    }

    private void PickRegion(int area)
    {
        destinationSite=area;aim=-1;firstFish=0;draggingList=false;
        selected=Array.FindIndex(chart!.Regions,p=>p.Area==area);
        notice="";
        Actions();
    }
    private void StepRegion(int delta)
    {
        var pins=chart!.Regions;
        int pos=Array.FindIndex(pins,p=>p.Area==DestinationArea);
        PickRegion(pins[(pos+pins.Length+delta)%pins.Length].Area);
    }
    private void StepFish(int delta)
    {
        if(!ModEntry.RouteUnlocked(DestinationArea))return;
        int n=chart!.Regions.Length;
        int len=ChartPool.Length;
        for(int i=1;i<=len;i++)
        {
            int row=((aim<0?(delta>0?-1:len):aim)+i*delta+len)%len;
            var fish=ChartPool[row];
            if(!fish.Active||fish.Depth>Sea.Limit(Rank,Has(5)))continue;
            ScrollList(Math.Clamp(firstFish,row-PageSize+1,row));
            selected=n+row-firstFish;
            Accept();return;
        }
    }
    private void ConfirmCourse()
    {
        int sail=chart!.Regions.Length+5;
        if(selected>=sail)Accept();
        else if(commands[sail].Enabled)selected=sail;
    }
    private void ChartActions()
    {
        if(coast==null)
        {
            var beach=Game1.getLocationFromName("Beach");
            coast=WorldMapManager.GetPositionData(beach,new Point(43,35))?.Data.Region.GetBaseTexture();
        }
        chart??=helper.Data.ReadJsonFile<ChartLayout>("assets/chart.json")!;
        void Button(Rectangle rect,string label,Action run,bool enabled=true)=>commands.Add(new(rect,label,run,enabled));
        foreach(var pin in chart.Regions)
        {
            int area=pin.Area;
            Button(new(MapX+pin.X-51,MapY+pin.Y-39,102,78),Sea.Areas[area],()=>PickRegion(area));
        }
        bool unlocked=ModEntry.RouteUnlocked(DestinationArea);
        for(int i=0;i<PageSize;i++)
        {
            int row=firstFish+i;
            var fish=FishingPools.Areas[DestinationArea][row];
            Button(new(730,FishListTop+FishRowPitch*i,MaxFirst>0?329:360,FishRowHeight),fish.Name,()=>{
                aim=row;notice="";
            },unlocked&&fish.Active&&fish.Depth<=Sea.Limit(Rank,Has(5)));
        }
        bool here=destinationSite==index;
        Button(new(730,552,360,62),here?"Go to deck":!unlocked?"Locked":
            !ModEntry.AtHelm?"Captain sets course":"Set sail",
            ()=>{if(here){ApplyAim();FishFromDeck();}else Sail(destinationSite);},here||(unlocked&&ModEntry.AtHelm));
        Button(new(496,552,204,62),"Ship menu",Back);
        Button(new(28,552,222,62),Departing?"Leave ship":"Return to port",Ashore,Departing||ModEntry.AtHelm);
        Button(new(730,24,56,52),"<",()=>StepRegion(-1));
        Button(new(1034,24,56,52),">",()=>StepRegion(1));
    }
    private MapAreaTexture? coast;
    private void DrawCoast(SpriteBatch b)
    {
        // Use the installed seasonal map directly. No game textures are stored in the mod.
        var src=ChartLayout.Coast;
        var tex=coast?.Texture??Game1.content.Load<Texture2D>("LooseSprites/map");
        if(coast!=null&&coast.SourceRect.Width>=src.Right&&coast.SourceRect.Height>=src.Bottom)
            src.Offset(coast.SourceRect.Location);
        else if(coast!=null)tex=Game1.content.Load<Texture2D>("LooseSprites/map");
        b.Draw(tex,R(MapX,MapY,src.Width*3,src.Height*3),src,Color.White);
    }
    private void ApplyAim()
    {
        if(aim<0||index!=DestinationArea)return;
        var fish=Pool[aim];
        if(fish.Active&&fish.Depth<=MaxDepth)SelectDepth(fish.Depth);
    }
    private Texture2D? chartSymbols;
    private Texture2D[]? landmarkArt;
    private Texture2D? waterMap;
    private void DrawChart(SpriteBatch b,Action<int,int,int,int> Water)
    {
        var map=chart!;
        var mouse=Local(Game1.getMouseX(),Game1.getMouseY());
        var font=Game1.smallFont;
        chartSymbols??=helper.ModContent.Load<Texture2D>("assets/map-symbols.png");
        void Icon(int id,int x,int y,int size)=>b.Draw(chartSymbols,R(x,y,size,size),new Rectangle(id*16,0,16,16),Color.White);
        void Fill(int x,int y,int w,int h,Color c)=>b.Draw(Game1.staminaRect,R(x,y,w,h),c);
        void Label(string s,int x,int y,int width,Color c,float size=1,bool center=false)
        {
            var measure=font.MeasureString(s);
            float z=Math.Min(size,width/Math.Max(1,measure.X));
            if(center)x+=(int)((width-measure.X*z)/2);
            var pt=R(x,y,1,1).Location.ToVector2();
            b.DrawString(font,s,pt,c,0,Vector2.Zero,scale*z,SpriteEffects.None,1);
        }
        void PanelBox(Rectangle rect,Color tint)
        {
            var d=R(rect.X,rect.Y,rect.Width,rect.Height);
            drawTextureBox(b,d.X,d.Y,d.Width,d.Height,tint);
        }
        // Three small fish, kept blue rather than gold (best bite) or green
        // (selected depth). The icon identifies the daily school, not certainty.
        void SchoolMark(int x,int y,Color c)
        {
            void Fishlet(int fx,int fy)
            {
                Fill(fx+2,fy,6,2,c);
                Fill(fx,fy+2,10,3,c);
                Fill(fx+2,fy+5,6,2,c);
                Fill(fx+9,fy,2,7,c);
            }
            Fishlet(x+5,y);Fishlet(x,y+8);Fishlet(x+12,y+8);
        }
        var brown=new Color(82,40,25);
        var rust=new Color(151,71,34);
        var green=new Color(32,101,78);
        var edge=new Color(190,122,61);
        var pale=new Color(255,231,177);
        var ivory=new Color(255,246,204);
        var schoolBlue=new Color(30,86,132);
        int hover=view==View.Chart?ChartHit(mouse):commands.FindIndex(c=>c.Rect.Contains(mouse));
        bool Hot(int n)=>commands[n].Enabled&&n==(hover>=0?hover:selected);
        void Inset(Rectangle r,Color border,Color face)
        {
            Fill(r.X,r.Y,r.Width,r.Height,border);
            Fill(r.X+3,r.Y+3,r.Width-6,r.Height-6,face);
            Fill(r.X+3,r.Y+3,r.Width-6,3,Color.White*.34f);
            Fill(r.X+3,r.Bottom-7,r.Width-6,4,Color.Black*.13f);
        }
        PanelBox(new(-4,0,1128,640),Color.White);
        Fill(713,25,3,590,edge);
        Fill(716,25,2,590,ivory);
        Fill(MapX-3,MapY-3,678,450,new Color(152,72,33));
        var at=Departing?"Stardew Valley":Sea.Areas[Here.Area];
        ModEntry.DrawVessel(b,boat,pennant,R(30,26,94,50),Color.White);
        Label(at,140,35,310,brown,1.22f);
        Icon(0,540,32,32);
        Label($"{(int)Player.Stamina} energy",580,35,120,green,1);
        if(view==View.Deck)
        {
            Label("Tidefin",730,34,360,brown,1.3f,true);
            Water(28,90,672,444);
                int bob=ModEntry.Heave/2;
                var vesselBox=R(80,120+bob,568,306);
                ModEntry.DrawVessel(b,boat,pennant,vesselBox,ModEntry.BoatTint);
                void Fixture(int id,int x,int y,int size)
                {
                    if(Has(id)) b.Draw(equipment,R(x-116,y+56+bob,size,size),new Rectangle(id*24,0,24,24),Color.White);
                }
                // The outboard is part of the original construction.
                b.Draw(equipment,R(45,312+bob,54,54),new Rectangle(7*24,0,24,24),Color.White);
                if(Has(0))b.Draw(equipment,R(46,341+bob,27,27),new Rectangle(0,0,24,24),Color.White);
                // A fitted keel reads as a riveted strake between the two portlights.
                if(Has(1))
                {
                    Fill(295,381+bob,71,12,new Color(48,35,61));
                    Fill(297,383+bob,67,7,new Color(83,98,131));
                    Fill(297,383+bob,67,2,new Color(128,155,177));
                    for(int x=301;x<361;x+=19)Fill(x,385+bob,3,3,new Color(255,212,103));
                }
                Fixture(2,552,174,56);
                Fixture(3,377,164,62);
                Fixture(4,660,252,55);
                Fixture(5,610,173,56);
                Fixture(6,580,108,46);
                bool was=FarmerRenderer.isDrawingForUI;
                try
                {
                    FarmerRenderer.isDrawingForUI=true;
                    int poseFrame=pose==2?0:6+(int)(clock*8)%4;
                    Player.FarmerRenderer.draw(b,new FarmerSprite.AnimationFrame(poseFrame,0,false,pose==3),poseFrame,
                        new Rectangle(poseFrame%6*16,poseFrame/6*32,16,32),new Vector2(left+(deckX-142)*scale,top+(225+bob)*scale),
                        Vector2.Zero,.8f,pose,Color.White,0,scale*.82f,Player);
                }
                finally {FarmerRenderer.isDrawingForUI=was;}
            Fill(28,90,672,48,Ink*.72f);
            Icon(2,45,96,34);
            Label(Departing?"Docked":$"{(int)depth} m line",88,101,200,ivory);
            Label($"{ModEntry.Trip.Crew.Count} aboard",477,101,200,ivory,1,true);
            Fill(28,438,672,96,Ink*.72f);
            for(int j=0;j<Pool.Length&&!Departing;j++)
            {
                var entry=Pool[j];
                var item=ItemRegistry.GetDataOrErrorItem("(O)"+entry.ItemId);
                int x=28+(2*j+1)*336/Pool.Length-24;
                b.Draw(item.GetTexture(),R(x,446,48,48),item.GetSourceRect(),entry.Active?Color.White:Color.White*.4f);
                Label($"{entry.Depth} m",x-6,498,60,entry.Active?ivory:Color.LightGray,.82f,true);
            }
            if(Departing)Label("Docked at Stardew Valley. Fish or use the cabin.",44,471,640,ivory,1,true);
            Label($"Fishing {Rank}",255,570,190,brown,1,true);
            if(commands.Count==9)
            {
                Label(ModEntry.AtHelm?"Captain":"Crew",730,442,360,green,1.1f,true);
                Label(Departing?"Docked at port":$"Line limit   {MaxDepth} m",730,480,360,brown,1,true);
            }
            for(int k=0;k<commands.Count;k++)
            {
                var cmd=commands[k];var r=cmd.Rect;
                Inset(r,Hot(k)?brown:edge,k==8?green:Hot(k)?ivory:cmd.Enabled?pale:new Color(220,177,123));
                if(k<2)Icon(k==0?4:2,r.Center.X-26,r.Y+9,52);
                else if(k==2||k==4)
                    b.Draw(equipment,R(r.Center.X-30,r.Y+4,60,60),new Rectangle((k==2?7:2)*24,0,24,24),cmd.Enabled?Color.White:Color.White*.6f);
                else if(k<6){
                    var item=ItemRegistry.GetDataOrErrorItem("(O)"+(k==3?102:74));
                    b.Draw(item.GetTexture(),R(r.Center.X-24,r.Y+10,48,48),item.GetSourceRect(),cmd.Enabled?Color.White:Color.White*.53f);
                }
                if(k==6)Icon(3,r.X+13,r.Y+12,38);
                Label(cmd.Label,r.X+(k==6?55:8),r.Y+(k<6?65:r.Height/2-13),r.Width-(k==6?58:16),k==8?ivory:cmd.Enabled?brown:rust,1,true);
            }
            string info=hover switch {1 when Departing=>"Set depth once at sea.",4 when !Has(2)=>"Install the livewell at the shipyard.",5 when Rank<20=>"Requires Fishing 20.",6 when Departing=>"Leave the docked ship.",6=>"Free return. Sell packed fish.",_=>notice};
            if(!Departing&&new Rectangle(28,438,672,96).Contains(mouse))
            {
                var entry=Pool[(mouse.X-28)*Pool.Length/672];
                info=entry.Name+"   "+(entry.Depth>MaxDepth?"Beyond your line":entry.Active?"Set depth":entry.Rule);
            }
            if(info!="")drawHoverText(b,info,font);
            return;
        }
        var bounds=R(MapX,MapY,672,444);
        waterMap??=helper.GameContent.Load<Texture2D>(ChartLayout.WaterAsset);
        b.Draw(waterMap,bounds,Color.White);
        DrawCoast(b);
        landmarkArt??=map.Landmarks.Select(a=>helper.ModContent.Load<Texture2D>($"assets/map-{a.Sprite}.png")).ToArray();
        for(int i=0;i<map.Landmarks.Length;i++)
        {
            var a=map.Landmarks[i];
            if(a.Sprite=="port"&&!Departing)continue;
            b.Draw(landmarkArt[i],R(MapX+a.X,MapY+a.Y,a.Width,a.Height),Color.White);
        }
        var origin=map.Regions.Single(r=>r.Area==Here.Area);
        var target=map.Regions.Single(r=>r.Area==DestinationArea);
        bool departing=Departing;
        var from=departing?new Vector2(map.Port[0],map.Port[1]):new Vector2(origin.X,origin.Y);
        var to=new Vector2(target.X,target.Y);
        int dots=(int)(Vector2.Distance(from,to)/14);
        for(int j=0;j<dots;j++)
        {
            float t=(j+clock%1)/dots;
            if(t<.1f)continue;
            var pos=Vector2.Lerp(from,to,t);
            int x=MapX+(int)pos.X,y=MapY+(int)pos.Y-(int)(Math.Sin(t*Math.PI)*(departing?-12:22));
            Fill(x-3,y-3,6,6,new Color(39,68,121));Fill(x-3,y-3,5,4,pale);
        }
        int count=map.Regions.Length;
        for(int i=0;i<count;i++)
        {
            var pin=map.Regions[i];
            int x=MapX+pin.X,y=MapY+pin.Y;
            bool active=pin.Area==DestinationArea;
            bool locked=!ModEntry.RouteUnlocked(pin.Area);
            if(!departing&&pin.Area==Here.Area)continue;
            Icon(locked?7:6,x-19,y-31,40);
            if(active||hover==i)
            {
                int yy=y-44+(int)(Math.Sin(clock*4)*2);
                for(int t=0;t<4;t++)Fill(x-8+t*3,yy+t*3,21-t*6,3,brown);
                for(int t=0;t<3;t++)Fill(x-5+t*3,yy+t*3,15-t*6,3,Color.Gold);
            }
        }
        int vessel=Array.FindIndex(map.Landmarks,a=>a.Sprite=="port");
        if(!departing&&vessel>=0)
            b.Draw(landmarkArt[vessel],R(MapX+origin.X-24,MapY+origin.Y-22,48,36),Color.White);
        var portrait=R(MapX+(int)from.X-15,MapY+(int)from.Y-(departing?66:56),32,32);
        Player.FarmerRenderer.drawMiniPortrat(b,portrait.Location.ToVector2(),.00011f,scale*2f,2,Player,1);
        int area=DestinationArea;
        Label(Sea.Areas[area],791,35,238,brown,1.2f,true);
        int lineLimit=Sea.Limit(Rank,Has(5));
        bool open=ModEntry.RouteUnlocked(area);
        string? tip=null;
        for(int dir=0;dir<2;dir++)
        {
            int k=count+8+dir;
            var r=commands[k].Rect;
            Inset(r,Hot(k)?brown:edge,Hot(k)?ivory:pale);
            for(int j=0;j<6;j++)Fill(r.Center.X+(dir==0?1:-1)*(j-3)*3,r.Center.Y-2-j*2,4,4+j*4,brown);
        }
        if(open)
        {
            Icon(1,733,96,33);
            Label(Flow(sites[area],CurrentAt(sites[area])),772,99,162,brown,.93f);
            Icon(2,944,95,35);
            Label($"{(area==2&&Has(5)?160:Sea.Floors[area])} m",984,98,106,brown);
            // Always show the school, even when it is on the other list page,
            // inactive in this weather/time, or beyond this fisher's line.
            // Region selection makes these details accessible without a mouse.
            var school=DailySchool(area);
            string status=SchoolStatus(school,lineLimit,PreviewRod);
            Inset(SchoolSummary,schoolBlue,ivory);
            SchoolMark(SchoolSummary.X+13,SchoolSummary.Y+8,schoolBlue);
            Label($"Today's school: {school.Name} ({school.Depth} m)",SchoolSummary.X+43,SchoolSummary.Y+3,SchoolSummary.Width-52,schoolBlue,.87f);
            Label($"+{SchoolBonusPercent}% weight · {status} · {school.Rule}",SchoolSummary.X+13,SchoolSummary.Y+24,SchoolSummary.Width-26,
                status=="Active now"?green:rust,.81f);
            if(SchoolSummary.Contains(mouse))tip=SchoolTip(school,lineLimit);
        }
        if(open&&MaxFirst>0)
        {
            Inset(ScrollTrack,edge,new Color(187,118,60));
            Inset(Thumb,brown,draggingList||Thumb.Contains(mouse)?ivory:pale);
            for(int t=-1;t<=1;t++)Fill(1072,Thumb.Center.Y+7*t,12,3,edge);
        }
        for(int j=0;j<PageSize&&open;j++)
        {
            int k=count+j;
            var fish=ChartPool[firstFish+j];
            var r=commands[k].Rect;
            bool chosen=aim==firstFish+j&&commands[k].Enabled;
            int x=r.X,y=r.Y;
            bool reachable=fish.Depth<=lineLimit;
            Inset(r,chosen?green:Hot(k)?brown:edge,Hot(k)?ivory:pale);
            if(chosen)Fill(x+3,y+3,5,r.Height-6,green);
            var data=ItemRegistry.GetDataOrErrorItem("(O)"+fish.ItemId);
            b.Draw(data.GetTexture(),R(x+14,y+5,54,54),data.GetSourceRect(),fish.Active?Color.White:Color.White*.45f);
            Label(fish.Name,x+73,y+6,160,brown,1);
            Label(fish.Rule,x+73,y+34,158,fish.Active?green:rust,.86f);
            bool school=IsDailySchool(area,firstFish+j);
            if(school)SchoolMark(x+238,y+7,schoolBlue);
            if(chosen)Icon(8,x+235,y+(school?33:19),26);
            Label($"{fish.Depth} m",x+266,y+19,59,reachable?brown:Color.Firebrick,.93f);
            if(hover==k)tip=school?SchoolTip(fish,lineLimit):!fish.Active?$"Available: {fish.Rule}":!reachable?$"Beyond your {lineLimit} m line.":
                $"Favor {fish.Name} at {fish.Depth} m. Other fish can still bite.";
        }
        if(!open)
        {
            Inset(new(730,90,360,444),edge,pale);
            Icon(7,861,160,98);
            Label($"Farm Fishing {Sea.Gates[area]}",752,278,316,brown,1.28f,true);
            Label($"Farm level    {ModEntry.FarmRank}",752,327,316,rust,1,true);
            for(int j=0;j<3;j++)b.Draw(icons,R(798+j*80,395,64,64),new Rectangle((area*3+j)*16,0,16,16),brown*.5f);
        }
        for(int k=count+5;k<count+8;k++)
        {
            var cmd=commands[k];var r=cmd.Rect;
            bool sail=k==count+5,primary=sail&&cmd.Enabled;
            Inset(r,Hot(k)?brown:primary?new Color(21,68,52):edge,
                primary?(Hot(k)?new Color(49,133,95):green):Hot(k)?ivory:cmd.Enabled?pale:new Color(220,177,123));
            if(!sail)Icon(k==count+6?4:3,r.X+13,r.Y+12,38);
            bool paid=primary&&destinationSite!=index;
            if(primary&&!paid)Icon(8,r.X+22,r.Y+10,42);
            if(paid)
            {
                Icon(0,r.Right-96,r.Y+13,36);
                Label(Energy(destinationSite).ToString(),r.Right-52,r.Y+18,44,ivory,1);
            }
            Label(cmd.Label,r.X+(sail?36:58),r.Y+17,r.Width-(paid?148:sail?72:66),primary?ivory:cmd.Enabled?brown:rust,sail?1.13f:1,true);
        }
        string hint=Rank>=20&&Read("giant")!=day.ToString()?(track==3?"Abyss   285 m":$"Wake   {Sea.Areas[track+1]}"):
            area==4&&Read("salvage")!=day.ToString()?"Wreck nearby":$"Fishing level {Rank}";
        Label(hint,260,569,226,brown,.95f,true);
        if(hover>=0&&hover<count)
        {
            var pin=map.Regions[hover];
            tip=Sea.Areas[pin.Area]+(!ModEntry.RouteUnlocked(pin.Area)?$" (Fishing {Sea.Gates[pin.Area]})":
                $"\n{SchoolTip(DailySchool(pin.Area),lineLimit)}");
        }
        if(hover==count+8||hover==count+9)tip=hover==count+8?"Previous region":"Next region";
        if(hover==count+6)tip="Set line depth, upgrade the ship or open your log.";
        if(hover==count+7)tip=Departing?"Leave the docked ship.":ModEntry.AtHelm?"Free return. Sell packed fish.":"Only the captain can return the crew.";
        if(hover==count+5&&open&&destinationSite!=index&&ModEntry.AtHelm)tip=$"Passage costs {Energy(destinationSite)} energy.";
        if(Rank>=20&&Read("giant")!=day.ToString()&&new Rectangle(260,552,226,62).Contains(mouse))
            tip=track==3?$"Fish at 285 m. Bait: {(BaitCost==0?"Free":Sea.Species[Bait].Name)}":$"Choose Track wake in the ship menu.  {track}/3";
        if(notice!="")tip=notice;
        if(tip!=null)drawHoverText(b,tip,font);
    }
}
