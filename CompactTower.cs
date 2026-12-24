using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Linq;

namespace ApexTiming {
    public static class CompactTower {
        public const int Header=62, Columns=0, Row=22, WeatherHeight=30, CompareHeight=22, EventHeight=36, Footer=16, CardHeight=61;
        static readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
        static int mode;
        static bool qualifyingMode;
        static long changed=DateTime.UtcNow.Ticks;
        static string previousBanner="";
        static long bannerChanged;
        static string presentedBanner="";
        static RaceView presentedView;
        static long bannerExit;
        static ulong presentedSession;
        static int presentedType=-1;
        public static void Cycle() { mode=(mode+1)%(qualifyingMode?2:5); changed=DateTime.UtcNow.Ticks; }
        static int Mode(Settings s) {
            if(s.AutoRotate && DateTime.UtcNow.Ticks-changed>TimeSpan.FromSeconds(7).Ticks) Cycle();
            return mode;
        }
        public static int WidthFor(Settings s) { return s.NameMode==0?272:s.NameMode==2?184:216; }
        public static int WindowWidth(Settings s,bool qualifying) { return qualifying && s.ShowQualCards?Math.Max(WidthFor(s)+30,450):WidthFor(s)+30; }
        public static string DriverLabel(Car c,Settings s) {
            return s.NameMode==0?(c.Name??"").ToUpperInvariant():s.NameMode==2?Names.Short(c.Name):Names.Surname(c.Name);
        }
        public static bool FastIcon(Settings s) { return s.FastestStyle==0 || s.FastestStyle==2; }
        public static bool PurpleTime(Settings s) { return s.FastestStyle==1 || s.FastestStyle==2; }
        public static Car Fastest(IEnumerable<Car> cars) {
            return cars.Where(c=>c.Best>0 && !c.Eliminated && c.Result!=5 && c.Result!=6)
                .OrderBy(c=>c.Best).ThenBy(c=>c.Index).FirstOrDefault();
        }
        public static string Banner(RaceView v,Settings s) {
            if(!s.ShowEvents || v==null) return "";
            if(v.Red) return "RED FLAG";
            if(v.FlagUntil>DateTime.UtcNow.Ticks && (v.Flag=="SAFETY CAR ENDING" || v.Flag=="VSC ENDING")) return v.Flag;
            if(v.Safety==1) return "SAFETY CAR";
            if(v.Safety==2) return "VIRTUAL SAFETY CAR";
            if(v.Yellow) return "YELLOW FLAG";
            if(v.FlagUntil>DateTime.UtcNow.Ticks && v.Flag!="" && v.Flag!="RED FLAG" && v.Flag!="SAFETY CAR" && v.Flag!="VIRTUAL SAFETY CAR") return v.Flag;
            RaceEvent notice=v.Events.FirstOrDefault(e=>e.Kind=="PENALTY" || e.Kind=="WARNING" || e.Kind=="LAP INVALID");
            if(notice!=null) return notice.Kind;
            if(v.Race && v.Cars.Any(c=>c.PitStopUntil>DateTime.UtcNow.Ticks && c.PitStopMs>0)) return "PIT STOP";
            if(!v.Preview) {
                RaceEvent track=v.Events.FirstOrDefault(e=>e.Kind=="OVERTAKE" || e.Kind=="CONTACT" ||
                    e.Kind=="RETIRED" || e.Kind=="DISQUALIFIED" || e.Kind=="PIT LANE" || e.Kind=="PIT EXIT" ||
                    e.Kind=="PENALTY SERVED" || e.Kind=="WINNER");
                if(track!=null) return track.Kind;
            }
            return "";
        }
        public static string PresentedBanner(RaceView v,Settings s) {
            if(v==null || !s.ShowEvents) { presentedBanner=""; presentedView=null; bannerExit=0; return ""; }
            if(presentedSession!=v.SessionId || presentedType!=v.SessionType) {
                presentedBanner=""; presentedView=null; bannerExit=0;
                presentedSession=v.SessionId; presentedType=v.SessionType;
            }
            string live=Banner(v,s);
            if(live!="") { presentedBanner=live; presentedView=v; bannerExit=0; return live; }
            if(presentedBanner=="") return "";
            if(bannerExit==0) bannerExit=DateTime.UtcNow.Ticks;
            if(DateTime.UtcNow.Ticks-bannerExit<TimeSpan.FromMilliseconds(280).Ticks) return presentedBanner;
            presentedBanner=""; presentedView=null; bannerExit=0; return "";
        }
        public static int Height(int count,Settings s,bool qualifying) {
            return Header+Columns+Row*Math.Max(1,count)+(s.ShowWeather?WeatherHeight:0)+(qualifying && s.ShowProximity?CompareHeight:0)+Footer+(qualifying && s.ShowQualCards?CardHeight:0);
        }
        public static int ViewHeight(int count,Settings s,RaceView v) {
            return Height(count,s,v.Qualifying)+(PresentedBanner(v,s)!=""?EventHeight:0);
        }
        public static List<Car> Order(RaceView v) {
            if(!v.Qualifying) return Tower.Order(v);
            return v.Cars.Where(c=>(c.HasLap || c.HasParticipant) && (!c.Eliminated || !(v.SessionType==6 || v.SessionType==7 || v.SessionType==11 || v.SessionType==12)))
                .OrderBy(c=>c.Eliminated?2:c.Best>0?0:1)
                .ThenBy(c=>c.Eliminated?c.StagePlace:c.Best>0?c.Best:Int32.MaxValue)
                .ThenBy(c=>c.Position>0?c.Position:99).ThenBy(c=>c.Index).ToList();
        }
        public static int Cutoff(RaceView v,List<Car> rows) {
            int n=rows.Count(c=>!c.Eliminated);
            if(v.SessionType==5 || v.SessionType==10) return n>10?10+(n-10+1)/2:0;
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

        static void Hatch(Graphics g,float x,float y,float w,float h) {
            GraphicsState state=g.Save(); g.SetClip(new RectangleF(x,y,w,h),CombineMode.Intersect);
            Box(g,Palette.Hex(0x331A20),x,y,w,h);
            using(Pen p=new Pen(Palette.Hex(0x70262D),1))
                for(float a=x-h;a<x+w;a+=5) g.DrawLine(p,a,y+h,a+h,y);
            g.Restore(state);
        }
        static void Chequer(Graphics g,float x,float y,float size) {
            float a=size/4;
            for(int r=0;r<4;r++) for(int c=0;c<4;c++)
                Box(g,(r+c)%2==0?Palette.White:Palette.Hex(0x15171D),x+c*a,y+r*a,a,a);
        }
        static void Alert(Graphics g,float x,float y,Color color) {
            Box(g,color,x,y,12,16); C(g,"!",x,y,12,16,12,Palette.Bg,true);
        }
        static string Status(Car c,bool quali) {
            if(c.Result==5) return "DSQ";
            if(c.Result==4 || c.Result==6 || c.Result==7 || c.Eliminated) return "OUT";
            if(c.Result==3) return "FINISHED";
            if(c.Pit>0) return quali?"PIT":"IN PIT";
            if(quali && c.DriverStatus==0) return "P";
            if(quali && c.DriverStatus==3) return "Out Lap";
            if(quali && c.DriverStatus==2) return "In Lap";
            if(!quali && c.PitExitUntil>DateTime.UtcNow.Ticks) return "OUT";
            return "";
        }
        static string MainTime(Car c,Car leader,RaceView v,Settings s,int m) {
            string status=Status(c,v.Qualifying);
            if(status!="" && status!="P" && status!="FINISHED") return status;
            if(v.Qualifying) {
                if(c.Flying && c.Invalid!=0) return "INVALID";
                if(m==1 && s.ShowProximity && c.Flying && c.LiveDeltaMs!=Int32.MinValue) return "~"+Delta(c.LiveDeltaMs);
                if(c.Best>0) {
                    if(m==1 && leader!=null && c!=leader) return Delta(c.Best-leader.Best);
                    return Telemetry.FormatTime(c.Best);
                }
                if(c.PreviousBest>0 && c.Eliminated) return Telemetry.FormatTime(c.PreviousBest);
                if(c.Flying && c.CurrentMs>0) return Telemetry.FormatTime(c.CurrentMs);
                return status=="P"?"":"—";
            }
            if(m==1) return c.Last>0?Telemetry.FormatTime(c.Last):"—";
            if(c==leader) return "Leader";
            int gap=s.Interval?c.FrontMs:c.LeaderMs, est=s.Interval?c.EstimatedFrontMs:c.EstimatedLeaderMs;
            if(v.TrackLength>0 && leader!=null && leader.TotalDistance-c.TotalDistance>=v.TrackLength*.98f)
                return "+"+Math.Max(1,(int)((leader.TotalDistance-c.TotalDistance)/v.TrackLength))+"L";
            return gap>0?Delta(gap):est>0 && s.ShowProximity?"~"+Delta(est):"—";
        }
        static string FlagDetail(RaceView v,string banner) {
            if(banner=="YELLOW FLAG") {
                List<string> parts=new List<string>();
                for(int i=0;i<3;i++) if((v.YellowSectors&(1<<i))!=0) parts.Add((i+1).ToString());
                return parts.Count==0?"TRACK HAZARD":(parts.Count==1?"SECTOR ":"SECTORS ")+String.Join(" & ",parts.ToArray());
            }
            if(banner=="RED FLAG") return "SESSION STOPPED";
            if(banner=="GREEN FLAG") return "TRACK CLEAR";
            if(banner=="VSC ENDING" || banner=="SAFETY CAR ENDING") return "ENDING";
            if(banner=="CHEQUERED FLAG") return "SESSION COMPLETE";
            return v.Flag==banner?v.FlagDetail:"";
        }
        static void DrawBanner(Graphics g,RaceView v,Settings s,string banner,int w,int y) {
            if(banner=="PENALTY" || banner=="WARNING" || banner=="LAP INVALID") {
                RaceEvent ev=v.Events.FirstOrDefault(e=>e.Kind==banner);
                Car car=ev==null?null:v.Cars.FirstOrDefault(c=>c.Index==ev.CarIndex);
                Box(g,banner=="WARNING"?Palette.Yellow:Palette.Red,0,y,3,EventHeight);
                if(car!=null) Marks.Team(g,car,6,y+7,20,20);
                L(g,banner+(car!=null?" · "+Names.Short(car.Name):""),30,y+1,w-35,17,10,Palette.White,true);
                L(g,ev==null?"":ev.Detail,30,y+18,w-35,17,9,Palette.Muted,false);
                return;
            }
            if(banner=="PIT STOP") {
                Car car=v.Cars.Where(c=>c.PitStopMs>0).OrderByDescending(c=>c.PitStopUntil).FirstOrDefault();
                BackBox(g,s,Palette.Panel,0,y,w,EventHeight);
                if(car!=null) {
                    Box(g,Palette.Team(car),0,y,w,2); Marks.Team(g,car,5,y+5,23,23);
                    L(g,Names.Short(car.Name)+"  STOP TIME",32,y+2,112,32,10,Palette.White,true);
                    R(g,(car.PitStopMs/1000.0).ToString("0.0",CultureInfo.InvariantCulture),143,y+2,w-150,32,15,Palette.White,true);
                }
                return;
            }
            if(banner=="OVERTAKE" || banner=="CONTACT" || banner=="RETIRED" || banner=="DISQUALIFIED" ||
               banner=="PIT LANE" || banner=="PIT EXIT" || banner=="PENALTY SERVED" || banner=="WINNER") {
                RaceEvent ev=v.Events.FirstOrDefault(e=>e.Kind==banner);
                Car car=ev==null?null:v.Cars.FirstOrDefault(c=>c.Index==ev.CarIndex);
                Box(g,banner=="CONTACT" || banner=="DISQUALIFIED"?Palette.Red:Palette.Green,0,y,3,EventHeight);
                if(car!=null) { BackBox(g,s,Palette.Panel,3,y,18,EventHeight); Marks.Team(g,car,5,y+8,15,18); }
                L(g,banner+(car!=null?" · "+Names.Short(car.Name):""),25,y+1,w-30,17,10,Palette.White,true);
                L(g,ev==null?"":ev.Detail,25,y+18,w-30,17,9,Palette.Muted,false);
                return;
            }
            if(banner.EndsWith("LAPS LEFT") || banner.EndsWith("LAP LEFT")) {
                string[] words=banner.Split(' ');
                BackBox(g,s,Palette.Panel,0,y,w,EventHeight);
                C(g,words[0],w/2-47,y,40,EventHeight,22,Palette.Red,true);
                L(g,words.Length>2?words[1]+" "+words[2]:"LEFT",w/2-3,y,85,EventHeight,13,Palette.White,true);
                return;
            }
            bool red=banner=="RED FLAG", green=banner=="GREEN FLAG";
            Color color=red?Palette.Red:green?Palette.Hex(0x41D344):Palette.Hex(0xF5CC17);
            string detail=FlagDetail(v,banner);
            string title=banner=="VSC ENDING"?"VIRTUAL SAFETY CAR":banner=="SAFETY CAR ENDING"?"SAFETY CAR":banner;
            if(detail=="") {
                BackBox(g,s,color,0,y,w,EventHeight);
                C(g,title,4,y,w-8,EventHeight,13,Palette.Bg,true);
            } else {
                BackBox(g,s,color,0,y,w,20);
                BackBox(g,s,Palette.Panel,0,y+20,w,16);
                C(g,title,24,y,w-28,20,title.Length>15?11:13,red?Palette.White:Palette.Bg,true);
                C(g,detail,4,y+20,w-8,16,10,color,true);
                if(banner=="YELLOW FLAG" || red || green || banner=="CHEQUERED FLAG") {
                    using(Pen pole=new Pen(red?Palette.White:Palette.Bg,1.3f)) g.DrawLine(pole,8,y+3,8,y+17);
                    if(banner=="CHEQUERED FLAG") Chequer(g,9,y+3,12);
                    else Box(g,red?Palette.White:Palette.Bg,9,y+4,11,7);
                }
            }
        }
        static void Stopwatch(Graphics g,float x,float y) {
            Box(g,Palette.Hex(0xA745DD),x,y,13,17);
            using(Pen p=new Pen(Palette.White,1.2f)) {
                g.DrawEllipse(p,x+3,y+5,7,8); g.DrawLine(p,x+6.5f,y+4,x+6.5f,y+2);
                g.DrawLine(p,x+6.5f,y+9,x+9,y+7);
            }
        }
        static string Statistic(Car c,Car leader,Car fastest,RaceView v,Settings s,int m,int position) {
            if(c==fastest && PurpleTime(s) && v.Race && m==0 && (Status(c,false)=="" || Status(c,false)=="FINISHED"))
                return Telemetry.FormatTime(c.Best);
            if(v.Qualifying || m<2) return MainTime(c,leader,v,s,m);
            if(Status(c,false)!="" && Status(c,false)!="FINISHED") return Status(c,false);
            if(m==2) return c.HasLap?c.Stops.ToString():"—";
            if(m==3) return c.HasStatus?c.TyreAge.ToString():"—";
            if(c.Grid<=0) return "—";
            int diff=c.Grid-position;
            return (diff>0?"▲ ":diff<0?"▼ ":"– ")+Math.Abs(diff);
        }
        sealed class CellMotion {
            public string Key="", Text="", OldText="";
            public Color Color, OldColor;
            public long Start;
        }
        static readonly Dictionary<int,CellMotion> cells=new Dictionary<int,CellMotion>();
        static readonly Dictionary<int,CellMotion> sectors=new Dictionary<int,CellMotion>();
        static readonly Dictionary<int,CellMotion> badges=new Dictionary<int,CellMotion>();
        static readonly Dictionary<int,CellMotion> tyres=new Dictionary<int,CellMotion>();
        sealed class RowMotion { public float From, To; public long Start; }
        static readonly Dictionary<int,RowMotion> rowMotion=new Dictionary<int,RowMotion>();
        static int cellSession=-1;
        static ulong cellSessionId;
        static float Motion(long start) {
            return Math.Min(1f,Math.Max(0f,(DateTime.UtcNow.Ticks-start)/(float)TimeSpan.FromMilliseconds(300).Ticks));
        }
        static float RowPosition(Car c,int position,out bool moving) {
            RowMotion item;
            if(!rowMotion.TryGetValue(c.Index,out item)) {
                item=new RowMotion{From=position,To=position}; rowMotion[c.Index]=item;
            }
            float t=item.Start==0?1:Motion(item.Start);
            float current=item.From+(item.To-item.From)*(1-(1-t)*(1-t));
            if(item.To!=position) {
                item.From=current; item.To=position; item.Start=DateTime.UtcNow.Ticks; current=item.From; t=0;
            }
            moving=t<1; return current;
        }
        static Color SectorMotion(Car c,int sector,Color color) {
            int key=c.Index*3+sector; CellMotion item;
            if(!sectors.TryGetValue(key,out item)) {
                item=new CellMotion{Color=color,OldColor=color}; sectors[key]=item;
            } else if(item.Color.ToArgb()!=color.ToArgb()) {
                item.OldColor=item.Color; item.Color=color; item.Start=DateTime.UtcNow.Ticks;
            }
            return item.Start==0?color:Palette.Mix(item.OldColor,color,Motion(item.Start));
        }
        static void BadgeMotion(Graphics g,Car c,string key,int x,int y,Action draw) {
            CellMotion item;
            if(!badges.TryGetValue(c.Index,out item)) { item=new CellMotion{Key=key}; badges[c.Index]=item; }
            else if(item.Key!=key) { item.Key=key; item.Start=DateTime.UtcNow.Ticks; }
            float t=item.Start==0?1:Motion(item.Start);
            if(t>=1) { draw(); return; }
            GraphicsState state=g.Save();
            g.SetClip(new Rectangle(x,y,30,Row),CombineMode.Intersect);
            g.TranslateTransform((1-t)*(1-t)*10,0); draw(); g.Restore(state);
        }
        static void AnimatedTyre(Graphics g,Car c,bool dim,int x,int y) {
            string value=Tyre(c.Tyre);
            Color color=dim?Palette.Dim:TyreColor(c.Tyre);
            CellMotion item;
            if(!tyres.TryGetValue(c.Index,out item)) {
                item=new CellMotion{Key=value,Text=value,Color=color}; tyres[c.Index]=item;
            } else if(item.Key!=value) {
                item.OldText=item.Text; item.OldColor=item.Color; item.Key=value;
                item.Text=value; item.Color=color; item.Start=DateTime.UtcNow.Ticks;
            } else item.Color=color;
            float t=item.Start==0?1:Motion(item.Start);
            if(t>=1) { C(g,value,x,y,15,Row,11,color,true); return; }
            GraphicsState state=g.Save(); g.SetClip(new Rectangle(x,y,15,Row),CombineMode.Intersect);
            float ease=1-(1-t)*(1-t);
            C(g,item.OldText,x,y-ease*Row,15,Row,11,item.OldColor,true);
            C(g,value,x,y+(1-ease)*Row,15,Row,11,color,true); g.Restore(state);
        }
        static void AnimatedTime(Graphics g,Car c,Car leader,Car fastest,RaceView v,Settings s,int m,int pos,int x,int y,int width,Color color) {
            string value=Statistic(c,leader,fastest,v,s,m,pos);
            // Live gap digits change frequently. Animate changes of view, pit state,
            // completed lap or displayed statistic without restarting on every packet.
            string key=m+"|"+Status(c,v.Qualifying)+"|"+(c==fastest && PurpleTime(s))+"|"+
                (m>=2?value:v.Qualifying?c.Best.ToString():m==1?c.Last.ToString():"");
            CellMotion motion;
            if(!cells.TryGetValue(c.Index,out motion)) {
                motion=new CellMotion{Key=key,Text=value,Color=color}; cells[c.Index]=motion;
            } else if(motion.Key!=key) {
                motion.OldText=motion.Text; motion.OldColor=motion.Color;
                motion.Key=key; motion.Text=value; motion.Color=color; motion.Start=DateTime.UtcNow.Ticks;
            } else { motion.Text=value; motion.Color=color; }
            float t=motion.Start==0?1:Motion(motion.Start);
            if(t>=1) { R(g,value,x,y,width,Row,11,color,true); return; }
            GraphicsState state=g.Save();
            g.SetClip(new Rectangle(x,y,width,Row),CombineMode.Intersect);
            float ease=1-(1-t)*(1-t);
            R(g,motion.OldText,x,y-ease*Row,width,Row,11,motion.OldColor,true);
            R(g,value,x,y+(1-ease)*Row,width,Row,11,color,true);
            g.Restore(state);
        }
        static void DrawCards(Graphics g,List<Car> rows,Car leader,Settings s,int y) {
            List<Car> selected=rows.Where(c=>c.Flying && !c.Eliminated && c.CurrentMs>0)
                .OrderByDescending(c=>c.CurrentMs).Take(3).ToList();
            int[] overall=new int[3];
            foreach(Car c in rows) for(int j=0;j<3;j++)
                if(c.SectorBest[j]>0 && (overall[j]==0 || c.SectorBest[j]<overall[j])) overall[j]=c.SectorBest[j];
            for(int i=0;i<selected.Count;i++) {
                Car c=selected[i]; int x=i*150;
                BackBox(g,s,Palette.Panel,x,y,146,57); Box(g,Palette.Team(c),x,y+18,146,2);
                C(g,c.Position>0?c.Position.ToString():"–",x+2,y,18,18,10,Palette.White,true);
                Marks.Team(g,c,x+21,y+1,17,16);
                string surname=c.Name.Trim().Split(' ').Last().ToUpperInvariant();
                L(g,surname,x+41,y,80,18,10,Palette.White,true);
                R(g,Tyre(c.Tyre),x+125,y,17,18,11,TyreColor(c.Tyre),true);
                L(g,(c.CurrentMs/1000.0).ToString("0.0",CultureInfo.InvariantCulture),x+6,y+21,69,21,17,Palette.White,true);
                int rank=rows.IndexOf(c);
                Car reference=rank>0 && rows[rank-1].Best>0?rows[rank-1]:leader;
                if(reference!=null && reference.Best>0) {
                    R(g,(reference.Best/1000.0).ToString("0.000",CultureInfo.InvariantCulture),x+76,y+20,65,13,10,Palette.White,true);
                    R(g,Names.Short(reference.Name),x+76,y+32,65,11,8,Palette.Muted,true);
                }
                for(int j=0;j<3;j++) {
                    Color col=SectorMotion(c,j,SectorColor(c,j,overall));
                    C(g,"S"+(j+1),x+j*48,y+42,48,13,9,col,true);
                    Box(g,col,x+j*48,y+55,47,2);
                }
            }
        }
        public static void Draw(Graphics g,RaceView v,Settings s,float scale,bool interactive) {
            g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            GraphicsState state=g.Save(); g.ScaleTransform(scale,scale);
            if(cellSession!=v.SessionType || cellSessionId!=v.SessionId) {
                cells.Clear(); sectors.Clear(); badges.Clear(); tyres.Clear(); rowMotion.Clear();
                cellSession=v.SessionType; cellSessionId=v.SessionId;
            }
            if(qualifyingMode!=v.Qualifying) { qualifyingMode=v.Qualifying; mode=0; changed=DateTime.UtcNow.Ticks; }
            int w=WidthFor(s), m=Mode(s);
            if(v.Qualifying) m=m%2;
            List<Car> rows=Order(v);
            int count=Math.Max(1,rows.Count), h=ViewHeight(count,s,v);
            string banner=PresentedBanner(v,s);
            Car leader=rows.FirstOrDefault(c=>!c.Eliminated && c.Best>0);
            if(!v.Qualifying) leader=rows.FirstOrDefault();
            Car fastest=Fastest(rows);
            int[] overall=new int[3];
            if(v.Qualifying && s.ShowSectorBars) foreach(Car car in rows) for(int j=0;j<3;j++)
                if(car.SectorBest[j]>0 && (overall[j]==0 || car.SectorBest[j]<overall[j])) overall[j]=car.SectorBest[j];
            BackBox(g,s,Palette.Bg,0,0,w,h-(v.Qualifying && s.ShowQualCards?CardHeight:0));
            BackBox(g,s,Palette.Panel,0,0,w,Header);
            Marks.Brand(g,w/2-34,2,68,31,Palette.White);
            C(g,"FIA Formula 1 World Championship",20,29,w-40,11,7,Palette.White,true);
            BackBox(g,s,Palette.Line,0,41,w,1);
            string clock=v.Race && v.TotalLaps>0 && rows.Count>0?"LAP "+Math.Max(1,rows[0].Lap)+" / "+v.TotalLaps:
                v.TimeLeft>0?(v.TimeLeft/60)+":"+((v.TimeLeft%60).ToString("00")):"0:00";
            string session=v.SessionType>=5 && v.SessionType<=7?"Q"+(v.SessionType-4):
                v.SessionType>=10 && v.SessionType<=12?"SQ"+(v.SessionType-9):
                v.Qualifying?"QUALI":v.Race?"RACE":Session(v);
            if(v.Race && m>=1) {
                string[] titles={"GAP TO LEADER","LAST LAP","PIT STOPS","TYRE AGE (LAPS)","GAINED / LOST"};
                C(g,session+"  "+clock,4,40,w-8,12,9,Palette.Muted,true);
                C(g,titles[m],4,51,w-8,11,10,Palette.White,true);
            } else C(g,session+"  "+clock,4,43,w-8,18,12,Palette.White,true);
            int top=Header;
            RaceView bannerView=bannerExit!=0 && presentedView!=null?presentedView:v;
            RaceEvent bannerEvent=bannerView.Events.FirstOrDefault(e=>e.Kind==banner);
            string bannerKey=banner+"|"+(banner=="YELLOW FLAG"?v.YellowSectors.ToString():"")+"|"+
                (bannerEvent==null?"":bannerEvent.CarIndex+"|"+bannerEvent.Until);
            if(bannerKey!=previousBanner) { previousBanner=bannerKey; bannerChanged=DateTime.UtcNow.Ticks; }
            if(banner!="") {
                float t=Math.Min(1f,(DateTime.UtcNow.Ticks-bannerChanged)/(float)TimeSpan.FromMilliseconds(280).Ticks);
                float exit=bannerExit==0?0:Math.Min(1f,(DateTime.UtcNow.Ticks-bannerExit)/(float)TimeSpan.FromMilliseconds(280).Ticks);
                GraphicsState bs=g.Save(); g.SetClip(new Rectangle(0,top,w,EventHeight),CombineMode.Intersect);
                g.TranslateTransform(0,-((1-t)*(1-t)+exit*exit)*EventHeight); DrawBanner(g,bannerView,s,banner,w,top); g.Restore(bs);
                top+=EventHeight;
            }
            int cutoff=Cutoff(v,rows);
            float[] positions=new float[rows.Count]; bool[] moving=new bool[rows.Count];
            for(int i=0;i<rows.Count;i++) positions[i]=RowPosition(rows[i],i,out moving[i]);
            GraphicsState rowState=g.Save();
            g.SetClip(new Rectangle(0,top,w+30,Row*count),CombineMode.Intersect);
            foreach(int i in Enumerable.Range(0,rows.Count).OrderBy(n=>moving[n]?1:0)) {
                Car c=rows[i]; int y=top+(int)Math.Round(positions[i]*Row);
                Color bg=i%2==0?Palette.Panel:Palette.Bg;
                if(c.Player) bg=Palette.Mix(bg,Palette.Blue,.16f);
                BackBox(g,s,bg,0,y,w,Row);
                bool outCar=c.Eliminated || c.Result==4 || c.Result==5 || c.Result==6 || c.Result==7;
                Marks.Team(g,c,26,y+1,19,19);
                Color nameColor=outCar?Palette.Dim:Palette.White;
                string name=DriverLabel(c,s);
                bool bars=v.Qualifying && s.ShowSectorBars;
                L(g,name,48,y-(bars?2:0),s.FullNames?140:s.NameMode==2?52:84,Row,11,nameColor,true);
                if(bars) for(int j=0;j<3;j++)
                    Box(g,SectorMotion(c,j,SectorColor(c,j,overall)),49+j*14,y+19,11,2);
                int extra=w-216, tx=135+extra, tw=61;
                string timing=MainTime(c,leader,v,s,m);
                if(!v.Qualifying && m>=2 && !outCar) {
                    if(m==2) timing=c.HasLap?c.Stops.ToString():"—";
                    else if(m==3) timing=c.HasStatus?c.TyreAge.ToString():"—";
                    else {
                        int diff=c.Grid>0?c.Grid-(i+1):0;
                        timing=(diff>0?"▲ ":diff<0?"▼ ":"– ")+Math.Abs(diff);
                    }
                }
                bool purple=c==fastest && PurpleTime(s) &&
                    ((v.Qualifying && MainTime(c,leader,v,s,m)==Telemetry.FormatTime(c.Best)) ||
                     (v.Race && (Status(c,false)=="" || Status(c,false)=="FINISHED") && (m==0 || (m==1 && c.Last==c.Best))));
                Color timeColor=outCar?Palette.Dim:purple?Palette.Purple:
                    timing=="IN PIT"||timing=="PIT"||timing=="Out Lap"?Palette.Green:Palette.White;
                if(!v.Qualifying && m==4 && c.Grid>0) timeColor=c.Grid>i+1?Palette.Green:c.Grid<i+1?Palette.Red:Palette.Muted;
                AnimatedTime(g,c,leader,fastest,v,s,m,i+1,tx,y,tw,timeColor);
                if(c.HasStatus) AnimatedTyre(g,c,outCar,w-16,y);
                bool icon=c==fastest && FastIcon(s), fl=c==fastest && !icon && PurpleTime(s) && v.Race && m==0;
                string badge=v.Qualifying && Status(c,true)=="P"?"P":c.Result==3?"FINISH":
                    s.ShowEvents && c.NoticeUntil>DateTime.UtcNow.Ticks?c.Notice:"";
                BadgeMotion(g,c,icon+"|"+fl+"|"+badge,w+1,y,delegate {
                    if(icon) Stopwatch(g,w+1,y+2);
                    else if(fl) C(g,"FL",w+1,y,14,Row,9,Palette.Purple,true);
                    int badgeX=w+1+(icon || fl?15:0);
                    if(badge=="P") {
                        Box(g,Palette.White,badgeX,y+3,13,15); C(g,"P",badgeX,y+2,13,16,10,Palette.Bg,true);
                    } else if(badge=="FINISH") Chequer(g,badgeX,y+4,13);
                    else if(badge!="") Alert(g,badgeX,y+2,badge=="WARNING"?Palette.Yellow:Palette.Red);
                });
            }
            g.Restore(rowState);
            // Position cells remain fixed while driver rows slide between places.
            for(int i=0;i<rows.Count;i++) {
                Car c=rows[i]; int y=top+i*Row;
                bool outCar=c.Eliminated || c.Result==4 || c.Result==5 || c.Result==6 || c.Result==7;
                BackBox(g,s,i%2==0?Palette.Panel:Palette.Bg,0,y,23,Row);
                if(i==0 && !outCar) Box(g,Palette.Red,0,y,23,Row-1);
                else if(v.Qualifying && cutoff>0 && i>=cutoff) Hatch(g,0,y,23,Row-1);
                C(g,(i+1).ToString(),0,y,23,Row,12,outCar?Palette.Dim:Palette.White,true);
            }
            if(cutoff>0 && cutoff<rows.Count) Box(g,Palette.Red,0,top+cutoff*Row-1,w,1);
            if(rows.Count==0) L(g,"Waiting for UDP data",8,top,w-16,Row,11,Palette.Muted,false);
            int bottom=top+count*Row;
            if(v.Qualifying && s.ShowProximity) {
                BackBox(g,s,Palette.Panel,0,bottom,w,CompareHeight);
                Car player=rows.FirstOrDefault(c=>c.Player), reference=leader; string label="LEADER";
                int rank=ProjectedRank(player,rows);
                if(player!=null && cutoff>0 && cutoff<rows.Count && rank>=cutoff-1 && rows[cutoff-1].Best>0) {
                    reference=rows[cutoff-1]; label="CUT P"+cutoff;
                    if(reference==player && rows[cutoff].Best>0) { reference=rows[cutoff]; label="OUT P"+(cutoff+1); }
                }
                int value=player!=null?(player.ProjectedMs>0?player.ProjectedMs:player.Best):0;
                L(g,(player!=null && player.ProjectedMs>0 && rank>0?"~P"+rank+" · ":"")+label,6,bottom,104,CompareHeight,9,Palette.Muted,true);
                R(g,player!=null && reference!=null && player!=reference && value>0 && reference.Best>0?
                    (player.ProjectedMs>0?"~":"")+Delta(value-reference.Best):"—",108,bottom,w-115,CompareHeight,11,Palette.Yellow,true);
                bottom+=CompareHeight;
            }
            if(s.ShowWeather) {
                BackBox(g,s,Palette.Panel,0,bottom,w,WeatherHeight);
                WeatherIcon(g,v.Weather,5,bottom+6);
                L(g,v.HasSession?Weather(v.Weather):"WAITING",24,bottom+1,100,14,9,Palette.White,true);
                L(g,v.HasSession?"AIR "+v.AirTemp+"° · TRACK "+v.TrackTemp+"°":"",24,bottom+15,125,13,8,Palette.Muted,false);
                R(g,v.RainChance>=0?v.RainChance+"%":"—",w-43,bottom,37,WeatherHeight,10,Palette.Blue,true);
                bottom+=WeatherHeight;
            }
            BackBox(g,s,Palette.Bg,0,bottom,w,Footer);
            L(g,"APEX / TIMING",6,bottom,85,Footer,8,Palette.Dim,true);
            R(g,interactive?"CTRL+ALT+S":"LOCKED",95,bottom,w-101,Footer,8,Palette.Dim,true);
            bottom+=Footer;
            if(v.Qualifying && s.ShowQualCards) DrawCards(g,rows,leader,s,bottom+3);
            g.Restore(state);
        }
    }
}
