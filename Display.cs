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
        int w=view is View.Chart or View.Deck?1120:960,h=view is View.Chart or View.Deck?640:view==View.Yard?666:view==View.Cast&&Has(3)?654:570;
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
        var mouse=Local(Game1.getMouseX(),Game1.getMouseY());
        var edge=new Color(190,122,61);
        var pale=new Color(255,246,204);
        chartSymbols??=helper.ModContent.Load<Texture2D>("assets/map-symbols.png");
        void Mark(int id,int x,int y,int size)=>b.Draw(chartSymbols,R(x,y,size,size),new Rectangle(id*16,0,16,16),Color.White);
        void Gear(int id,int x,int y,int size)=>b.Draw(equipment,R(x,y,size,size),new Rectangle(id*24,0,24,24),Color.White);
        void Center(string label,int mid,int y,int width,Color c,float z=1)
        {
            int n=(int)Math.Min(width,Game1.smallFont.MeasureString(label).X*z);
            Text(label,mid-n/2,y,c,width,z);
        }
        void Card(Rectangle r,bool focus=false)
        {
            Box(r.X,r.Y,r.Width,r.Height,focus?Aqua:edge);
            Box(r.X+3,r.Y+3,r.Width-6,r.Height-6,focus?pale:Panel);
            Box(r.X+3,r.Y+3,r.Width-6,3,Color.White*.38f);
            Box(r.X+3,r.Bottom-7,r.Width-6,4,Gold*.18f);
        }
        void Gauge(int x,int y,int w,float progress)
        {
            Box(x,y,w,14,Gold);
            Box(x+2,y+2,w-4,10,edge);
            int filled=(int)((w-4)*Math.Clamp(progress,0,1));
            Box(x+2,y+2,filled,10,Aqua);
            Box(x+2,y+2,filled,3,Color.LightGreen*.7f);
        }
        var panel=R(-6,-5,972,view==View.Yard?676:view==View.Cast&&Has(3)?664:580);
        drawTextureBox(b,panel.X,panel.Y,panel.Width,panel.Height,Color.White);
        Box(26,67,908,3,edge);
        string title=view switch {
            View.Yard=>"Shipyard",View.Guide=>"Lure guide",View.Log=>"Field log",View.Cast=>"Line depth",
            View.Release=>"Release",View.Tank=>"Livewell",_=>"Specialization"
        };
        if(view==View.Yard)Gear(7,32,12,50);
        else if(view==View.Tank)Gear(2,32,12,50);
        else if(view is View.Log or View.Guide)Icon(102,36,15,42);
        else if(view==View.Career)Icon(74,36,15,42);
        else Mark(view==View.Cast?2:5,34,15,44);
        Text(title,93,20,Paper,316,1.28f);
        if(view==View.Yard)
        {
            Icon(0,496,16,40);
            Text($"Fishing {Rank}",544,23,Aqua,150);
            Center($"{Player.Money:N0}g",824,20,202,Gold,1.2f);
        }
        else
        {
            ModEntry.DrawVessel(b,boat,pennant,R(585,12,92,48),Color.White);
            Center(Departing?"Stardew Valley":Sea.Areas[Here.Area],802,23,234,Paper);
        }
        string? tip=null;
        int hover=commands.FindIndex(c=>c.Rect.Contains(mouse));
        int focusIndex=hover>=0?hover:selected;
        switch(view)
        {
            case View.Yard:
                int inspecting=fitting>=0?fitting:focusIndex is >=0 and <7?focusIndex:0;
                for(int i=0;i<Sea.Parts.Length;i++)
                {
                    var part=Sea.Parts[i];
                    var slot=YardSlot(i);
                    int x=slot.X,y=slot.Y,mid=slot.Center.X;
                    bool installed=Has(i),locked=ModEntry.FarmRank<part.Rank;
                    bool focus=inspecting==i;
                    Card(slot,focus);
                    Gear(i,mid-46,y+4,92);
                    if(installed)Mark(8,x+167,y+11,36);
                    else if(locked)Mark(7,x+168,y+11,34);
                    Center(part.Name,mid,y+93,192,Paper,1.12f);
                    Center(part.Effect,mid,y+123,196,Dim,.87f);
                    if(!installed)
                    {
                        bool busy=ModEntry.Refit?.Part==i;
                        Center(busy?"Installing":locked?$"Fishing {part.Rank}":$"{part.Cost:N0}g   {part.Nights} night{(part.Nights==1?"":"s")}",
                            mid,y+149,189,busy?Color.DarkSlateBlue:locked||Player.Money<part.Cost?Color.Firebrick:Aqua,.94f);
                    }
                }
                var summary=YardSlot(7);
                Card(summary);
                ModEntry.DrawVessel(b,boat,pennant,R(summary.X+22,summary.Y+14,172,102),Color.White);
                int fitted=Enumerable.Range(0,7).Count(Has);
                Center($"{fitted} / 7 upgrades",summary.Center.X,summary.Y+120,194,Aqua);
                Gauge(summary.X+24,summary.Y+155,168,fitted/7f);
                var job=Sea.Parts[inspecting];
                Card(new(32,484,894,101));
                Text($"{job.Name}   {job.Cost:N0}g   {job.Nights} night{(job.Nights==1?"":"s")} in port",46,491,Paper,856,.95f);
                for(int m=0;m<job.Materials.Length;m++)
                {
                    var supply=job.Materials[m];
                    int x=46+m*292,held=Player.Items.CountId(supply.Key);
                    var obj=ItemRegistry.GetDataOrErrorItem(supply.Key);
                    b.Draw(obj.GetTexture(),R(x,523,46,46),obj.GetSourceRect(),Color.White);
                    Text(supply.Name,x+53,519,Dim,213,.9f);
                    Text($"{held} / {supply.Count}",x+53,546,held>=supply.Count?Aqua:Color.Firebrick,206,.87f);
                }
                string? reason=ModEntry.TransferPending?"Waiting for the shipyard...":ModEntry.RefitBlocker(Player,inspecting);
                Text(reason??(fitting<0?"Select a fitting to review.":"Confirm to start work."),36,606,
                    reason!=null?Gold:Aqua,fitting>=0?318:694,.91f);
                break;
            case View.Log:
                for(int i=0;i<9;i++)
                {
                    int id=page*9+i,x=34+300*(i%3),y=83+137*(i/3);
                    bool seen=Read("seen"+id)!="";
                    var rect=new Rectangle(x,y,290,127);
                    Card(rect,rect.Contains(mouse));
                    Icon(id,x+7,y+23,80,seen?Color.White:Ink*.84f);
                    Text(seen?Sea.Species[id].Name:"???",x+99,y+17,Paper,179,1.07f);
                    Text(id<15?Sea.Areas[id/3]:id==17?"Wreck":"Migration",x+99,y+50,Dim,180,.88f);
                    Mark(id<15?2:6,x+96,y+80,30);
                    Text(id<15?Sea.Depth(id/3,id%3)+" m":id==17?"Salvage":id==15?"Spring / Summer":"Fall / Winter",x+132,y+82,Aqua,149,.88f);
                    if(rect.Contains(mouse))tip=id<15?FishingPools.Areas[id/3][id%3].Rule:seen?Sea.Species[id].Note:null;
                }
                int found=Enumerable.Range(0,18).Count(i=>Read("seen"+i)!="");
                Gauge(212,519,128,found/18f);
                Text($"{found}/18 recorded",358,514,Aqua,188);
                break;
            case View.Cast:
                Box(31,91,646,396,Gold);
                Water(98,94,576,390);
                DrawSounder(b);
                echoes.Clear();
                var rod=PreviewRod;
                bool bossReady=GiantReady(rod)&&InGiantBand(depth);
                var mix=rod==null?Array.Empty<(int Lane,double Weight)>():Mix(rod).OrderByDescending(c=>c.Weight).ToArray();
                double total=mix.Sum(c=>c.Weight);
                int topLane=bossReady?3:mix.Length==0?-1:mix[0].Lane;
                int schoolLane=FishingPools.Lane(Here.School);
                var school=DailySchool(Here.Area);
                var shoal=ShoalBounds();
                Span<Rectangle> taken=stackalloc Rectangle[Pool.Length+4];
                int used=0;
                taken[used++]=shoal;
                bool sonar=Has(3);
                Forecast forecast=sonar?Scan(rod):default;
                if(forecast.Band is {} band)
                {
                    int low=DepthY(band.Low),high=DepthY(band.High);
                    var mint=new Color(122,255,193);
                    Box(98,low-2,576,high-low+5,mint*.13f);
                    Box(121,low-2,5,high-low+5,mint);
                    Box(121,low-2,13,3,mint);
                    Box(121,high,13,3,mint);
                    Box(642,low-2,5,high-low+5,mint);
                    Box(634,low-2,13,3,mint);
                    Box(634,high,13,3,mint);
                }
                for(int i=0;i<Pool.Length+4;i++)
                {
                    if(i==schoolLane||!Visible(i))continue;
                    int col=i<3?i:i>=7?i-4:i+Pool.Length-3;
                    int column=(col*3)%13;
                    int preferred=column<6?149+column*38:438+(column-6)*30;
                    int y=DepthY(LaneDepth(i));
                    int size=i==3?56:42;
                    int columnX=SounderColumn(preferred,y,size,taken[..used]);
                    taken[used++]=new(columnX-size/2,y-size/2,size,size);
                    int x=columnX+(int)(MathF.Sin(clock*.76f+i)*4);
                    if(sonar)
                    {
                        var hit=new Rectangle(x-size/2,y-size/2,size,size);
                        echoes.Add((hit,i));
                        if(!draggingDepth&&hit.Contains(mouse))tip=LaneName(i);
                        if(i==Tracked)Box(hit.X,hit.Bottom,hit.Width,3,Color.Aquamarine);
                    }
                    Icon(Fish(i),x-size/2,y-size/2,size,LaneDepth(i)>MaxDepth?Ink*.28f:i==topLane?Color.Gold:sonar?Color.White:Ink*.87f);
                }
                bool eligible=school.Active&&school.Depth<=MaxDepth&&rod!=null&&RodAllows(rod,school.Id);
                for(int n=4;n>=0;n--)
                {
                    var r=ShoalMember(shoal,n,clock);
                    Color tint=!eligible?Color.LightSlateGray*.52f:n==0&&schoolLane==topLane?Color.Gold:
                        n==0?Color.White:n<=2?Color.White*.91f:Color.White*.80f;
                    Icon(school.Id,r.X,r.Y,r.Width,tint);
                }
                if(sonar)
                {
                    echoes.Add((shoal,schoolLane));
                    if(schoolLane==Tracked)Box(shoal.Center.X-22,shoal.Bottom,44,3,Color.Aquamarine);
                }
                if(!draggingDepth&&shoal.Contains(mouse))tip=SchoolTip(school,MaxDepth);
                Card(new(694,92,232,280));
                Center($"{depth:0.#} / {MaxDepth} m",810,105,196,Paper,1.2f);
                Gauge(722,146,176,depth/MaxDepth);
                Center(sonar?"Steady aim":"Nearby schools",810,172,200,Dim,.94f);
                if(mix.Length==0&&!bossReady)Center("No fish in reach",810,251,200,Dim);
                for(int j=0;j<(bossReady?1:Math.Min(3,mix.Length));j++)
                {
                    int lane=bossReady?3:mix[j].Lane;
                    double chance=bossReady?1:mix[j].Weight/total;
                    int y=206+51*j;
                    Icon(Fish(lane),706,y,42,sonar?Color.White:Ink);
                    if(sonar)
                    {
                        var row=new Rectangle(702,y,215,48);
                        echoes.Add((row,lane));
                        Text(LaneName(lane),755,y-2,Paper,157,.88f);
                        Gauge(755,y+26,87,(float)chance);
                        Text(Percent(chance),850,y+20,Aqua,66,.85f);
                        if(lane==Tracked||row.Contains(mouse))Box(699,y,4,42,Aqua);
                    }
                    else Gauge(760,y+15,146,(float)chance);
                }
                if(sonar)
                {
                    Card(new(31,501,895,94));
                    Icon(Fish(Tracked),104,524,48);
                    Text("TRACKING",162,516,Dim,151,.76f);
                    Text(LaneName(Tracked),162,542,Paper,156,1);
                    Box(396,512,2,70,edge);
                    if(forecast.Band is {} best)
                    {
                        string range=best.Low==best.High?$"{best.Best} m":$"{best.Low}-{best.High} m";
                        Text($"Best: {range}",414,512,Aqua,287,1);
                        Text($"Steady {Percent(forecast.Steady)}",414,545,Paper,132,.9f);
                        Text(Current==0?"Calm water":$"Full drift {Percent(forecast.Drift)}",555,545,Gold,151,.9f);
                    }
                    else Text(forecast.Reason??"",414,535,Color.Firebrick,294);
                    if(notice=="")Center("W/S: depth    Click fish or Q/E (LB/RB): track    X: set best    Odds at current setting",480,607,885,Dim,.92f);
                }
                else if(notice=="")Text("Drag or W / S. The cluster is today's school. Gold is the best bite.",38,515,Paper,876);
                break;
            case View.Release:
                Water(196,94,568,190);
                Icon(last,412,116,136);
                Center(Sea.Species[last].Name,480,294,540,Paper,1.15f);
                Center($"Release one for +{releaseXp} Fishing XP",480,326,550,Aqua);
                break;
            case View.Career:
                if(Career==null&&Spec=="")
                {
                    Icon(74,408,140,144);
                    Center("Choose a Fishing 15 profession in Skills first.",480,326,652,Paper);
                    break;
                }
                bool bio=Career=="biology"||Spec is "Naturalist" or "Oceanographer";
                Center(Spec==""?"Choose one permanent specialty":"Your specialty",480,87,520,Gold);
                for(int j=0;j<2;j++)
                {
                    string name=bio?(j==0?"Naturalist":"Oceanographer"):(j==0?"Hunter":"Captain");
                    var r=new Rectangle(62+j*430,132,406,280);
                    int mid=r.Center.X;
                    Card(r,Spec==name||Spec==""&&focusIndex==j);
                    if(bio&&j==0)Gear(2,mid-70,155,140);
                    else if(bio)Gear(3,mid-70,155,140);
                    else if(j==0)Icon(Boss,mid-70,155,140);
                    else ModEntry.DrawVessel(b,boat,pennant,R(mid-112,160,224,128),Color.White);
                    if(Spec==name)Mark(8,r.Right-59,r.Y+16,44);
                    Center(name,mid,311,350,Paper,1.28f);
                    Center(bio?(j==0?"Breed each night aboard":"Find a bonus school"):(j==0?"Giants require no bait":"Double trawl yield"),mid,358,364,Aqua);
                }
                break;
            case View.Guide:
            {
                Card(new(30,88,410,398));
                Center("Pick a livewell species",235,104,380,Paper,1.1f);
                for(int j=0;j<15;j++)
                {
                    var cell=commands[j].Rect;
                    Card(cell,j==guideFish);
                    Icon(j,cell.X+7,cell.Y+5,56);
                    if(hover==j)tip=Sea.Species[j].Name;
                }
                Icon(guideFish,50,395,68);
                Text(Sea.Species[guideFish].Name,132,397,Paper,282,1.13f);
                Text(Cues[Diet[guideFish]],132,438,Aqua,280);
                Center("Predators biting now",699,91,462,Paper,1.1f);
                for(int a=0;a<5;a++)
                {
                    int y=134+a*71;
                    var match=TargetFor(guideFish,a);
                    Card(new(456,y,472,66),a==index);
                    if(match!=null)Icon(match.Id,468,y+5,54);
                    else Gear(3,469,y+7,50);
                    Text(Sea.Areas[a]+(!ModEntry.RouteUnlocked(a)?$"  Lv {Sea.Gates[a]}":""),535,y+4,Dim,352,.88f);
                    Text(match?.Name??"Beyond line reach",535,y+29,Paper,258);
                    if(match!=null)Text($"{match.Depth} m",808,y+17,Aqua,108,1.08f);
                }
                Text("Keep two in the livewell to boost bites. The pair stays safe.",36,515,Dim,720);
                break;
            }
            case View.Tank:
            {
                bool stocked=Pair>=0;
                int stock=stocked?Pair:SelectedPair;
                Card(new(30,88,436,398));
                Center(stocked?"Breeding pair":"Choose a pair",248,104,390,Paper,1.15f);
                Box(48,146,400,206,Gold);
                Water(51,149,394,200);
                if(stock>=0)
                {
                    int swim=(int)(Math.Sin(clock*1.25f)*23);
                    Icon(stock,117+swim,177,94);
                    Icon(stock,272-swim,216,94);
                    if(stocked&&NightsLeft==0)Icon(stock,216-swim,262,48);
                    Center(Sea.Species[stock].Name,248,368,380,Aqua,1.14f);
                }
                else Center("No matching pair",248,367,380,Dim);
                if(stocked)
                {
                    var predator=Predator();
                    Card(new(488,88,444,198));
                    Card(new(488,300,444,186));
                    if(predator!=null)
                    {
                        Icon(predator.Id,507,114,86);
                        Text(predator.Name,610,104,Paper,214,1.12f);
                        Text(Attracting?"ON":"OFF",850,106,Attracting?Aqua:Dim,66);
                        Text(AttractionOdds(predator),610,143,Aqua,304);
                        Text($"Line {WorkingDepth:0.#} m   /   Preferred {predator.Depth} m",610,177,Dim,300,.92f);
                    }
                    else
                    {
                        Gear(3,508,119,74);
                        Text("No predator in reach",601,123,Paper,310);
                        Text(Departing?"Set a course first":"Try another region",601,164,Dim,302);
                    }
                    int days=NightsLeft;
                    Icon(stock,516,329,61,days==0?Color.White:Dim*.62f);
                    Text(days==0?"Young fish ready":$"Young fish in {days} {(days==1?"night":"nights")}",601,316,days==0?Aqua:Paper,308,1.07f);
                    for(int j=0;j<Cycle;j++)Gauge(601+j*(300/Cycle),360,300/Cycle-6,j<Cycle-days?1:0);
                    Text(days==0?"Take it before the parents":"Sleep aboard to grow",601,383,Dim,310,.91f);
                }
                else
                {
                    Card(new(488,88,444,398));
                    Center("Your backpack",710,105,410,Paper,1.12f);
                    Center("Pick two of the same species",710,137,405,Dim,.9f);
                    for(int j=0;j<15;j++)
                    {
                        var cell=commands[j].Rect;
                        Card(cell,j==stock||j==focusIndex&&commands[j].Enabled);
                        Icon(j,cell.X+8,cell.Y+5,49,commands[j].Enabled?Color.White:Dim*.38f);
                        Text(Count(j).ToString(),cell.X+39,cell.Y+40,commands[j].Enabled?Aqua:Dim,27,.83f);
                        if(hover==j)tip=$"{Sea.Species[j].Name}   {Count(j)} in backpack";
                    }
                    if(TargetFor(stock,index) is {} preview)
                    {
                        Icon(preview.Id,510,402,62);
                        Text($"Lures {preview.Name}",588,398,Paper,320);
                        Text(AttractionOdds(preview),588,437,Aqua,320);
                    }
                    else Center(stock<0?"Bring two matching fish":Departing?"Choose a region first":"No target in reach",710,423,396,Dim);
                }
                if(notice=="")Text(stocked?"The lure boosts bites. Both parents stay safe.":"Pick a pair to preview its lure.",36,515,Dim,508);
                break;
            }
        }
        if(notice!="")Text(notice,36,view==View.Cast&&Has(3)?607:515,Gold,view==View.Tank?505:726);
        for(int i=0;i<commands.Count;i++)
        {
            var cmd=commands[i];
            if(view==View.Yard&&i<7||view==View.Career&&cmd.Label!="Back")continue;
            if((view==View.Guide||view==View.Tank&&Pair<0)&&i<15)continue;
            var r=cmd.Rect;
            bool hot=cmd.Enabled&&i==focusIndex;
            if(view==View.Yard&&fitting>=0&&i==7)
            {
                if(!cmd.Enabled)
                {
                    Box(r.X,r.Y,r.Width,r.Height,Gold*.13f);
                    Center(Has(fitting)?"Already installed":"Cannot install",r.Center.X,r.Y+9,r.Width-22,Dim);
                    continue;
                }
                Box(r.X,r.Y,r.Width,r.Height,new Color(21,68,52));
                Box(r.X+3,r.Y+3,r.Width-6,r.Height-6,hot?new Color(49,133,95):Aqua);
                Center(cmd.Label,r.Center.X,r.Y+9,r.Width-22,pale);
                continue;
            }
            if(view==View.Tank&&!cmd.Enabled)
            {
                Box(r.X,r.Y,r.Width,r.Height,Gold*.16f);
                Center(i==1&&Pair>=0?"Growing...":Pair>=0&&i==2?"Take young first":cmd.Label,r.Center.X,r.Y+9,r.Width-22,Dim);
                continue;
            }
            if(view==View.Cast&&cmd.Label=="Set best"&&Missing(Tracked,PreviewRod)!=null)
            {
                Center("Unavailable",r.Center.X,r.Y+9,r.Width-20,Dim);
                continue;
            }
            Card(r,hot);
            if(view==View.Cast&&cmd.Label is "Prev" or "Next")
            {
                int dir=cmd.Label=="Prev"?-1:1;
                for(int d=0;d<6;d++)
                    Box(r.Center.X+dir*(7-3*d)-2,r.Center.Y-2*d-1,4,4*d+3,hot?Aqua:Paper);
                continue;
            }
            Center(cmd.Label,r.Center.X,r.Y+9,r.Width-22,hot?Aqua:cmd.Enabled?Paper:Dim);
        }
        if(tip!=null)drawHoverText(b,tip,Game1.smallFont);
        drawMouse(b);
    }
}
