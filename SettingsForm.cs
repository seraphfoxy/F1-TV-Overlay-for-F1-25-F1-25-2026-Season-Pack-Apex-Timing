using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ApexTiming {
    public sealed class Slider : Control {
        int value, min, max;
        public event EventHandler ValueChanged;
        public Slider(int min,int max) {
            this.min=min; this.max=max; value=min; SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);
            TabStop=true; Cursor=Cursors.Hand; Height=25;
        }
        public int Value {
            get { return value; }
            set { int n=Math.Max(min,Math.Min(max,value)); if(this.value==n) return; this.value=n; Invalidate(); if(ValueChanged!=null) ValueChanged(this,EventArgs.Empty); }
        }
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias; float x=8+(Width-16)*(value-min)/(float)(max-min), y=Height/2f;
            using(Pen bg=new Pen(Palette.Line,4)) g.DrawLine(bg,8,y,Width-8,y);
            using(Pen fg=new Pen(Palette.Red,4)) g.DrawLine(fg,8,y,x,y);
            using(Brush b=new SolidBrush(Palette.White)) g.FillEllipse(b,x-6,y-6,12,12);
            if(Focused) using(Pen p=new Pen(Palette.Muted,1)) g.DrawRectangle(p,0,0,Width-1,Height-1);
        }
        void SetFrom(int x) { Value=min+(int)Math.Round((max-min)*Math.Max(0,Math.Min(Width-16,x-8))/(double)Math.Max(1,Width-16)); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); Capture=true; SetFrom(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { if(Capture) SetFrom(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { Capture=false; }
        protected override bool IsInputKey(Keys key) { return key==Keys.Left || key==Keys.Right || base.IsInputKey(key); }
        protected override void OnKeyDown(KeyEventArgs e) { if(e.KeyCode==Keys.Left) Value--; if(e.KeyCode==Keys.Right) Value++; base.OnKeyDown(e); }
    }

    public sealed class SettingsForm : Form {
        readonly TowerApp app;
        bool updating;
        Label status, opacityText, scaleText, error;
        Slider opacity, scale;
        CheckBox interval, events, locked, preview, rotate, weather, backgroundOnly, proximity, cards, sectors;
        ComboBox names, fastest;
        NumericUpDown x, y, port;
        public bool AllowClose;
        readonly Font regular=new Font("Segoe UI",10,FontStyle.Regular);
        readonly Font small=new Font("Segoe UI",9,FontStyle.Bold);
        readonly Font titleFont=new Font("Segoe UI",18,FontStyle.Bold);
        public SettingsForm(TowerApp app) {
            this.app=app; updating=true;
            Text="Apex Timing Tower · Settings"; ClientSize=new Size(460,676);
            StartPosition=FormStartPosition.CenterScreen; FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false; MinimizeBox=false; AutoScaleMode=AutoScaleMode.None;
            BackColor=Palette.Bg; ForeColor=Palette.White; Font=regular; TopMost=true;
            status=LabelAt("",32,91,405,28,small,Palette.Muted);
            LabelAt("APPEARANCE",20,130,410,19,small,Palette.Dim);
            LabelAt("Opacity",20,154,160,22,regular,Palette.White);
            backgroundOnly=Check("Background only",186,151,160);
            opacityText=LabelAt("",350,154,90,22,small,Palette.White); opacityText.TextAlign=ContentAlignment.MiddleRight;
            opacity=SliderAt(0,100,20,179,420);
            LabelAt("Size",20,210,220,22,regular,Palette.White);
            scaleText=LabelAt("",350,210,90,22,small,Palette.White); scaleText.TextAlign=ContentAlignment.MiddleRight;
            scale=SliderAt(50,180,20,235,420);
            LabelAt("Names",20,270,65,26,regular,Palette.White);
            names=Choice(86,270,139,new string[]{"Full name","Name (surname)","3 letters"});
            LabelAt("Fastest lap",236,270,80,26,regular,Palette.White);
            fastest=Choice(317,270,123,new string[]{"Icon","Purple time","Icon + time","Hidden"});
            interval=Check("Show interval (INT)",236,328,205);
            events=Check("Show events",20,299,205);
            locked=Check("Click-through",236,299,205);
            preview=Check("Show preview when idle",20,328,215);
            rotate=Check("Rotate columns",20,357,205);
            weather=Check("Show weather",236,357,205);
            proximity=Check("Show leader estimate",20,386,205);
            cards=Check("Qualifying cards",236,386,205);
            sectors=Check("Qualifying sector bars",20,415,300);
            LabelAt("POSITION",20,451,130,19,small,Palette.Dim);
            LabelAt("X",20,476,20,28,small,Palette.Muted); x=Number(41,476,90,-32768,32767);
            LabelAt("Y",145,476,20,28,small,Palette.Muted); y=Number(166,476,90,-32768,32767);
            Button reset=ButtonAt("Reset position",284,476,156,28,false);
            reset.Click+=delegate { app.ResetPosition(); RefreshValues(); };
            LabelAt("UDP",20,517,75,22,small,Palette.Dim);
            LabelAt("Port",20,542,40,28,regular,Palette.Muted); port=Number(65,542,112,1,65535);
            Button portApply=ButtonAt("Apply port",191,542,249,28,false);
            portApply.Click+=delegate { string msg=app.ChangePort((int)port.Value); error.Text=msg; if(msg=="") error.Text="Port ready."; };
            error=LabelAt("",20,572,420,22,regular,Palette.Yellow);
            Button play=ButtonAt("Return to game",20,598,276,36,true);
            play.Click+=delegate { app.HideSettings(); };
            Button exit=ButtonAt("Exit",307,598,133,36,false);
            exit.Click+=delegate { app.ExitApp(); };
            LabelAt("Ctrl + Alt + O  overlay   ·   S  settings   ·   L  lock   ·   V  view",20,642,430,22,small,Palette.Dim);
            opacity.ValueChanged+=delegate { if(!updating) { app.Config.Opacity=opacity.Value; opacityText.Text=opacity.Value+"%"; app.Apply(false); } };
            backgroundOnly.CheckedChanged+=delegate { if(!updating) { app.Config.BackgroundOnly=backgroundOnly.Checked; app.Apply(false); } };
            scale.ValueChanged+=delegate { if(!updating) { app.Config.Scale=scale.Value; scaleText.Text=scale.Value+"%"; app.Apply(true); } };
            names.SelectedIndexChanged+=delegate { if(!updating && names.SelectedIndex>=0) { app.Config.NameMode=names.SelectedIndex; app.Apply(true); } };
            fastest.SelectedIndexChanged+=delegate { if(!updating && fastest.SelectedIndex>=0) { app.Config.FastestStyle=fastest.SelectedIndex; app.Apply(false); } };
            interval.CheckedChanged+=delegate { if(!updating) { app.Config.Interval=interval.Checked; app.Apply(false); } };
            events.CheckedChanged+=delegate { if(!updating) { app.Config.ShowEvents=events.Checked; app.Apply(true); } };
            locked.CheckedChanged+=delegate { if(!updating) { app.Config.Locked=locked.Checked; app.ToggleLockFromSettings(); } };
            preview.CheckedChanged+=delegate { if(!updating) { app.Config.Preview=preview.Checked; app.Apply(true); } };
            rotate.CheckedChanged+=delegate { if(!updating) { app.Config.AutoRotate=rotate.Checked; app.Apply(false); } };
            weather.CheckedChanged+=delegate { if(!updating) { app.Config.ShowWeather=weather.Checked; app.Apply(true); } };
            proximity.CheckedChanged+=delegate { if(!updating) { app.Config.ShowProximity=proximity.Checked; app.Apply(true); } };
            cards.CheckedChanged+=delegate { if(!updating) { app.Config.ShowQualCards=cards.Checked; app.Apply(true); } };
            sectors.CheckedChanged+=delegate { if(!updating) { app.Config.ShowSectorBars=sectors.Checked; app.Apply(false); } };
            x.ValueChanged+=PositionChanged; y.ValueChanged+=PositionChanged;
            RefreshValues(); updating=false;
        }
        void PositionChanged(object sender,EventArgs e) {
            if(!updating) app.MovePosition((int)x.Value,(int)y.Value);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e); Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
            Tower.Rect(g,Palette.Panel,0,0,Width,83); Tower.Rect(g,Palette.Red,0,0,Width,3);
            Marks.Brand(g,20,19,53,31);
            using(Brush b=new SolidBrush(Palette.White)) g.DrawString("Timing Tower",titleFont,b,88,10);
            using(Brush b=new SolidBrush(Palette.Muted)) g.DrawString("F1 25  /  2026 Season Pack",regular,b,90,46);
            Tower.Rect(g,Palette.Line,0,82,Width,1);
            Tower.Rect(g,Palette.Panel,18,89,424,32);
            using(Brush b=new SolidBrush(status.ForeColor)) g.FillEllipse(b,23,102,6,6);
        }
        Label LabelAt(string text,int left,int top,int width,int height,Font f,Color col) {
            Label l=new Label(); l.Text=text; l.Font=f; l.ForeColor=col; l.BackColor=Color.Transparent;
            l.SetBounds(left,top,width,height); l.TextAlign=ContentAlignment.MiddleLeft; Controls.Add(l); return l;
        }
        Slider SliderAt(int min,int max,int left,int top,int width) {
            Slider s=new Slider(min,max); s.BackColor=Palette.Bg; s.SetBounds(left,top,width,25); Controls.Add(s); return s;
        }
        CheckBox Check(string text,int left,int top,int width) {
            CheckBox c=new CheckBox(); c.Text=text; c.Font=regular; c.ForeColor=Palette.White; c.BackColor=Palette.Bg;
            c.FlatStyle=FlatStyle.Flat; c.SetBounds(left,top,width,26); Controls.Add(c); return c;
        }
        ComboBox Choice(int left,int top,int width,string[] items) {
            ComboBox c=new ComboBox(); c.DropDownStyle=ComboBoxStyle.DropDownList;
            c.BackColor=Palette.Panel; c.ForeColor=Palette.White; c.Font=regular;
            c.SetBounds(left,top,width,26); c.Items.AddRange(items); Controls.Add(c); return c;
        }
        NumericUpDown Number(int left,int top,int width,int min,int max) {
            NumericUpDown n=new NumericUpDown(); n.Minimum=min; n.Maximum=max; n.BackColor=Palette.Panel; n.ForeColor=Palette.White;
            n.BorderStyle=BorderStyle.FixedSingle; n.SetBounds(left,top,width,28); Controls.Add(n); return n;
        }
        Button ButtonAt(string text,int left,int top,int width,int height,bool primary) {
            Button b=new Button(); b.Text=text; b.FlatStyle=FlatStyle.Flat; b.FlatAppearance.BorderColor=primary?Palette.Red:Palette.Line;
            b.FlatAppearance.MouseOverBackColor=primary?Palette.Hex(0xD51F30):Palette.Line;
            b.BackColor=primary?Palette.Red:Palette.Panel; b.ForeColor=Palette.White; b.Font=small;
            b.SetBounds(left,top,width,height); Controls.Add(b); return b;
        }
        public void SetStatus(string text,bool live) {
            status.Text=text; status.ForeColor=live?Palette.Green:Palette.Muted; Invalidate(new Rectangle(18,89,424,32));
        }
        public void RefreshValues() {
            updating=true; Settings s=app.Config;
            opacity.Value=s.Opacity; scale.Value=s.Scale; opacityText.Text=s.Opacity+"%"; scaleText.Text=s.Scale+"%";
            backgroundOnly.Checked=s.BackgroundOnly;
            names.SelectedIndex=Math.Max(0,Math.Min(2,s.NameMode));
            fastest.SelectedIndex=Math.Max(0,Math.Min(3,s.FastestStyle));
            interval.Checked=s.Interval; events.Checked=s.ShowEvents; locked.Checked=s.Locked; preview.Checked=s.Preview;
            rotate.Checked=s.AutoRotate; weather.Checked=s.ShowWeather;
            proximity.Checked=s.ShowProximity; cards.Checked=s.ShowQualCards;
            sectors.Checked=s.ShowSectorBars;
            Point p=app.OverlayPosition;
            x.Value=Math.Max((int)x.Minimum,Math.Min((int)x.Maximum,s.X==-100000?p.X:s.X));
            y.Value=Math.Max((int)y.Minimum,Math.Min((int)y.Maximum,s.Y==-100000?p.Y:s.Y));
            port.Value=s.Port; updating=false;
        }
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(!AllowClose && e.CloseReason==CloseReason.UserClosing) { e.Cancel=true; app.HideSettings(); return; }
            base.OnFormClosing(e);
        }
    }
}
