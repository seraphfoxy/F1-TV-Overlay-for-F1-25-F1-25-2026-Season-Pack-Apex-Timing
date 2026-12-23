using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace ApexTiming {
    public static class Tests {
        sealed class LayerTestWindow : Form {
            protected override CreateParams CreateParams {
                get { CreateParams p=base.CreateParams; p.ExStyle|=Native.WS_EX_LAYERED; return p; }
            }
        }
        static int assertions;
        static void Check(bool condition,string message) { assertions++; if(!condition) throw new Exception(message); }
        static void Put16(byte[] b,int at,int v) { b[at]=(byte)v; b[at+1]=(byte)(v>>8); }
        static void Put32(byte[] b,int at,int v) { byte[] t=BitConverter.GetBytes(v); Array.Copy(t,0,b,at,4); }
        static void PutFloat(byte[] b,int at,float v) { byte[] t=BitConverter.GetBytes(v); Array.Copy(t,0,b,at,4); }
        static byte[] Packet(int fmt,int id,int length) {
            byte[] b=new byte[length]; Put16(b,0,fmt); b[2]=25; b[5]=1; b[6]=(byte)id; b[7]=7; b[27]=1; b[28]=255; return b;
        }
        static void TestFormat(int fmt) {
            int n=fmt==2025?22:24;
            Telemetry t=new Telemetry();
            byte[] s=Packet(fmt,1,fmt==2025?753:926); s[32]=57; Put16(s,33,5793); s[35]=15; s[36]=10; s[153]=1;
            Check(t.Process(s),"session "+fmt);
            byte[] p=Packet(fmt,4,30+(fmt==2025?57:60)*n); p[29]=2;
            int stride=fmt==2025?57:60;
            for(int i=0;i<2;i++) {
                int o=30+i*stride; p[o]=1;
                if(fmt==2025) { p[o+1]=(byte)(i==0?54:58); p[o+3]=(byte)(i==0?8:1); p[o+5]=44; }
                else { Put16(p,o+1,i==0?54:58); Put16(p,o+5,i==0?484:477); p[o+8]=44; }
                byte[] name=Encoding.UTF8.GetBytes("Test"); Array.Copy(name,0,p,o+(fmt==2025?7:10),name.Length);
            }
            Check(t.Process(p),"participants "+fmt);
            byte[] l=Packet(fmt,2,29+57*n+2);
            for(int i=0;i<2;i++) { int o=29+i*57; l[o+32]=(byte)(i+1); l[o+33]=12; l[o+35]=1; l[o+43]=(byte)(i+1); l[o+45]=2; }
            Put16(l,29+57+17,1432); Put16(l,29+57+14,1432);
            Check(t.Process(l),"lap "+fmt);
            byte[] st=Packet(fmt,7,29+(fmt==2025?55:59)*n); int ss=fmt==2025?55:59;
            st[29+26]=17; st[29+27]=8; st[29+ss+26]=16;
            Check(t.Process(st),"status "+fmt);
            byte[] tel=Packet(fmt,6,29+(fmt==2025?60:59)*n+3); Put16(tel,29,312);
            Check(t.Process(tel),"telemetry "+fmt);
            byte[] hist=Packet(fmt,11,1460); hist[29]=0; hist[30]=1; Put32(hist,36,85432); hist[49]=1;
            Check(t.Process(hist),"history "+fmt);
            byte[] ev=Packet(fmt,3,45); Array.Copy(Encoding.ASCII.GetBytes("OVTK"),0,ev,29,4); ev[33]=1; ev[34]=0;
            Check(t.Process(ev),"event "+fmt);
            RaceView v=t.Snapshot();
            Check(v.Cars.Length==2 && v.Format==fmt && v.Safety==1 && v.Track==10,"snapshot "+fmt);
            Check(v.Cars[0].Name=="Lando Norris" && v.Cars[0].Tyre==17 && v.Cars[0].TyreAge==8 && v.Cars[0].Speed==312 && v.Cars[0].Best==85432,"car "+fmt);
            Check(v.Cars[1].LeaderMs==1432 && v.Cars[1].Player && v.Events[0].Kind=="OVERTAKE","event detail "+fmt);
            Check(!t.Process(new byte[8]) && !t.Process(Packet(fmt,2,50)),"invalid packets "+fmt);
            byte[] next=Packet(fmt,1,fmt==2025?753:926); next[7]=8; next[35]=5;
            Check(t.Process(next) && t.Snapshot().Cars.Length==0,"session reset "+fmt);
        }
        static void SectorTime(byte[] b,int at,int ms) {
            Put16(b,at,ms%60000); b[at+2]=(byte)(ms/60000);
        }
        static void TestQualifying(int fmt,bool reversed) {
            int n=fmt==2025?22:24;
            Telemetry t=new Telemetry();
            byte[] session=Packet(fmt,1,fmt==2025?753:926);
            session[35]=5; Put16(session,33,5700); Put16(session,38,800); Put16(session,40,1200);
            PutFloat(session,745,1900); PutFloat(session,749,3800);
            session[155]=1; session[156]=5; session[157]=6; session[163]=35;
            Check(t.Process(session),"qualifying session "+fmt);
            byte[] history=Packet(fmt,11,1460); history[29]=0; history[30]=1;
            Put32(history,36,90000); SectorTime(history,40,28000); SectorTime(history,43,31000); SectorTime(history,46,31000); history[49]=15;
            t.Process(history);
            byte[] lap=Packet(fmt,2,29+57*n+2); lap[27]=1;
            for(int i=0;i<2;i++) {
                int o=29+i*57; lap[o+32]=(byte)(i+1); lap[o+33]=1; lap[o+45]=2;
                lap[o+(reversed?43:44)]=1;
            }
            int car=29+57; Put32(lap,car+4,28500); SectorTime(lap,car+8,28500);
            PutFloat(lap,car+20,1900); lap[car+36]=1;
            t.Process(lap); RaceView v=t.Snapshot(); Car c=v.Cars[1];
            Check(v.RainChance==35 && v.TrackTemp==0 && v.ForecastMinute==6,"forecast "+fmt);
            Check(c.Player && c.Flying && c.CurrentSectors[0]==28500 && c.SectorBest[0]==28500,"live sector "+fmt);
            Check(c.LiveDeltaMs==500 && c.ProjectedMs==90500,"live comparison "+fmt);
            Check(v.Cars[0].BestLapSectors[2]==31000 && v.Cars[0].SectorBest[1]==31000,"history sectors "+fmt);
            lap[car+37]=1; t.Process(lap);
            Check(t.Snapshot().Cars[1].LiveDeltaMs==Int32.MinValue,"invalid lap "+fmt);
            session[35]=6; t.Process(session);
            Check(t.Snapshot().Cars[0].Best==0 && t.Snapshot().Cars[0].PreviousBest==90000,"stage reset "+fmt);
        }
        static void TestCutoff() {
            RaceView v=Demo.View(); var rows=CompactTower.Order(v);
            Check(CompactTower.Cutoff(v,rows)==16,"22-car cutoff");
            v.SessionType=8; Check(CompactTower.Cutoff(v,rows)==0,"short qualifying no cutoff");
            v.SessionType=6; Check(CompactTower.Cutoff(v,rows)==10,"Q2 cutoff");
            LapTrace trace=new LapTrace(); trace.Add(0,1); trace.Add(100,2000); trace.Add(200,4000);
            int time; Check(trace.TimeAt(150,out time) && time==3000,"lap trace interpolation");
        }
        static void TestKnockout() {
            Telemetry t=new Telemetry();
            byte[] session=Packet(2026,1,926); session[35]=5; Put16(session,33,5700); t.Process(session);
            byte[] lap=Packet(2026,2,1399);
            for(int i=0;i<22;i++) {
                int o=29+i*57; lap[o+32]=(byte)(i+1); lap[o+33]=1; lap[o+45]=2;
            }
            t.Process(lap);
            for(int i=0;i<22;i++) {
                byte[] h=Packet(2026,11,1460); h[29]=(byte)i; h[30]=1;
                Put32(h,36,90000+i*100); h[49]=1; t.Process(h);
            }
            session[35]=6; t.Process(session);
            RaceView v=t.Snapshot();
            Check(v.Cars.Count(c=>c.Eliminated)==6 && v.Cars[16].Eliminated,"Q1 elimination");
            byte[] h2=Packet(2026,11,1460); h2[29]=0; h2[30]=1; Put32(h2,36,90000); h2[49]=1; t.Process(h2);
            Check(t.Snapshot().Cars[0].Best==0,"previous stage excluded");
            h2[30]=2; Put32(h2,50,89000); h2[63]=1; t.Process(h2);
            Check(t.Snapshot().Cars[0].Best==89000,"new stage lap");
            session[35]=7; t.Process(session);
            Check(t.Snapshot().Cars.Count(c=>c.Eliminated)==12,"Q2 elimination");
        }
        static void TestBackgroundOpacity() {
            Settings s=new Settings{BackgroundOnly=true,Opacity=40};
            RaceView v=Demo.View(); int w=CompactTower.WidthFor(s), h=CompactTower.Height(22,s,true);
            Check(w==252 && LayerSurface.WindowAlpha(s)==255,"compact width and background alpha");
            using(LayerSurface surface=new LayerSurface(w,h)) {
                using(Graphics g=surface.BeginDrawing()) {
                    CompactTower.Draw(g,v,s,1,true); g.Flush(FlushIntention.Sync);
                }
                Check(Math.Abs(surface.PixelAt(3,40).A-102)<=1 && Math.Abs(surface.PixelAt(249,90).A-102)<=1,
                    "panel alpha "+surface.PixelAt(3,40).A+" / "+surface.PixelAt(249,90).A);
                Check(surface.PixelAt(1,1).A==255 && surface.PixelAt(96,84).A==255,"foreground alpha");
                bool opaqueText=false;
                for(int y=76;y<95 && !opaqueText;y++) for(int x=51;x<88;x++)
                    if(surface.PixelAt(x,y).A==255) { opaqueText=true; break; }
                Check(opaqueText,"text remains opaque");
                s.Opacity=0;
                using(Graphics g=surface.BeginDrawing()) {
                    CompactTower.Draw(g,v,s,1,true); g.Flush(FlushIntention.Sync);
                }
                Check(surface.PixelAt(3,40).A==0 && surface.PixelAt(96,84).A==255,"transparent panel, opaque split");
                s.Opacity=100;
                using(Graphics g=surface.BeginDrawing()) {
                    CompactTower.Draw(g,v,s,1,true); g.Flush(FlushIntention.Sync);
                }
                Check(surface.PixelAt(3,40).A==255,"opaque panel");
                using(LayerTestWindow window=new LayerTestWindow()) {
                    window.Size=new Size(w,h);
                    IntPtr handle=window.Handle;
                    surface.Present(handle,255); surface.Present(handle,102);
                    Check(handle!=IntPtr.Zero,"layered window presentation");
                }
            }
            s.BackgroundOnly=false; s.Opacity=40;
            Check(LayerSurface.WindowAlpha(s)==102,"whole-window alpha");
            Check(LayerSurface.Alpha(-1)==0 && LayerSurface.Alpha(101)==255,"alpha bounds");
        }
        static void TestLogoResources() {
            var assembly=System.Reflection.Assembly.GetExecutingAssembly();
            foreach(int season in new int[]{2025,2026}) for(int team=0;team<(season==2025?10:11);team++) {
                string key="logo."+season+"."+team;
                using(Stream stream=assembly.GetManifestResourceStream(key)) {
                    Check(stream!=null,"missing "+key);
                    using(Image image=Image.FromStream(stream)) Check(image.Width>0 && image.Height>0,"invalid "+key);
                }
            }
        }
        public static int Run() {
            try {
                TestFormat(2025); TestFormat(2026); Check(Demo.View().Cars.Length==22,"demo count");
                TestQualifying(2025,false); TestQualifying(2026,true); TestCutoff(); TestKnockout(); TestBackgroundOpacity(); TestLogoResources();
                Telemetry gaps=new Telemetry();
                byte[] session=Packet(2025,1,753); session[35]=15; Put16(session,33,5000); gaps.Process(session);
                for(int second=1;second<=3;second++) {
                    byte[] lap=Packet(2025,2,1285); PutFloat(lap,15,second);
                    for(int i=0;i<2;i++) {
                        int o=29+i*57; lap[o+32]=(byte)(i+1); lap[o+33]=1; lap[o+45]=2;
                        PutFloat(lap,o+24,second*100-i*50);
                    }
                    gaps.Process(lap);
                }
                Check(gaps.Snapshot().Cars[1].EstimatedLeaderMs==500,"distance interpolation");
                Telemetry t=new Telemetry();
                try {
                    Check(t.Start(0),"local listener");
                    using(UdpClient sender=new UdpClient()) {
                        byte[] s=Packet(2026,1,926); s[35]=15; s[36]=10;
                        sender.Send(s,s.Length,new IPEndPoint(IPAddress.Loopback,t.LocalPort));
                    }
                    for(int i=0;i<40 && !t.Snapshot().HasSession;i++) Thread.Sleep(50);
                    Check(t.Snapshot().HasSession && t.Snapshot().Format==2026,"local UDP delivery");
                } finally { t.Stop(); }
                Console.WriteLine("PASS: "+assertions+" checks"); return 0;
            }
            catch(Exception e) { Console.WriteLine("FAIL: "+e); return 1; }
        }
        public static void Render(string path) {
            RaceView v=Demo.View(); Settings s=new Settings(); int h=CompactTower.Height(22,s,true);
            for(int i=0;i<3;i++) CompactTower.Cycle();
            Thread.Sleep(320);
            using(Bitmap b=new Bitmap(CompactTower.WidthFor(s),h)) using(Graphics g=Graphics.FromImage(b)) {
                CompactTower.Draw(g,v,s,1,true); b.Save(path,ImageFormat.Png);
            }
        }
        public static void RenderOpacity(string path) {
            RaceView v=Demo.View(); Settings s=new Settings{BackgroundOnly=true,Opacity=45,AutoRotate=false};
            int w=CompactTower.WidthFor(s), h=CompactTower.Height(22,s,true);
            for(int i=0;i<3;i++) CompactTower.Cycle();
            Thread.Sleep(320);
            using(Bitmap panel=new Bitmap(w,h,PixelFormat.Format32bppPArgb))
            using(Bitmap result=new Bitmap(w*2+36,h+42,PixelFormat.Format32bppArgb)) {
                using(Graphics g=Graphics.FromImage(panel)) {
                    g.Clear(Color.Transparent); CompactTower.Draw(g,v,s,1,true);
                }
                using(Graphics g=Graphics.FromImage(result)) {
                    using(LinearGradientBrush bg=new LinearGradientBrush(new Rectangle(0,0,result.Width,result.Height),
                        Color.FromArgb(86,120,143),Color.FromArgb(34,63,75),45f)) g.FillRectangle(bg,0,0,result.Width,result.Height);
                    using(Pen p=new Pen(Color.FromArgb(100,160,169),3)) {
                        for(int x=-h;x<result.Width;x+=65) g.DrawLine(p,x,0,x+h,h);
                    }
                    using(Font f=new Font("Segoe UI",13,FontStyle.Bold,GraphicsUnit.Pixel))
                    using(Brush b=new SolidBrush(Color.White)) {
                        g.DrawString("Background only · 45%",f,b,8,7);
                        g.DrawString("Whole window · 45%",f,b,w+24,7);
                    }
                    g.DrawImageUnscaled(panel,8,31);
                    s.BackgroundOnly=false;
                    using(Bitmap whole=new Bitmap(w,h,PixelFormat.Format32bppPArgb)) {
                        using(Graphics p=Graphics.FromImage(whole)) CompactTower.Draw(p,v,s,1,true);
                        ColorMatrix matrix=new ColorMatrix(); matrix.Matrix33=.45f;
                        using(ImageAttributes attr=new ImageAttributes()) {
                            attr.SetColorMatrix(matrix);
                            g.DrawImage(whole,new Rectangle(w+24,31,w,h),0,0,w,h,GraphicsUnit.Pixel,attr);
                        }
                    }
                }
                result.Save(path,ImageFormat.Png);
            }
        }
        public static void IconFile(string path) {
            using(Bitmap b=new Bitmap(64,64,PixelFormat.Format32bppArgb)) using(Graphics g=Graphics.FromImage(b)) {
                g.SmoothingMode=SmoothingMode.AntiAlias; g.Clear(Palette.Bg);
                Tower.Rect(g,Palette.Red,0,0,64,4); Marks.Brand(g,10,9,44,46);
                using(MemoryStream png=new MemoryStream()) {
                    b.Save(png,ImageFormat.Png); byte[] data=png.ToArray();
                    using(BinaryWriter w=new BinaryWriter(File.Create(path))) {
                        w.Write((ushort)0); w.Write((ushort)1); w.Write((ushort)1);
                        w.Write((byte)64); w.Write((byte)64); w.Write((byte)0); w.Write((byte)0);
                        w.Write((ushort)1); w.Write((ushort)32); w.Write(data.Length); w.Write(22); w.Write(data);
                    }
                }
            }
        }
    }
}
