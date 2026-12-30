using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

internal sealed class ChartLayout
{
    internal const string WaterAsset="Mods/NsTut.DeepWaters/ChartWater";
    public record Art(string Sprite,int Area,int X,int Y,int Size);
    public record Pin(int Area,int X,int Y);
    public string[] Water {get;set;}=null!;
    public string[] Palette {get;set;}=null!;
    public Art[] Landmarks {get;set;}=null!;
    public int[] Port {get;set;}=null!;
    public Pin[] Regions {get;set;}=null!;

    // Sample a small depth grid once. Perturb the contours to break up straight tile edges.
    public Texture2D RenderWater()
    {
        var colors=Palette.Select(hex=>new Color(Convert.ToInt32(hex[..2],16),
            Convert.ToInt32(hex[2..4],16),Convert.ToInt32(hex[4..],16))).ToArray();
        int w=Water[0].Length*8,h=Water.Length*8;
        var pixels=new Color[w*h];
        Color Tile(int x,int y)=>colors[Water[Math.Clamp(y,0,Water.Length-1)][Math.Clamp(x,0,Water[0].Length-1)]-'0'];
        for(int y=0;y<h;y++)
        for(int x=0;x<w;x++)
        {
            float u=x/8f-.5f+.35f*MathF.Sin(y*.23f)+.13f*MathF.Sin((x+y)*.56f);
            float v=y/8f-.5f+.29f*MathF.Cos(x*.32f);
            int i=(int)MathF.Floor(u),j=(int)MathF.Floor(v);
            var c=Color.Lerp(Color.Lerp(Tile(i,j),Tile(i+1,j),u-i),
                Color.Lerp(Tile(i,j+1),Tile(i+1,j+1),u-i),v-j);
            pixels[y*w+x]=c;
        }
        var texture=new Texture2D(Game1.graphics.GraphicsDevice,w,h);
        texture.SetData(pixels);
        return texture;
    }
}

internal sealed partial class Voyage
{
    private ChartLayout? chart;
    private int destinationSite;
    private int DestinationArea=>destinationSite/3;
    private const int MapX=16,MapY=76;
    private bool Wake(int site)=>Rank>=20&&Read("giant")!=day.ToString()&&site==(track+1)*3+Trail;
    internal void OpenChart()
    {
        Go(View.Chart);
        Game1.activeClickableMenu=this;
    }

    private bool Departing=>Game1.currentLocation.Name=="Beach"&&ModEntry.Trip.Leg==0&&ModEntry.AtHelm;
    private int ChartHit(Point p)
    {
        int button=commands.FindIndex(c=>c.Rect.Contains(p));
        if(button>=0)return button;
        foreach(var a in chart!.Landmarks.Reverse())
            if(new Rectangle(MapX+a.X,MapY+a.Y,a.Size,a.Size).Contains(p))
                return a.Area<0?commands.Count-1:Array.FindIndex(chart.Regions,pin=>pin.Area==a.Area);
        return -1;
    }

    private void ChartActions()
    {
        chart??=helper.Data.ReadJsonFile<ChartLayout>("assets/chart.json")!;
        void Button(Rectangle rect,string label,Action run,bool enabled=true)=>commands.Add(new(rect,label,run,enabled));
        foreach(var pin in chart.Regions)
        {
            int area=pin.Area;
            Button(new(MapX+pin.X-81,MapY+pin.Y-15,162,64),Sea.Areas[area],()=>{
                destinationSite=area==Here.Area?index:area*3;
                notice="";
                Actions();
            });
        }
        bool unlocked=Rank>=Sea.Gates[DestinationArea];
        for(int i=0;i<3;i++)
        {
            int n=DestinationArea*3+i;
            Button(new(704,121+96*i,240,88),((char)('A'+i)).ToString(),()=>{
                destinationSite=n;notice="";Actions();
            },unlocked);
        }
        bool here=destinationSite==index;
        Button(new(704,419,240,47),!unlocked?$"Fishing {Sea.Gates[DestinationArea]} required":
            here?(Departing?"Sail to A    Free":"Go to deck"):!ModEntry.AtHelm?"Captain sets course":$"Sail to {(char)('A'+destinationSite%3)}    -{Energy(sites[destinationSite])} energy",
            ()=>{if(here)FishFromDeck();else Sail(destinationSite);},unlocked&&(here||ModEntry.AtHelm));
        Button(new(704,477,240,47),"Ship menu",Back);
        Button(new(MapX+chart.Port[0]-69,MapY+chart.Port[1]+6,138,34),"Return to port",Ashore,ModEntry.AtHelm);
    }
    private Texture2D[]? landmarkArt;
    private Texture2D? waterMap;
    private void DrawChart(SpriteBatch b)
    {
        var map=chart!;
        var mouse=Local(Game1.getMouseX(),Game1.getMouseY());
        var font=Game1.smallFont;
        void Fill(int x,int y,int w,int h,Color c)=>b.Draw(Game1.staminaRect,R(x,y,w,h),c);
        void Label(string s,int x,int y,int width,Color c,float size=1,bool center=false)
        {
            var measure=font.MeasureString(s);
            float z=Math.Min(size,width/Math.Max(1,measure.X));
            if(center)x+=(int)((width-measure.X*z)/2);
            var pt=R(x,y,1,1).Location.ToVector2();
            b.DrawString(font,s,pt+new Vector2(scale,2*scale),Ink,0,Vector2.Zero,scale*z,SpriteEffects.None,1);
            b.DrawString(font,s,pt,c,0,Vector2.Zero,scale*z,SpriteEffects.None,1);
        }
        void Frame(Rectangle rect,Color edge,Color inside)
        {
            Fill(rect.X,rect.Y,rect.Width,rect.Height,edge);
            Fill(rect.X+2,rect.Y+2,rect.Width-4,rect.Height-4,inside);
        }
        int hover=ChartHit(mouse);
        bool Hot(int n)=>commands[n].Enabled&&n==(hover<0?selected:hover);
        Fill(5,5,950,55,Panel);
        Label("Tidefin   /   Sea chart",20,16,263,Gold,1.18f);
        Label(Departing?"Stardew Valley pier":$"Now at   {Sea.Areas[Here.Area]}  {(char)('A'+index%3)}",306,20,319,Paper);
        Label($"Fishing {Rank}     {Math.Floor(Player.Stamina)} energy",654,20,285,Aqua,1,true);
        Frame(new(MapX-2,MapY-2,676,452),Gold,Ink);
        var bounds=R(MapX,MapY,672,448);
        waterMap??=helper.GameContent.Load<Texture2D>(ChartLayout.WaterAsset);
        b.Draw(waterMap,bounds,Color.White);
        waves??=helper.ModContent.Load<Texture2D>("assets/surface.png");
        var frame=ModEntry.SurfaceFrame();
        frame.Width=336;frame.Height=224;
        b.Draw(waves,bounds,frame,Color.White*.36f);
        landmarkArt??=map.Landmarks.Select(a=>helper.ModContent.Load<Texture2D>($"assets/map-{a.Sprite}.png")).ToArray();
        for(int i=0;i<map.Landmarks.Length;i++)
        {
            var a=map.Landmarks[i];
            b.Draw(landmarkArt[i],R(MapX+a.X,MapY+a.Y,a.Size,a.Size),Color.White);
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
            var pos=Vector2.Lerp(from,to,t);
            int x=MapX+(int)pos.X,y=MapY+(int)pos.Y-(int)(Math.Sin(t*Math.PI)*22);
            Fill(x-3,y-3,7,7,Ink);Fill(x-2,y-2,5,5,Gold);
        }
        int count=map.Regions.Length;
        for(int i=0;i<count;i++)
        {
            var pin=map.Regions[i];
            int x=MapX+pin.X,y=MapY+pin.Y;
            bool active=pin.Area==DestinationArea,here=pin.Area==Here.Area&&!departing;
            bool locked=Rank<Sea.Gates[pin.Area];
            Color color=active?Gold:here?Aqua:locked?Dim:Paper;
            if(Hot(i)||active)Fill(x-16,y-10,32,20,color*.65f);
            Fill(x-12,y-8,24,16,Ink);Fill(x-8,y-12,16,24,Ink);
            Fill(x-8,y-5,16,10,color);Fill(x-5,y-8,10,16,color);
            if(locked)
            {
                Fill(x-5,y-6,10,11,Ink);Fill(x-3,y-4,6,4,color);
            }
            else Fill(x-4,y-4,8,8,Ink);
            var r=commands[i].Rect;
            Frame(new(r.X,y+15,r.Width,32),Hot(i)?Paper:color,Ink);
            Label(Sea.Areas[pin.Area],r.X+5,y+19,r.Width-10,color,1,true);
            if(here)ModEntry.DrawVessel(b,boat,pennant,R(x-34,y-51,68,37),Color.White);
        }
        int area=DestinationArea;
        Label(Sea.Areas[area],705,79,238,Gold,1.23f,true);
        string[] currents={"Calm","Steady","Rough","Storm"};
        for(int j=0;j<3;j++)
        {
            int n=area*3+j,k=count+j;
            var cmd=commands[k];var r=cmd.Rect;var site=sites[n];
            bool chosen=n==destinationSite;
            var color=chosen?Gold:cmd.Enabled?Paper:Dim;
            Frame(r,Hot(k)?Aqua:chosen?Gold:Panel,chosen?new Color(52,67,78):Panel);
            Label($"{cmd.Label}   {currents[CurrentAt(site)]} current",r.X+12,r.Y+7,215,color);
            string school=Has(3)?Sea.Species[area*3+site.School].Name:Sea.Depth(area,site.School)+" m";
            Label(cmd.Enabled?"School   "+school:"Fishing "+Sea.Gates[area],r.X+12,r.Y+32,216,cmd.Enabled?Aqua:Dim,.94f);
            string flags=(site.Wreck?"Wreck   ":"")+(Wake(n)?"Wake   ":"")+(n==index?(departing?"Free":"Here"):cmd.Enabled?$"{Energy(site)} energy":"Locked");
            Label(flags,r.X+12,r.Y+57,216,Wake(n)||site.Wreck?Gold:Paper,.9f);
        }
        for(int k=count+3;k<commands.Count;k++)
        {
            var cmd=commands[k];var r=cmd.Rect;
            var color=cmd.Enabled?(k==count+3?Gold:Paper):Dim;
            Frame(r,Hot(k)?Aqua:color,Hot(k)?new Color(111,62,42):Ink);
            Label(cmd.Label,r.X+5,r.Y+(r.Height-24)/2,r.Width-10,color,1,true);
        }
        string hint=Rank>=20?(Read("giant")==day.ToString()?"Giant recorded today.":track==3?
            $"Giant at Abyss {(char)('A'+Trail)}. Fish at 285 m. Bait: {(BaitCost==0?"Free":Sea.Species[Bait].Name)}":
            $"Wake at {Sea.Areas[track+1]} {(char)('A'+Trail)}. Choose Track wake in the ship menu.  {track}/3"):
            "Choose a region, then a fishing site.   "+(Game1.isRaining?"Rain strengthens currents.":"Sites change each morning.");
        Label(notice!=""?notice:hint,16,535,928,notice!=""?Gold:Paper,1,true);
    }
}
