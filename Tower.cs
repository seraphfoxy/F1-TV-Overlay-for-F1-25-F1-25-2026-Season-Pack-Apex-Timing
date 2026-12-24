using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ApexTiming {
    public static class Palette {
        public static Color Hex(int rgb) { return Color.FromArgb((rgb>>16)&255,(rgb>>8)&255,rgb&255); }
        public static readonly Color Bg=Hex(0x10121A), Panel=Hex(0x191C27), Line=Hex(0x2B3040),
            White=Hex(0xF5F6FA), Muted=Hex(0x9CA5B9), Dim=Hex(0x667086), Red=Hex(0xF02D3A),
            Green=Hex(0x3DDBA2), Yellow=Hex(0xFFD34E), Purple=Hex(0xC580FF), Blue=Hex(0x52A7FF);
        static readonly int[] Teams={0x35D9C0,0xF33C47,0x5279FF,0x4C8DFF,0x22AE88,0xF46BB3,0x6985FF,0xB9BECB,0xFF9B35,0x78E647,0xC9A963};
        static readonly int[] Teams26={0x27F4D2,0xE8002D,0x3671C6,0x1868DB,0x229971,0x00A1E8,0x6692FF,0xDEE1E2,0xFF8000,0xFF2D00,0xAAAAAD};
        public static Color Team(Car c) {
            int n=Names.TeamBase(c.TeamId);
            if(c.MyTeam && c.Livery!=0) return Hex(c.Livery);
            if(n>=0 && n<Teams.Length) return Hex(c.TeamId>=476 && c.TeamId<=486?Teams26[n]:Teams[n]);
            return c.Livery!=0?Hex(c.Livery):Hex(0xA8AFC2);
        }
        public static Color Mix(Color a,Color b,float t) {
            return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));
        }
    }

    public static class Marks {
        static readonly string[] Codes={"MER","FER","RBR","WIL","AST","ALP","RB","HAA","MCL","SAU","CAD"};
        static readonly string[] Slugs25={"mercedes","ferrari","redbullracing","williams","astonmartin","alpine","racingbulls","haas","mclaren","kicksauber","cadillac"};
        static readonly string[] Slugs26={"mercedes","ferrari","redbullracing","williams","astonmartin","alpine","racingbulls","haas","mclaren","audi","cadillac"};
        static readonly Dictionary<string,Bitmap> logos=new Dictionary<string,Bitmap>();
        static readonly Font badgeFont=new Font("Segoe UI",7f,FontStyle.Bold,GraphicsUnit.Pixel);
        static void Polygon(Graphics g,Color c,params float[] xy) {
            PointF[] points=new PointF[xy.Length/2];
            for(int i=0;i<points.Length;i++) points[i]=new PointF(xy[2*i],xy[2*i+1]);
            using(Brush b=new SolidBrush(c)) g.FillPolygon(b,points);
        }
        // F1 mark, matching the original overlay.
        public static void Brand(Graphics g,float x,float y,float w,float h) { Brand(g,x,y,w,h,Palette.Red); }
        public static void Brand(Graphics g,float x,float y,float w,float h,Color ink) {
            GraphicsState state=g.Save(); g.TranslateTransform(x,y+h*.19f); g.ScaleTransform(w/24f,h*.62f/6f);
            Color r=ink;
            using(Brush b=new SolidBrush(r)) {
                using(GraphicsPath p=new GraphicsPath()) {
                    p.StartFigure(); p.AddLine(9.6f,2.24f,17.51f,2.24f); p.AddLine(17.51f,2.24f,19.75f,0);
                    p.AddLine(19.75f,0,9.39f,0);
                    p.AddBezier(9.39f,0,6.54f,0,5.77f,.34f,4.22f,1.81f);
                    p.AddBezier(4.22f,1.81f,2.71f,3.3f,0,6,0,6); p.AddLine(0,6,3.38f,6);
                    p.AddBezier(3.38f,6,4.15f,5.25f,5.58f,3.87f,6.23f,3.25f);
                    p.AddBezier(6.23f,3.25f,7.15f,2.38f,7.6f,2.24f,9.6f,2.24f);
                    p.CloseFigure(); g.FillPath(b,p);
                }
                Polygon(g,r,20.39f,0,14.39f,6,18,6,24,0);
                using(GraphicsPath p=new GraphicsPath()) {
                    p.StartFigure(); p.AddLine(17.14f,2.61f,9.88f,2.61f);
                    p.AddBezier(9.88f,2.61f,7.66f,2.61f,7.28f,2.73f,6.33f,3.68f);
                    p.AddBezier(6.33f,3.68f,5.44f,4.57f,4,6,4,6); p.AddLine(4,6,7.15f,6);
                    p.AddBezier(7.15f,6,7.4f,5.75f,7.66f,5.5f,7.9f,5.25f);
                    p.AddBezier(7.9f,5.25f,8.39f,4.76f,8.65f,4.7f,9.68f,4.7f);
                    p.AddLine(9.68f,4.7f,15.05f,4.7f); p.CloseFigure(); g.FillPath(b,p);
                }
            }
            g.Restore(state);
        }
        static Bitmap LocalLogo(int team,bool season26) {
            string key=(season26?"2026-":"2025-")+(season26?Slugs26[team]:Slugs25[team])+".png";
            Bitmap logo;
            if(logos.TryGetValue(key,out logo)) return logo;
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"logos",key);
            try {
                if(File.Exists(path)) using(Image image=Image.FromFile(path)) logo=new Bitmap(image);
                else {
                    string resource="logo."+(season26?"2026":"2025")+"."+team;
                    using(Stream stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)) {
                        if(stream!=null) using(Image image=Image.FromStream(stream)) logo=new Bitmap(image);
                    }
                }
            } catch(ArgumentException) { logo=null; } catch(IOException) { logo=null; }
            logos[key]=logo; return logo;
        }
        static readonly Dictionary<string,Bitmap> colored=new Dictionary<string,Bitmap>();
        static Bitmap ColoredLogo(int team,bool season26) {
            string key=team+":"+season26; Bitmap result;
            if(colored.TryGetValue(key,out result)) return result;
            Bitmap original=LocalLogo(team,season26); if(original==null) return null;
            // Preserve full-color artwork supplied as a local override.
            for(int y=0;y<original.Height;y+=4) for(int x=0;x<original.Width;x+=4) {
                Color p=original.GetPixel(x,y);
                if(p.A>40 && Math.Max(p.R,Math.Max(p.G,p.B))-Math.Min(p.R,Math.Min(p.G,p.B))>24) {
                    colored[key]=original; return original;
                }
            }
            int[] inks={0xE4E8EB,0xF5D34F,0xF33946,0xFFFFFF,0xA8C6C1,0x28A5E0,0xE7EAF2,0xF02D3A,0xFF8700,0xC8CED4,0xD5D8DB};
            Color ink=Palette.Hex(team==9?(season26?0xE3443D:0x79E33D):inks[team]); result=new Bitmap(original.Width,original.Height,PixelFormat.Format32bppPArgb);
            ColorMatrix matrix=new ColorMatrix();
            matrix.Matrix00=ink.R/255f; matrix.Matrix11=ink.G/255f; matrix.Matrix22=ink.B/255f;
            using(Graphics g=Graphics.FromImage(result)) using(ImageAttributes attr=new ImageAttributes()) {
                attr.SetColorMatrix(matrix);
                g.DrawImage(original,new Rectangle(0,0,result.Width,result.Height),0,0,original.Width,original.Height,GraphicsUnit.Pixel,attr);
            }
            colored[key]=result; return result;
        }
        public static void Team(Graphics g,Car c,float x,float y,float w,float h) {
            int team=c.MyTeam?-1:Names.TeamBase(c.TeamId);
            bool season26=c.TeamId>=476 && c.TeamId<=486;
            if(team>=0 && team<Codes.Length) {
                Bitmap logo=ColoredLogo(team,season26);
                if(logo!=null) {
                    InterpolationMode old=g.InterpolationMode; g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    if(team==2) using(Brush disc=new SolidBrush(Palette.Hex(0xFFCC32))) g.FillEllipse(disc,x+w*.35f,y+h*.32f,w*.30f,h*.36f);
                    g.DrawImage(logo,x,y,w,h); g.InterpolationMode=old; return;
                }
            }
            string code=team>=0 && team<Codes.Length?(season26 && team==9?"AUD":Codes[team]):c.MyTeam?"MY":"TM";
            Color color=Palette.Team(c);
            using(Brush bg=new SolidBrush(Palette.Panel)) g.FillRectangle(bg,x,y+2,w,h-4);
            using(Brush accent=new SolidBrush(color)) g.FillRectangle(accent,x,y+2,2,h-4);
            using(Brush text=new SolidBrush(Palette.White)) using(StringFormat f=StringFormat.GenericTypographic) {
                f.FormatFlags|=StringFormatFlags.NoWrap;
                SizeF size=g.MeasureString(code,badgeFont,PointF.Empty,f);
                g.DrawString(code,badgeFont,text,new PointF(x+2+(w-2-size.Width)/2,y+(h-size.Height)/2),f);
            }
        }
    }

    public static class Demo {
        public static RaceView View() {
            int[] teams={8,1,2,0,8,1,0,2,3,4,5,6,7,9,3,6,7,5,10,4,9,10};
            string[] names={"Lando Norris","Charles Leclerc","Max Verstappen","George Russell","Oscar Piastri","Lewis Hamilton","Kimi Antonelli","Isack Hadjar","Alexander Albon","Fernando Alonso","Pierre Gasly","Liam Lawson","Oliver Bearman","Nico Hülkenberg","Carlos Sainz","Arvid Lindblad","Esteban Ocon","Franco Colapinto","Sergio Pérez","Lance Stroll","Gabriel Bortoleto","Valtteri Bottas"};
            int[] gaps={0,1428,2864,4116,5521,6912,8004,10234,12107,14111,15903,17778,20045,21887,23902,25678,27901,30245,32816,35099,38914,41218};
            RaceView v=new RaceView{Format=2026,SessionType=5,Track=10,TotalLaps=44,TrackLength=5793,TimeLeft=823,AirTemp=24,TrackTemp=36,Weather=2,RainChance=35,Preview=true,HasSession=true,HasLap=true};
            List<Car> cars=new List<Car>();
            for(int i=0;i<22;i++) {
                Car c=new Car{Index=i,Name=names[i],TeamId=476+teams[i],Position=i+1,Grid=i==1?3:(i==2?2:i+1),Lap=18,Pit=0,Stops=i%3==0?1:0,
                    Tyre=i%3==0?17:(i%4==0?16:18),TyreAge=7+i%8,LeaderMs=gaps[i],FrontMs=i==0?0:gaps[i]-gaps[i-1],Best=85480+i*133,
                    Result=2,HasLap=true,HasParticipant=true,HasStatus=true,HasTelemetry=true,Speed=285,ErsPct=72,Player=i==6};
                int s1=27340+i*41, s2=31520+i*54;
                c.BestLapSectors=new int[]{s1,s2,c.Best-s1-s2};
                c.SectorBest=new int[]{s1,s2,c.Best-s1-s2};
                if(i%4!=3) {
                    c.DriverStatus=1; c.Flying=true; c.Sector=1+i%2; c.CurrentMs=30000+i*1850;
                    c.CurrentSectors[0]=s1+(i%3==0?0:i%3==1?-12:80);
                    if(i%3==1) c.SectorBest[0]=c.CurrentSectors[0];
                    if(c.Sector==2) c.CurrentSectors[1]=s2+(i%3==1?130:0);
                    c.LiveDeltaMs=125+i*47; c.ProjectedMs=85480+c.LiveDeltaMs;
                } else { c.DriverStatus=i%8==3?0:3; c.Pit=0; }
                if(i==1) { c.Highlight="OVERTAKE"; c.HighlightUntil=Int64.MaxValue; }
                cars.Add(c);
            }
            v.Cars=cars.ToArray();
            v.Events.Add(new RaceEvent{Kind="OVERTAKE",CarIndex=1,Detail="Passed Max Verstappen",Until=Int64.MaxValue});
            v.Events.Add(new RaceEvent{Kind="PIT LANE",CarIndex=4,Detail="Entering pit lane",Until=Int64.MaxValue});
            return v;
        }
    }

    public static class Tower {
        public static void Rect(Graphics g,Color c,float x,float y,float w,float h) {
            if(w<=0 || h<=0) return; using(Brush b=new SolidBrush(c)) g.FillRectangle(b,x,y,w,h);
        }
        public static List<Car> Order(RaceView v) {
            if(v.Qualifying || (v.HasSession && !v.Race)) {
                return v.Cars.Where(c=>c.HasLap || c.HasParticipant).OrderBy(c=>c.Best>0?0:1).ThenBy(c=>c.Best>0?c.Best:Int32.MaxValue)
                    .ThenBy(c=>c.Position>0?c.Position:99).ThenBy(c=>c.Index).ToList();
            }
            return v.Cars.Where(c=>c.HasLap || c.HasParticipant).OrderBy(c=>c.Position>0?c.Position:99).ThenBy(c=>c.Index).ToList();
        }
    }
}
