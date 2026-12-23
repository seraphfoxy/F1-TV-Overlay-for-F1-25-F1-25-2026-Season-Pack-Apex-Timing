using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;

namespace ApexTiming {
    public static class CompactTower {
        public const int Header=55, Columns=20, Row=22, WeatherHeight=30, CompareHeight=22, EventHeight=29, Footer=18;
        static readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
        static int mode;
        static long changed=DateTime.UtcNow.Ticks;
        public static void Cycle() { mode=(mode+1)%3; changed=DateTime.UtcNow.Ticks; }
        static int Mode(Settings s) {
            if(s.AutoRotate && DateTime.UtcNow.Ticks-changed>TimeSpan.FromSeconds(7).Ticks) Cycle();
            return mode;
        }
        public static int WidthFor(Settings s) { return 252+(s.FullNames?78:0); }
        public static int Height(int count,Settings s,bool qualifying) {
            return Header+Columns+Row*Math.Max(1,count)+(s.ShowWeather?WeatherHeight:0)+(qualifying?CompareHeight:0)+(s.ShowEvents?EventHeight:0)+Footer;
        }
        public static List<Car> Order(RaceView v) {
            if(!v.Qualifying) return Tower.Order(v);
            return v.Cars.Where(c=>c.HasLap || c.HasParticipant)
                .OrderBy(c=>c.Eliminated?2:c.Best>0?0:1)
                .ThenBy(c=>c.Eliminated?c.StagePlace:c.Best>0?c.Best:Int32.MaxValue)
                .ThenBy(c=>c.Position>0?c.Position:99).ThenBy(c=>c.Index).ToList();
        }
        public static int Cutoff(RaceView v,List<Car> rows) {
            int n=rows.Count(c=>!c.Eliminated);
            if(v.SessionType==5 || v.SessionType==10) return n>10?n-(n-10)/2:0;
            if(v.SessionType==6 || v.SessionType==11) return n>10?10:0;
            return 0;
        }
        static Font F(float size,bool bold) {
            string key=size.ToString(CultureInfo.InvariantCulture)+(bold?"b":"r"); Font f;
            if(!fonts.TryGetValue(key,out f)) { f=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel); fonts[key]=f; }
            return f;
        }
        static void T(Graphics g,string t,float x,float y,float w,float h,float size,Color color,bool bold,StringAlignment align) {
            if(String.IsNullOrEmpty(t)) return;
            using(Brush b=new SolidBrush(color)) using(StringFormat f=new StringFormat()) {
                f.Alignment=align; f.LineAlignment=StringAlignment.Center; f.Trimming=StringTrimming.EllipsisCharacter;
                f.FormatFlags=StringFormatFlags.NoWrap; g.DrawString(t,F(size,bold),b,new RectangleF(x,y,w,h),f);
            }
        }
        static void L(Graphics g,string t,float x,float y,float w,float h,float size,Color c,bool bold) { T(g,t,x,y,w,h,size,c,bold,StringAlignment.Near); }
        static void C(Graphics g,string t,float x,float y,float w,float h,float size,Color c,bool bold) { T(g,t,x,y,w,h,size,c,bold,StringAlignment.Center); }
        static void R(Graphics g,string t,float x,float y,float w,float h,float size,Color c,bool bold) { T(g,t,x,y,w,h,size,c,bold,StringAlignment.Far); }
        static void Box(Graphics g,Color c,float x,float y,float w,float h) { Tower.Rect(g,c,x,y,w,h); }
        static void BackBox(Graphics g,Settings s,Color c,float x,float y,float w,float h) {
            if(!s.BackgroundOnly) { Box(g,c,x,y,w,h); return; }
            // Replace the panel pixels so adjacent translucent panels do not
            // accumulate opacity over the base panel.
            CompositingMode previous=g.CompositingMode;
            g.CompositingMode=CompositingMode.SourceCopy;
            Box(g,Color.FromArgb(LayerSurface.Alpha(s.Opacity),c),x,y,w,h);
            g.CompositingMode=previous;
        }
        static string Session(RaceView v) {
            if(v.SessionType>=5 && v.SessionType<=7) return "QUALIFYING Q"+(v.SessionType-4);
            if(v.SessionType==8) return "SHORT QUALI"; if(v.SessionType==9) return "ONE-SHOT Q";
            if(v.SessionType>=10 && v.SessionType<=12) return "SPRINT SQ"+(v.SessionType-9);
            if(v.SessionType==13) return "SHORT SQ"; if(v.SessionType==14) return "ONE-SHOT SQ";
            if(v.Race) return v.SessionType==15?"RACE":v.SessionType==16?"RACE 2":"RACE 3";
            if(v.SessionType>=1 && v.SessionType<=3) return "PRACTICE P"+v.SessionType;
            return v.SessionType==18?"TIME TRIAL":"SESSION";
        }
        public static string Delta(int ms) {
            return (ms>=0?"+":"−")+(Math.Abs(ms)/1000.0).ToString("0.000",CultureInfo.InvariantCulture);
        }
        static string Tyre(int t) {
            switch(t) { case 16:return "S"; case 17:return "M"; case 18:return "H"; case 7:return "I"; case 8:return "W"; default:return "–"; }
        }
        static Color TyreColor(int t) {
            switch(t) { case 16:return Palette.Red; case 17:return Palette.Yellow; case 18:return Palette.White; case 7:return Palette.Green; case 8:return Palette.Blue; default:return Palette.Dim; }
        }
        static string Weather(int w) {
            string[] a={"CLEAR","CLOUD","OVERCAST","LIGHT RAIN","HEAVY RAIN","STORM"};
            return w>=0 && w<a.Length?a[w]:"UNKNOWN";
        }
        static void WeatherIcon(Graphics g,int weather,float x,float y) {
            Color col=weather>=3?Palette.Blue:weather==0?Palette.Yellow:Palette.Muted;
            using(Pen p=new Pen(col,1.3f)) {
                if(weather==0) {
                    g.DrawEllipse(p,x+4,y+4,7,7);
                    for(int i=0;i<8;i++) { double a=i*Math.PI/4; g.DrawLine(p,x+7.5f+(float)Math.Cos(a)*5.5f,y+7.5f+(float)Math.Sin(a)*5.5f,x+7.5f+(float)Math.Cos(a)*7.5f,y+7.5f+(float)Math.Sin(a)*7.5f); }
                } else {
                    g.DrawArc(p,x+1,y+5,7,7,90,185); g.DrawArc(p,x+5,y+2,8,9,180,185);
                    g.DrawArc(p,x+10,y+6,5,6,260,190); g.DrawLine(p,x+4,y+12,x+13,y+12);
                    if(weather>=3) { g.DrawLine(p,x+5,y+14,x+4,y+16); g.DrawLine(p,x+10,y+14,x+9,y+16); }
                }
            }
        }
        static Color SectorColor(Car c,int sector,int[] overall) {
            int val=c.CurrentSectors[sector];
            if(val==0 && c.FinishedUntil>DateTime.UtcNow.Ticks) val=c.FinishedSectors[sector];
            if(val==0) return Palette.Line;
            if(c.Invalid!=0 && c.CurrentSectors[sector]>0) return Palette.Dim;
            if(overall[sector]>0 && val<=overall[sector]) return Palette.Purple;
            if(c.SectorBest[sector]>0 && val<=c.SectorBest[sector]) return Palette.Green;
            return Palette.Yellow;
        }
        static string PitStatus(Car c) {
            if(c.Eliminated) return "OUT";
            if(c.Result==5) return "DSQ"; if(c.Result==4 || c.Result==7) return "DNF";
            if(c.DriverStatus==3) return "OUT"; if(c.DriverStatus==2) return "IN";
            if(c.Pit==2) return "BOX"; if(c.Pit==1) return "PIT";
            return "";
        }
        static string Timing(Car c,Car leader,Car ahead,RaceView v,Settings s,int m) {
            string pit=PitStatus(c);
            if(c.Result==5 || c.Result==4 || c.Result==7 || c.Eliminated) return pit;
            if(v.Qualifying) {
                if(c==leader && c.Best>0) return Telemetry.FormatTime(c.Best);
                if(m!=1 && c.Flying && c.Invalid!=0) return "INVALID";
                if(m!=1 && c.Flying && c.LiveDeltaMs!=Int32.MinValue) return "~"+Delta(c.LiveDeltaMs);
                if(m!=1 && c.Flying && c.CurrentMs>0) return Telemetry.FormatTime(c.CurrentMs);
                if(c.Best>0) return (m==1 || c==leader || leader==null)?Telemetry.FormatTime(c.Best):Delta(c.Best-leader.Best);
                if(pit!="") return pit;
                return "—";
            }
            if(pit!="") return pit;
            if(v.Race) {
                if(m==1 && c.Last>0) return Telemetry.FormatTime(c.Last);
                if(c==leader) return "LEADER";
                int gap=s.Interval?c.FrontMs:c.LeaderMs, est=s.Interval?c.EstimatedFrontMs:c.EstimatedLeaderMs;
                Car r=s.Interval?ahead:leader;
                if(r!=null && v.TrackLength>0 && r.TotalDistance-c.TotalDistance>=v.TrackLength*.98f)
                    return "+"+Math.Max(1,(int)((r.TotalDistance-c.TotalDistance)/v.TrackLength))+" LAP";
                if(gap>0) return Delta(gap); if(est>0) return "~"+Delta(est);
                return "—";
            }
            if(c.Best>0) return Telemetry.FormatTime(c.Best);
            return c.Flying && c.CurrentMs>0?Telemetry.FormatTime(c.CurrentMs):"—";
        }
        static int ProjectedRank(Car player,List<Car> rows) {
            if(player==null) return 0;
            int time=player.ProjectedMs>0?player.ProjectedMs:player.Best;
            if(time<=0) return 0;
            return 1+rows.Count(c=>c!=player && !c.Eliminated && c.Best>0 && c.Best<time);
        }
        static string EventBadge(string kind) {
            if(kind=="OVERTAKE") return "PASS"; if(kind=="FASTEST LAP") return "FL";
            if(kind=="PENALTY") return "PEN"; if(kind=="WARNING") return "WARN";
            if(kind=="PIT LANE" || kind=="PIT STOP") return "BOX";
            if(kind=="CONTACT") return "CONTACT"; if(kind=="RETIRED" || kind=="DISQUALIFIED") return "OUT";
            return "";
        }
        public static void Draw(Graphics g,RaceView v,Settings s,float scale,bool interactive) {
            g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            GraphicsState state=g.Save(); g.ScaleTransform(scale,scale);
            int w=WidthFor(s), extra=w-252, m=Mode(s);
            List<Car> rows=Order(v); int count=Math.Max(1,rows.Count), h=Height(count,s,v.Qualifying);
            Car leader=rows.FirstOrDefault(c=>!c.Eliminated && c.Best>0);
            if(!v.Qualifying) leader=rows.FirstOrDefault();
            int[] overall=new int[3];
            foreach(Car c in rows.Where(c=>!c.Eliminated)) for(int j=0;j<3;j++)
                if(c.SectorBest[j]>0 && (overall[j]==0 || c.SectorBest[j]<overall[j])) overall[j]=c.SectorBest[j];
            BackBox(g,s,Palette.Bg,0,0,w,h); Box(g,Palette.Red,0,0,w,3); BackBox(g,s,Palette.Panel,0,3,w,Header-3);
            Marks.Brand(g,10,12,32,24); BackBox(g,s,Palette.Line,49,10,1,33);
            string track=v.Track==10?"Spa":Names.Track(v.Track);
            L(g,track,55,5,Math.Min(130,w-135),24,15,Palette.White,true);
            L(g,Session(v),55,29,135,17,9,Palette.Muted,true);
            string clock=v.Race && v.TotalLaps>0 && rows.Count>0?"L "+Math.Max(1,rows[0].Lap)+"/"+v.TotalLaps:
                v.TimeLeft>0?(v.TimeLeft/60).ToString("00")+":"+(v.TimeLeft%60).ToString("00"):"";
            R(g,clock,w-70,5,62,24,13,Palette.White,true);
            string status=v.Preview?"PREVIEW":!v.HasSession || DateTime.UtcNow.Ticks-v.LastPacket>TimeSpan.FromSeconds(5).Ticks?"WAITING":
                v.Red?"RED FLAG":v.Safety==1?"SAFETY CAR":v.Safety==2?"VSC":v.Yellow?"YELLOW":v.Ended?"ENDED":"LIVE";
            R(g,status,w-75,29,67,17,9,v.Red?Palette.Red:v.Yellow||v.Safety>0?Palette.Yellow:v.Preview?Palette.Muted:Palette.Green,true);
            BackBox(g,s,Palette.Line,8,51,w-16,2); Box(g,Palette.Red,8,51,Math.Max(3,(w-16)*.18f),2);
            BackBox(g,s,Palette.Bg,0,Header,w,Columns);
            C(g,"P",4,Header,22,Columns,9,Palette.Dim,true);
            L(g,"DRIVER",51,Header,38+extra,Columns,9,Palette.Muted,true);
            C(g,v.Qualifying?"SPLIT":"",91+extra,Header,37,Columns,8,Palette.Dim,true);
            R(g,m==1?(v.Race?"LAST LAP":"TIME"):v.Race?(s.Interval?"INT":"GAP"):"DELTA",130+extra,Header,62,Columns,9,Palette.Muted,true);
            C(g,m==2?"PIT":"TYRE",199+extra,Header,49,Columns,9,Palette.Muted,true);
            int cutoff=Cutoff(v,rows);
            for(int i=0;i<rows.Count;i++) {
                Car c=rows[i]; int y=Header+Columns+i*Row;
                Color bg=i%2==0?Palette.Panel:Palette.Bg;
                if(c.Player) bg=Palette.Mix(bg,Palette.Blue,.19f);
                if(c.HighlightUntil>DateTime.UtcNow.Ticks) bg=Palette.Mix(bg,c.Highlight=="PENALTY"?Palette.Red:Palette.Green,.14f);
                BackBox(g,s,bg,0,y,w,Row); BackBox(g,s,Palette.Line,0,y+Row-1,w,1);
                C(g,(i+1).ToString("00"),4,y,22,Row,11,i<3?Palette.White:Palette.Muted,true);
                Box(g,Palette.Team(c),27,y+4,2,14); Marks.Team(g,c,30,y+1,19,19);
                L(g,s.FullNames?c.Name:Names.Short(c.Name),51,y,38+extra,Row,11,c.Eliminated?Palette.Dim:Palette.White,true);
                if(v.Qualifying) for(int j=0;j<3;j++) Box(g,SectorColor(c,j,overall),92+extra+13*j,y+7,9,7);
                else if(c.Player) Box(g,Palette.Blue,93+extra,y+8,29,4);
                string timing=Timing(c,leader,i>0?rows[i-1]:null,v,s,m);
                Color tc=c.Invalid!=0 && c.Flying && v.Qualifying?Palette.Yellow:
                    c==leader && v.Qualifying?Palette.Purple:
                    timing=="PIT"||timing=="BOX"||timing=="IN"?Palette.Yellow:c.Eliminated?Palette.Dim:Palette.White;
                float fade=Math.Min(1f,(DateTime.UtcNow.Ticks-changed)/(float)TimeSpan.FromMilliseconds(280).Ticks);
                if(fade<1) tc=Palette.Mix(bg,tc,Math.Max(.35f,fade));
                R(g,timing,130+extra,y,62,Row,11,tc,true);
                string badge=c.HighlightUntil>DateTime.UtcNow.Ticks?EventBadge(c.Highlight):"";
                if(c.HighlightUntil>DateTime.UtcNow.Ticks && (c.Highlight=="GAIN" || c.Highlight=="LOSS") && c.PreviousPosition>0)
                    badge=(c.Highlight=="GAIN"?"+":"−")+Math.Abs(c.PreviousPosition-c.Position)+" POS";
                if(badge!="") {
                    Color bc=c.Highlight=="FASTEST LAP"?Palette.Purple:c.Highlight=="GAIN"?Palette.Green:
                        c.Highlight=="PENALTY"||c.Highlight=="CONTACT"||c.Highlight=="LOSS"?Palette.Red:Palette.Yellow;
                    BackBox(g,s,Palette.Mix(bg,bc,.20f),199+extra,y+3,49,16);
                    C(g,badge,199+extra,y,49,Row,9,bc,true);
                } else if(m==2) C(g,c.HasLap?c.Stops.ToString()+" STOP":"—",199+extra,y,49,Row,9,Palette.Muted,true);
                else if(c.HasStatus) {
                    Color tc2=TyreColor(c.Tyre);
                    using(Pen p=new Pen(tc2,1.2f)) g.DrawEllipse(p,201+extra,y+4,13,13);
                    C(g,Tyre(c.Tyre),201+extra,y+3,13,14,8,tc2,true);
                    L(g,c.TyreAge+"L",217+extra,y,29,Row,9,Palette.Muted,false);
                } else C(g,"—",199+extra,y,49,Row,10,Palette.Dim,false);
                if(cutoff>0 && i+1==cutoff && cutoff<rows.Count) Box(g,Palette.Yellow,0,y+Row-1,w,1);
            }
            if(rows.Count==0) L(g,"Waiting for UDP data",10,Header+Columns,w-20,Row,11,Palette.Muted,false);
            int bottom=Header+Columns+Row*count;
            if(v.Qualifying) {
                BackBox(g,s,Palette.Panel,0,bottom,w,CompareHeight);
                Car player=rows.FirstOrDefault(c=>c.Player), reference=leader; string label="LEADER";
                int rank=ProjectedRank(player,rows);
                if(player!=null) {
                    if(cutoff>0 && cutoff<rows.Count && rank>=cutoff-2 && rows[cutoff-1].Best>0) {
                        reference=rows[cutoff-1]; label="CUT P"+cutoff;
                        if(reference==player && rows[cutoff].Best>0) { reference=rows[cutoff]; label="OUT P"+(cutoff+1); }
                    } else if(cutoff==0 && m==2) {
                        int ix=rows.IndexOf(player);
                        if(ix>0 && rows[ix-1].Best>0) { reference=rows[ix-1]; label="AHEAD P"+ix; }
                    }
                }
                int value=player!=null?(player.ProjectedMs>0?player.ProjectedMs:player.Best):0;
                bool valid=player!=null && reference!=null && reference.Best>0 && value>0 && player!=reference;
                string caption=(player!=null && player.ProjectedMs>0 && rank>0?"~P"+rank+" · ":"")+label;
                L(g,caption,8,bottom,115,CompareHeight,9,Palette.Muted,true);
                if(valid) {
                    int d=value-reference.Best;
                    R(g,(player.ProjectedMs>0?"~":"")+Delta(d),124,bottom,w-132,CompareHeight,11,d>0?Palette.Yellow:Palette.Green,true);
                } else R(g,player!=null && player==leader && player.Best>0?"P1":"—",124,bottom,w-132,CompareHeight,10,Palette.Dim,false);
                bottom+=CompareHeight;
            }
            if(s.ShowWeather) {
                BackBox(g,s,Palette.Bg,0,bottom,w,WeatherHeight); BackBox(g,s,Palette.Line,0,bottom,w,1);
                if(v.HasSession) {
                    WeatherIcon(g,v.Weather,7,bottom+6);
                    L(g,Weather(v.Weather),28,bottom+1,130+extra,14,9,Palette.White,true);
                    L(g,"AIR "+v.AirTemp+"° · TRACK "+v.TrackTemp+"°",28,bottom+14,150+extra,15,9,Palette.Muted,false);
                    R(g,"RAIN FORECAST",w-86,bottom+1,78,13,8,Palette.Dim,true);
                    R(g,v.RainChance>=0?v.RainChance+"%":"—",w-78,bottom+13,70,15,11,Palette.Blue,true);
                } else L(g,"Waiting for weather data",8,bottom,w-16,WeatherHeight,10,Palette.Dim,false);
                bottom+=WeatherHeight;
            }
            if(s.ShowEvents) {
                BackBox(g,s,Palette.Panel,0,bottom,w,EventHeight);
                RaceEvent ev=v.Events.FirstOrDefault();
                if(ev!=null) {
                    Color ec=ev.Kind=="FASTEST LAP"?Palette.Purple:ev.Kind=="PENALTY"||ev.Kind=="RED FLAG"||ev.Kind=="CONTACT"?Palette.Red:Palette.Yellow;
                    Box(g,ec,7,bottom+4,2,15);
                    Car ecCar=rows.FirstOrDefault(c=>c.Index==ev.CarIndex);
                    L(g,ev.Kind+(ecCar!=null?" · "+Names.Short(ecCar.Name):""),14,bottom+1,w-22,14,9,ec,true);
                    L(g,ev.Detail,14,bottom+14,w-22,14,9,Palette.Muted,false);
                } else L(g,"RACE CONTROL  ·  No recent events",8,bottom,w-16,EventHeight,9,Palette.Dim,true);
                bottom+=EventHeight;
            }
            BackBox(g,s,Palette.Bg,0,bottom,w,Footer);
            L(g,"APEX  /  TIMING",8,bottom,95,Footer,8,Palette.Dim,true);
            R(g,interactive?"CTRL+ALT+S  SETTINGS":"LOCKED",105,bottom,w-115,Footer,8,Palette.Dim,true);
            if(interactive) using(Pen p=new Pen(Palette.Dim,1)) { g.DrawLine(p,w-7,h-3,w-3,h-7); g.DrawLine(p,w-4,h-3,w-3,h-4); }
            g.Restore(state);
        }
    }
}
