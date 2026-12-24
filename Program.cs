using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ApexTiming {
    public sealed class Settings {
        public int Port=20777, Scale=100, Opacity=94, X=-100000, Y=-100000;
        public int NameMode=1, FastestStyle=0;
        public bool FullNames { get { return NameMode==0; } set { NameMode=value?0:1; } }
        public bool Interval=false, ShowEvents=true, Locked=false, Preview=true, AutoRotate=true, ShowWeather=true, BackgroundOnly=false;
        public bool ShowProximity=true, ShowQualCards=false, ShowSectorBars=true;
        public string FilePath;
        public static Settings Load(string path) {
            Settings s=new Settings(); s.FilePath=path;
            try {
                if(!File.Exists(path)) return s;
                foreach(string line in File.ReadAllLines(path)) {
                    int p=line.IndexOf('='); if(p<0) continue;
                    string k=line.Substring(0,p).Trim(), v=line.Substring(p+1).Trim(); int n; bool b;
                    if(Int32.TryParse(v,out n)) {
                        if(k=="Port" && n>=1 && n<=65535) s.Port=n;
                        if(k=="Scale" && n>=50 && n<=180) s.Scale=n;
                        if(k=="Opacity" && n>=0 && n<=100) s.Opacity=n;
                        if(k=="X") s.X=n; if(k=="Y") s.Y=n;
                        if(k=="NameMode" && n>=0 && n<=2) s.NameMode=n;
                        if(k=="FastestStyle" && n>=0 && n<=3) s.FastestStyle=n;
                    }
                    if(Boolean.TryParse(v,out b)) {
                        if(k=="FullNames") s.FullNames=b; if(k=="Interval") s.Interval=b;
                        if(k=="ShowEvents") s.ShowEvents=b; if(k=="Locked") s.Locked=b; if(k=="Preview") s.Preview=b;
                        if(k=="AutoRotate") s.AutoRotate=b; if(k=="ShowWeather") s.ShowWeather=b;
                        if(k=="BackgroundOnly") s.BackgroundOnly=b;
                        if(k=="ShowProximity") s.ShowProximity=b; if(k=="ShowQualCards") s.ShowQualCards=b;
                        if(k=="ShowSectorBars") s.ShowSectorBars=b;
                    }
                }
            } catch(IOException) {} catch(UnauthorizedAccessException) {}
            return s;
        }
        public bool Save() {
            try {
                File.WriteAllLines(FilePath,new string[] {
                    "Port="+Port,"Scale="+Scale,"Opacity="+Opacity,"X="+X,"Y="+Y,
                    "FullNames="+FullNames,"Interval="+Interval,"ShowEvents="+ShowEvents,"Locked="+Locked,"Preview="+Preview,
                    "AutoRotate="+AutoRotate,"ShowWeather="+ShowWeather,"BackgroundOnly="+BackgroundOnly,
                    "ShowProximity="+ShowProximity,"ShowQualCards="+ShowQualCards,
                    "NameMode="+NameMode,"FastestStyle="+FastestStyle,"ShowSectorBars="+ShowSectorBars
                }); return true;
            } catch(IOException) { return false; } catch(UnauthorizedAccessException) { return false; }
        }
    }

    static class Native {
        public const int GWL_EXSTYLE=-20, WS_EX_TRANSPARENT=0x20, WS_EX_TOOLWINDOW=0x80, WS_EX_LAYERED=0x80000, WS_EX_NOACTIVATE=0x08000000;
        public const int WM_HOTKEY=0x0312, MOD_ALT=1, MOD_CONTROL=2, MOD_NOREPEAT=0x4000;
        public const int SWP_NOSIZE=1, SWP_NOMOVE=2, SWP_NOACTIVATE=0x10;
        public static readonly IntPtr TOPMOST=new IntPtr(-1);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll",SetLastError=true)] public static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll",SetLastError=true)] public static extern int SetWindowLong(IntPtr h,int index,int value);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,int flags);
        [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte alpha,uint flags);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,int modifiers,int key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
    }

    public sealed class Overlay : Form {
        readonly TowerApp app;
        RaceView view=new RaceView();
        float actualScale=1, dragScale;
        bool dragging, resizing;
        Point startCursor, startLocation;
        Size startSize;
        int lastCount=-1;
        bool lastEvents;
        bool lastQualifying;
        bool lastBanner, lastCards;
        LayerSurface surface;
        bool presenting, layerFailed;
        public string LayerError { get; private set; }
        public Overlay(TowerApp app) {
            this.app=app; FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false; TopMost=true;
            StartPosition=FormStartPosition.Manual; AutoScaleMode=AutoScaleMode.None;
            BackColor=Palette.Bg; DoubleBuffered=false;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { CreateParams p=base.CreateParams; p.ExStyle|=Native.WS_EX_TOOLWINDOW|Native.WS_EX_NOACTIVATE|Native.WS_EX_LAYERED; return p; }
        }
        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e); int mods=Native.MOD_ALT|Native.MOD_CONTROL|Native.MOD_NOREPEAT;
            Native.RegisterHotKey(Handle,1,mods,(int)Keys.O); Native.RegisterHotKey(Handle,2,mods,(int)Keys.S);
            Native.RegisterHotKey(Handle,3,mods,(int)Keys.L); SetLock();
            Native.RegisterHotKey(Handle,4,mods,(int)Keys.V);
        }
        protected override void OnHandleDestroyed(EventArgs e) {
            Native.UnregisterHotKey(Handle,1); Native.UnregisterHotKey(Handle,2); Native.UnregisterHotKey(Handle,3);
            Native.UnregisterHotKey(Handle,4);
            if(surface!=null) { surface.Dispose(); surface=null; }
            base.OnHandleDestroyed(e);
        }
        protected override void WndProc(ref Message m) {
            if(m.Msg==Native.WM_HOTKEY) {
                int id=m.WParam.ToInt32();
                if(id==1) app.ToggleOverlay(); else if(id==2) app.ShowSettings(); else if(id==3) app.ToggleLock();
                else if(id==4) { CompactTower.Cycle(); Invalidate(); }
                return;
            }
            base.WndProc(ref m);
        }
        public void SetLock() {
            if(!IsHandleCreated) return;
            int style=Native.GetWindowLong(Handle,Native.GWL_EXSTYLE);
            style|=Native.WS_EX_LAYERED;
            if(app.Config.Locked) style|=Native.WS_EX_TRANSPARENT; else style&=~Native.WS_EX_TRANSPARENT;
            Native.SetWindowLong(Handle,Native.GWL_EXSTYLE,style);
            if(layerFailed) Native.SetLayeredWindowAttributes(Handle,0,LayerSurface.Alpha(app.Config.Opacity),2);
        }
        public void UpdateView(RaceView v,bool force) {
            view=v; int count=Math.Max(1,CompactTower.Order(v).Count);
            bool banner=CompactTower.PresentedBanner(v,app.Config)!="";
            if(force || count!=lastCount || lastEvents!=app.Config.ShowEvents || lastQualifying!=v.Qualifying ||
                lastBanner!=banner || lastCards!=app.Config.ShowQualCards) {
                int h=CompactTower.ViewHeight(count,app.Config,v), width=CompactTower.WindowWidth(app.Config,v.Qualifying);
                lastCount=count; lastEvents=app.Config.ShowEvents; lastQualifying=v.Qualifying;
                lastBanner=banner; lastCards=app.Config.ShowQualCards;
                Point screenPoint=app.Config.X!=-100000 && app.Config.Y!=-100000
                    ? new Point(app.Config.X,app.Config.Y)
                    : new Point(Left+Math.Max(1,Width)/2,Top+Math.Max(1,Height)/2);
                Screen screen=Screen.FromPoint(screenPoint);
                Rectangle area=screen.WorkingArea;
                if(app.Config.X==-100000 || app.Config.Y==-100000) area=Screen.PrimaryScreen.WorkingArea;
                actualScale=Math.Min(app.Config.Scale/100f,Math.Min((area.Height-24)/(float)h,(area.Width-24)/(float)width));
                actualScale=Math.Max(.25f,actualScale);
                Size=new Size((int)Math.Ceiling(width*actualScale),(int)Math.Ceiling(h*actualScale));
                if(app.Config.X==-100000 || app.Config.Y==-100000) Location=new Point(area.Right-Width-18,area.Top+Math.Min(45,Math.Max(8,(area.Height-Height)/2)));
                else {
                    Point p=new Point(app.Config.X,app.Config.Y);
                    if(!ScreenExtensions.AllScreensAccessible(p)) p=new Point(area.Right-Width-18,area.Top+20);
                    Location=Clamp(p,Width,Height);
                }
                SetLock();
            }
            if(IsHandleCreated && Visible && !layerFailed) Present(); else Invalidate();
        }
        static Point Clamp(Point p,int w,int h) {
            Rectangle a=Screen.FromPoint(p).WorkingArea;
            return new Point(Math.Max(a.Left,Math.Min(a.Right-w,p.X)),Math.Max(a.Top,Math.Min(a.Bottom-h,p.Y)));
        }
        public void KeepOnTop() { if(IsHandleCreated && Visible) Native.SetWindowPos(Handle,Native.TOPMOST,0,0,0,0,Native.SWP_NOMOVE|Native.SWP_NOSIZE|Native.SWP_NOACTIVATE); }
        void Present() {
            if(presenting || layerFailed || !IsHandleCreated || Width<=0 || Height<=0) return;
            presenting=true;
            try {
                if(surface==null || surface.Width!=Width || surface.Height!=Height) {
                    if(surface!=null) { surface.Dispose(); surface=null; }
                    surface=new LayerSurface(Width,Height);
                }
                using(Graphics g=surface.BeginDrawing()) {
                    CompactTower.Draw(g,view,app.Config,actualScale,!app.Config.Locked);
                    g.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
                }
                surface.Present(Handle,LayerSurface.WindowAlpha(app.Config));
            } catch(Exception ex) {
                // Keep the original whole-window opacity available if the
                // desktop cannot present a per-pixel layered window.
                layerFailed=true; LayerError=ex.Message;
                if(surface!=null) { surface.Dispose(); surface=null; }
                SetLock(); Invalidate();
            } finally { presenting=false; }
        }
        protected override void OnPaintBackground(PaintEventArgs e) {
            if(layerFailed) base.OnPaintBackground(e);
        }
        protected override void OnPaint(PaintEventArgs e) {
            if(!layerFailed) { Present(); return; }
            bool background=app.Config.BackgroundOnly;
            try {
                app.Config.BackgroundOnly=false;
                CompactTower.Draw(e.Graphics,view,app.Config,actualScale,!app.Config.Locked);
            } finally { app.Config.BackgroundOnly=background; }
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            if(app.Config.Locked || e.Button!=MouseButtons.Left) return;
            resizing=e.X>Width-20 && e.Y>Height-20; dragging=!resizing; Capture=true;
            startCursor=Cursor.Position; startLocation=Location; startSize=Size; dragScale=actualScale;
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            if(!dragging && !resizing) { Cursor=(!app.Config.Locked && e.X>Width-20 && e.Y>Height-20)?Cursors.SizeNWSE:Cursors.Default; return; }
            Point p=Cursor.Position; int dx=p.X-startCursor.X, dy=p.Y-startCursor.Y;
            if(dragging) Location=Clamp(new Point(startLocation.X+dx,startLocation.Y+dy),Width,Height);
            else if(resizing) {
                float ratio=1f+Math.Max(dx/(float)Math.Max(1,startSize.Width),dy/(float)Math.Max(1,startSize.Height));
                app.Config.Scale=Math.Max(50,Math.Min(180,(int)Math.Round(dragScale*ratio*100)));
                UpdateView(view,true);
            }
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            if(dragging || resizing) { dragging=false; resizing=false; Capture=false; app.Config.X=Left; app.Config.Y=Top; app.Config.Save(); app.RefreshSettings(); }
        }
    }
    public static class ScreenExtensions {
        public static bool AllScreensAccessible(this Screen unused,Point p) { return AllScreensAccessible(p); }
        public static bool AllScreensAccessible(Point p) {
            foreach(Screen s in Screen.AllScreens) if(s.WorkingArea.Contains(p)) return true;
            return false;
        }
    }

    public sealed class TowerApp : ApplicationContext {
        public readonly Settings Config;
        readonly Telemetry telemetry=new Telemetry();
        readonly Overlay overlay;
        readonly SettingsForm settings;
        readonly NotifyIcon tray;
        readonly Timer timer;
        bool shown=true, exiting, received;
        int ticks;
        public string Status { get; private set; }
        public Point OverlayPosition { get { return overlay.Location; } }
        public TowerApp() {
            string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"ApexTiming-Community.ini");
            Config=Settings.Load(path);
            overlay=new Overlay(this); settings=new SettingsForm(this);
            ContextMenuStrip menu=new ContextMenuStrip();
            menu.Items.Add("Settings",null,delegate { ShowSettings(); });
            menu.Items.Add("Show / hide overlay",null,delegate { ToggleOverlay(); });
            menu.Items.Add("Toggle click-through",null,delegate { ToggleLock(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit",null,delegate { ExitApp(); });
            tray=new NotifyIcon(); tray.Text="Apex Timing Tower"; tray.Icon=SystemIcons.Application; tray.ContextMenuStrip=menu;
            tray.DoubleClick+=delegate { ShowSettings(); }; tray.Visible=true;
            telemetry.Start(Config.Port);
            overlay.UpdateView(Demo.View(),true); overlay.Show(); settings.RefreshValues();
            settings.Show();
            timer=new Timer(); timer.Interval=50; timer.Tick+=delegate { Tick(); }; timer.Start();
        }
        void Tick() {
            ticks++; RaceView v=telemetry.Snapshot();
            if(v.HasSession) received=true;
            bool fresh=v.LastPacket>0 && DateTime.UtcNow.Ticks-v.LastPacket<TimeSpan.FromSeconds(5).Ticks;
            string status;
            if(!String.IsNullOrEmpty(overlay.LayerError)) status="Background transparency unavailable. Whole-window opacity is active.";
            else if(!telemetry.Listening) status="Could not open UDP: "+telemetry.Error;
            else if(v.HasSession && fresh) status="Live  •  UDP "+v.Format+"  •  "+v.Cars.Length+" cars";
            else if(received) status="Waiting for UDP  •  last session retained";
            else status="Listening on UDP "+Config.Port;
            if(Status!=status) { Status=status; settings.SetStatus(status,telemetry.Listening && fresh); }
            RaceView display=v.HasSession || received ? v : Config.Preview ? Demo.View() : new RaceView{LastPacket=0};
            if(shown) overlay.UpdateView(display,false);
            if(ticks%40==0) overlay.KeepOnTop();
        }
        public void Apply(bool reposition) {
            Config.Save();
            RaceView v=telemetry.Snapshot();
            overlay.UpdateView(v.HasSession || received?v:Config.Preview?Demo.View():new RaceView(),true);
            if(reposition) overlay.KeepOnTop();
        }
        public string ChangePort(int port) {
            if(port==Config.Port && telemetry.Listening) return "";
            int old=Config.Port;
            if(telemetry.Start(port)) { Config.Port=port; Config.Save(); return ""; }
            string error=telemetry.Error; telemetry.Start(old);
            return "Could not open port. "+error;
        }
        public void ResetPosition() { Config.X=-100000; Config.Y=-100000; Apply(true); }
        public void MovePosition(int x,int y) {
            Config.X=x; Config.Y=y; Apply(true);
            Config.X=overlay.Left; Config.Y=overlay.Top; Config.Save();
        }
        public void ToggleLock() { Config.Locked=!Config.Locked; overlay.SetLock(); Apply(false); RefreshSettings(); }
        public void ToggleLockFromSettings() { overlay.SetLock(); Apply(false); }
        public void ToggleOverlay() {
            shown=!shown; if(shown) { overlay.Show(); overlay.KeepOnTop(); } else overlay.Hide();
        }
        public void ShowSettings() { settings.RefreshValues(); if(!settings.Visible) settings.Show(); settings.WindowState=FormWindowState.Normal; settings.Activate(); }
        public void HideSettings() { settings.Hide(); overlay.KeepOnTop(); }
        public void RefreshSettings() { settings.RefreshValues(); }
        public void ExitApp() {
            if(exiting) return; exiting=true; timer.Stop(); telemetry.Stop(); Config.Save();
            tray.Visible=false; tray.Dispose(); settings.AllowClose=true; settings.Close(); overlay.Close(); ExitThread();
        }
    }

    static class Program {
        [STAThread] static void Main(string[] args) {
            if(args.Length>0 && args[0]=="--selftest") { Environment.ExitCode=Tests.Run(); return; }
            if(args.Length>1 && args[0]=="--render") { Tests.Render(args[1]); return; }
            if(args.Length>1 && args[0]=="--render-broadcast") { Tests.RenderBroadcast(args[1]); return; }
            if(args.Length>1 && args[0]=="--render-opacity") { Tests.RenderOpacity(args[1]); return; }
            if(args.Length>1 && args[0]=="--icon") { Tests.IconFile(args[1]); return; }
            try { Native.SetProcessDPIAware(); } catch(EntryPointNotFoundException) {}
            bool owns;
            using(System.Threading.Mutex mutex=new System.Threading.Mutex(true,"Local\\ApexTimingTower",out owns)) {
                if(!owns) { MessageBox.Show("Timing Tower is already running. Double-click its system tray icon to open settings.","Apex Timing"); return; }
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TowerApp());
            }
        }
    }
}
