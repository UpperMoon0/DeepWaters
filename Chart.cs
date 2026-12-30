using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;

namespace DeepWaters;

internal sealed class ChartLayout
{
    internal const string WaterAsset="Mods/NsTut.DeepWaters/ChartWater";
    public record Art(string Sprite,int Area,int X,int Y,int Width,int Height);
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
            pixels[y*w+x]=new Color((int)c.R/5*5,(int)c.G/8*8,(int)c.B/6*6);
        }
        var rng=new Random(314);
        for(int n=0;n<440;n++)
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
    private int destinationSite;
    private int DestinationArea=>destinationSite/3;
    private const int MapX=22,MapY=26;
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
            if(new Rectangle(MapX+a.X,MapY+a.Y,a.Width,a.Height).Contains(p))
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
            Button(new(MapX+pin.X-48,MapY+pin.Y-30,96,69),Sea.Areas[area],()=>{
                destinationSite=area==Here.Area?index:area*3;
                notice="";
                Actions();
            });
        }
        bool unlocked=Rank>=Sea.Gates[DestinationArea];
        for(int i=0;i<3;i++)
        {
            int n=DestinationArea*3+i;
            Button(new(708,101+100*i,230,96),((char)('A'+i)).ToString(),()=>{
                destinationSite=n;notice="";Actions();
            },unlocked);
        }
        bool here=destinationSite==index;
        Button(new(708,409,230,52),!unlocked?$"Fishing {Sea.Gates[DestinationArea]} required":
            here?(Departing?"Sail to A    Free":"Go to deck"):!ModEntry.AtHelm?"Captain sets course":$"Sail to {(char)('A'+destinationSite%3)}    -{Energy(sites[destinationSite])} energy",
            ()=>{if(here)FishFromDeck();else Sail(destinationSite);},unlocked&&(here||ModEntry.AtHelm));
        Button(new(708,468,230,52),"Ship menu",Back);
        Button(new(MapX+chart.Port[0]-36,MapY+chart.Port[1]-36,72,72),"Return to port",Ashore,ModEntry.AtHelm);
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
            b.DrawString(font,s,pt,c,0,Vector2.Zero,scale*z,SpriteEffects.None,1);
        }
        void PanelBox(Rectangle rect,Color tint)
        {
            var d=R(rect.X,rect.Y,rect.Width,rect.Height);
            drawTextureBox(b,d.X,d.Y,d.Width,d.Height,tint);
        }
        var brown=Game1.textColor;
        var rust=new Color(150,53,26);
        var green=new Color(36,99,58);
        int hover=ChartHit(mouse);
        bool Hot(int n)=>commands[n].Enabled&&(n==selected||hover==n);
        PanelBox(new(-4,0,968,570),Color.White);
        Fill(MapX-3,MapY-3,678,450,new Color(152,72,33));
        var bounds=R(MapX,MapY,672,444);
        waterMap??=helper.GameContent.Load<Texture2D>(ChartLayout.WaterAsset);
        b.Draw(waterMap,bounds,Color.White);
        landmarkArt??=map.Landmarks.Select(a=>helper.ModContent.Load<Texture2D>($"assets/map-{a.Sprite}.png")).ToArray();
        for(int i=0;i<map.Landmarks.Length;i++)
        {
            var a=map.Landmarks[i];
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
            var pos=Vector2.Lerp(from,to,t);
            int x=MapX+(int)pos.X,y=MapY+(int)pos.Y-(int)(Math.Sin(t*Math.PI)*22);
            Fill(x-3,y-3,6,6,new Color(39,68,121));Fill(x-3,y-3,5,4,Paper);
        }
        int count=map.Regions.Length;
        for(int i=0;i<count;i++)
        {
            var pin=map.Regions[i];
            int x=MapX+pin.X,y=MapY+pin.Y;
            bool active=pin.Area==DestinationArea;
            bool locked=Rank<Sea.Gates[pin.Area];
            var outline=new Color(81,39,33);
            Fill(x-3,y-19,6,23,outline);
            Fill(x-2,y-17,2,17,Paper);
            Fill(x-2,y-19,20,15,outline);
            Fill(x,y-17,16,10,locked?Color.SlateGray:active?Color.Gold:new Color(223,60,31));
            Fill(x,y-17,3,10,Paper);
            Fill(x+3,y-17,13,2,locked?Color.LightGray:active?Color.LightYellow:new Color(255,148,61));
            Fill(x+3,y-10,13,3,locked?Color.DimGray:active?new Color(232,129,25):new Color(177,47,32));
            Fill(x-8,y+3,16,3,new Color(35,75,139));
            Fill(x-6,y,12,3,Color.White);
            if(active||Hot(i))
            {
                int yy=y-36+(int)(Math.Sin(clock*4)*2);
                for(int t=0;t<4;t++)Fill(x-8+t*3,yy+t*3,21-t*6,3,outline);
                for(int t=0;t<3;t++)Fill(x-5+t*3,yy+t*3,15-t*6,3,Color.Gold);
            }
        }
        var portrait=R(MapX+(int)from.X-42,MapY+(int)from.Y-32,32,32);
        Player.FarmerRenderer.drawMiniPortrat(b,portrait.Location.ToVector2(),.00011f,scale*2f,2,Player,1);
        int area=DestinationArea;
        Label(Sea.Areas[area],706,29,233,brown,1.25f,true);
        Label($"Fishing {Rank}    {(int)Player.Stamina} energy",708,65,230,rust,.93f,true);
        string[] currents={"Calm","Steady","Rough","Storm"};
        for(int j=0;j<3;j++)
        {
            int n=area*3+j,k=count+j;
            var cmd=commands[k];var r=cmd.Rect;var site=sites[n];
            bool chosen=n==destinationSite;
            if(chosen||Hot(k))Fill(r.X,r.Y,r.Width,r.Height,new Color(255,239,177)*.65f);
            Fill(r.X,r.Y,r.Width,2,new Color(196,113,54));
            Label($"{cmd.Label}   {currents[CurrentAt(site)]} current",r.X+11,r.Y+7,210,chosen?rust:brown);
            string school=Has(3)?Sea.Species[area*3+site.School].Name:Sea.Depth(area,site.School)+" m";
            Label(cmd.Enabled?"School   "+school:"Fishing "+Sea.Gates[area],r.X+11,r.Y+35,208,brown,.94f);
            string flags=(site.Wreck?"Wreck   ":"")+(Wake(n)?"Wake   ":"")+(n==index?(departing?"Free":"Here"):cmd.Enabled?$"{Energy(site)} energy":"Locked");
            Label(flags,r.X+11,r.Y+62,208,green,.93f);
        }
        for(int k=count+3;k<count+5;k++)
        {
            var cmd=commands[k];var r=cmd.Rect;
            PanelBox(r,Hot(k)?Color.Wheat:Color.White);
            Label(cmd.Label,r.X+16,r.Y+13,r.Width-32,cmd.Enabled?brown:Color.SaddleBrown,1,true);
        }
        var at=Departing?"Stardew Valley":Sea.Areas[Here.Area]+" "+(char)('A'+index%3);
        if(scale>=1.3f)StardewValley.BellsAndWhistles.SpriteText.drawStringWithScrollCenteredAt(b,at,R(358,483,1,1).X,R(358,483,1,1).Y);
        else Label(at,MapX,483,672,brown,1.1f,true);
        string hint=Rank>=20?(Read("giant")==day.ToString()?"Giant recorded today.":track==3?
            $"Giant at Abyss {(char)('A'+Trail)}. Fish at 285 m. Bait: {(BaitCost==0?"Free":Sea.Species[Bait].Name)}":
            $"Wake at {Sea.Areas[track+1]} {(char)('A'+Trail)}. Choose Track wake in the ship menu.  {track}/3"):
            "Choose a region, then a fishing site.   "+(Game1.isRaining?"Rain strengthens currents.":"Sites change each morning.");
        Label(notice!=""?notice:hint,28,528,902,notice!=""?rust:brown,.9f,true);
        int focus=hover>=0?hover:selected;
        if(focus<count||focus==commands.Count-1)
        {
            var tip=commands[focus].Label;
            if(focus<count&&Rank<Sea.Gates[map.Regions[focus].Area])tip+=" (Fishing "+Sea.Gates[map.Regions[focus].Area]+")";
            if(hover>=0)drawHoverText(b,tip,Game1.smallFont);
            else if(focus==commands.Count-1)
                drawHoverText(b,tip,Game1.smallFont,overrideX:R(36,170,1,1).X,overrideY:R(36,170,1,1).Y);
        }
    }
}
