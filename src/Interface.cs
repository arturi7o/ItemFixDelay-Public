using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ItemDelayFix {
    internal static class Shape {
        internal static GraphicsPath Rounded(Rectangle r,int radius) {
            var p=new GraphicsPath();int d=radius*2;
            p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
            p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
    }
    internal static class AnimationColor {
        internal static Color Mix(Color a,Color b,float t) { return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t)); }
    }
    internal sealed class BlueButton:Control {
        bool hover,pressed;
        bool selected; float hoverAmount; readonly Timer animation=new Timer();
        internal bool Selected {get{return selected;}set{if(selected==value)return;selected=value;Invalidate();}}
        internal BlueButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;BackColor=Color.FromArgb(22,24,29);AccessibleRole=AccessibleRole.PushButton;animation.Interval=16;animation.Tick+=delegate {float target=hover?1f:0f;hoverAmount+=(target-hoverAmount)*0.25f;if(Math.Abs(target-hoverAmount)<0.01f){hoverAmount=target;animation.Stop();}Invalidate();};}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Color baseColor=Selected?Color.FromArgb(59,119,237):Color.FromArgb(43,63,107);
            Color color=!Enabled?Color.FromArgb(48,58,77):pressed?Color.FromArgb(48,99,210):AnimationColor.Mix(baseColor,Color.FromArgb(85,143,249),hoverAmount);
            using(var path=Shape.Rounded(new Rectangle(0,0,Width-1,Height-1),10))using(var brush=new SolidBrush(color))using(var border=new Pen(Selected?Color.FromArgb(91,157,255):Color.FromArgb(65,84,124))){e.Graphics.FillPath(brush,path);e.Graphics.DrawPath(border,path);}
            TextRenderer.DrawText(e.Graphics,Text,Font,ClientRectangle,Color.White,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(5,5,Width-11,Height-11),Color.White,color);
        }
        protected override void OnMouseEnter(EventArgs e){hover=true;animation.Start();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;animation.Start();Invalidate();base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){Focus();pressed=true;Invalidate();}base.OnMouseDown(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space||e.KeyCode==Keys.Enter){OnClick(EventArgs.Empty);e.Handled=true;}base.OnKeyDown(e);}
    }
    internal sealed class AutoToggle:Control {
        bool value; float checkAmount; readonly Timer animation=new Timer();
        internal event EventHandler CheckedChanged;
        internal bool Checked {get{return value;}set{if(this.value==value)return;this.value=value;animation.Start();Invalidate();if(CheckedChanged!=null)CheckedChanged(this,EventArgs.Empty);}}
        internal AutoToggle(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);TabStop=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.CheckButton;animation.Interval=16;animation.Tick+=delegate {float target=Checked?1f:0f;checkAmount+=(target-checkAmount)*0.3f;if(Math.Abs(target-checkAmount)<0.01f){checkAmount=target;animation.Stop();}Invalidate();};}
        protected override void OnPaint(PaintEventArgs e){
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Shape.Rounded(new Rectangle(0,3,24,24),7))using(var brush=new SolidBrush(AnimationColor.Mix(Color.FromArgb(53,56,63),Color.FromArgb(59,119,237),checkAmount)))using(var border=new Pen(Checked?Color.FromArgb(91,157,255):Color.FromArgb(75,79,89))){e.Graphics.FillPath(brush,path);e.Graphics.DrawPath(border,path);}
            if(checkAmount>0.01f)using(var pen=new Pen(Color.FromArgb((int)(255*checkAmount),255,255,255),2.3f))e.Graphics.DrawLines(pen,new Point[]{new Point(6,15),new Point(10,19),new Point(18,10)});
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(30,0,Width-30,Height),Enabled?Color.White:Color.FromArgb(115,122,135),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding);
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(28,1,Width-30,Height-3),Color.White,BackColor);
        }
        protected override void OnEnabledChanged(EventArgs e){Invalidate();base.OnEnabledChanged(e);}
        protected override void Dispose(bool disposing){if(disposing)animation.Dispose();base.Dispose(disposing);}
        protected override void OnClick(EventArgs e){Focus();Checked=!Checked;base.OnClick(e);}
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Space){OnClick(EventArgs.Empty);e.Handled=true;}base.OnKeyDown(e);}
    }
    public sealed class MainForm:Form {


        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd,int message,IntPtr wParam,IntPtr lParam);
        readonly BlueButton apply=new BlueButton(),hide=new BlueButton();
        readonly AutoToggle automatic=new AutoToggle();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Timer timer=new Timer(),stateTimer=new Timer();
        readonly ToolTip tip=new ToolTip();
        readonly Label fixStatus=new Label(),fixDot=new Label(),gameDot=new Label(),gameStatus=new Label();
        readonly HashSet<string> applied=new HashSet<string>(),attempted=new HashSet<string>();
        readonly bool preview;
        bool busy,closing,closeHover;
        Rectangle CloseArea {get{return new Rectangle(354,4,36,34);}}

        public MainForm(bool preview=false) {
            this.preview=preview;
            AutoScaleMode=AutoScaleMode.None;
            ClientSize=new Size(398,278);
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.CenterScreen;
            BackColor=Color.FromArgb(22,24,29);
            ForeColor=Color.White;
            Text="ItemDelayFix 1.26.71 — \\dake — 1.0.13";
            Font=new Font("Segoe UI",10);
            DoubleBuffered=true;
            KeyPreview=true;

            gameDot.Text="●";
            gameDot.Bounds=new Rectangle(20,41,16,20);
            gameStatus.Text="Проверка Minecraft…";
            gameStatus.Bounds=new Rectangle(40,40,336,21);
            Controls.Add(gameDot);
            Controls.Add(gameStatus);
            Controls.Add(new Label {
                Text="Убрать задержку использования предметов",
                Bounds=new Rectangle(20,77,358,25),
                Font=new Font("Segoe UI",9),
                ForeColor=Color.FromArgb(186,194,207)
            });
            apply.Text="Apply fix";
            apply.Selected=true;
            apply.Font=new Font("Segoe UI Semibold",13);
            apply.Bounds=new Rectangle(20,107,358,48);
            apply.Click+=async delegate{await ApplyFix(false);};
            Controls.Add(apply);

            automatic.Text="Auto fix";
            automatic.Font=new Font("Segoe UI",12);
            automatic.BackColor=BackColor;
            automatic.Bounds=new Rectangle(20,164,186,30);
            automatic.CheckedChanged+=async delegate {
                timer.Enabled=automatic.Checked;
                if(automatic.Checked)await ApplyFix(true);
            };
            Controls.Add(automatic);
            tip.SetToolTip(automatic,"Применять фикс автоматически при запуске Minecraft.");

            fixDot.Text="●";
            fixDot.ForeColor=Color.Gray;
            fixDot.Bounds=new Rectangle(20,194,16,22);
            fixStatus.Text="Проверка Minecraft…";
            fixStatus.ForeColor=Color.Silver;
            fixStatus.Bounds=new Rectangle(40,193,338,24);
            Controls.Add(fixDot);
            Controls.Add(fixStatus);

            hide.Text="Hide to tray";
            hide.Font=new Font("Segoe UI",10);
            hide.Bounds=new Rectangle(282,232,100,31);
            hide.Click+=delegate{HideToTray();};
            Controls.Add(hide);

            timer.Interval=2500;
            timer.Tick+=async delegate{if(!busy)await ApplyFix(true);};
            stateTimer.Interval=2500;
            stateTimer.Tick+=delegate{UpdateGameStatus();};
            if(!preview)stateTimer.Start();
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath)??SystemIcons.Application;
            tray.Icon=Icon;
            tray.Text=Text;
            var menu=new ContextMenuStrip();
            menu.Items.Add("Show",null,delegate{RestoreWindow();});
            menu.Items.Add("Exit",null,delegate{Close();});
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=delegate{RestoreWindow();};
            using(var path=Shape.Rounded(new Rectangle(0,0,Width,Height),18))Region=new Region(path);
        }
        protected override CreateParams CreateParams { get { var parameters=base.CreateParams; parameters.ExStyle|=0x02000000; return parameters; } }
        protected override void OnShown(EventArgs e){if(!preview){tray.Visible=true;UpdateGameStatus();}base.OnShown(e);}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var path=Shape.Rounded(new Rectangle(1,1,Width-3,Height-3),17))using(var pen=new Pen(Color.FromArgb(49,54,64),2))e.Graphics.DrawPath(pen,path);
            using(var font=new Font("Segoe UI",16,FontStyle.Bold))TextRenderer.DrawText(e.Graphics,"ItemDelayFix 1.26.71",font,new Point(20,10),Color.White,TextFormatFlags.NoPadding);
            using(var separator=new Pen(Color.FromArgb(54,58,68)))e.Graphics.DrawLine(separator,16,Height-58,Width-16,Height-58);
            using(var font=new Font("Segoe UI",8))TextRenderer.DrawText(e.Graphics,"Made by \\dake · 1.0.13",font,new Point(16,Height-28),Color.FromArgb(208,208,208),TextFormatFlags.NoPadding);
            using(var pen=new Pen(closeHover?Color.FromArgb(255,125,115):Color.FromArgb(255,84,74),4)){
                pen.StartCap=pen.EndCap=LineCap.Round;e.Graphics.DrawLine(pen,365,15,377,27);e.Graphics.DrawLine(pen,377,15,365,27);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e){bool hover=CloseArea.Contains(e.Location);if(hover!=closeHover){closeHover=hover;Cursor=hover?Cursors.Hand:Cursors.Default;Invalidate(CloseArea);}base.OnMouseMove(e);}
        protected override void OnMouseLeave(EventArgs e){closeHover=false;Cursor=Cursors.Default;Invalidate(CloseArea);base.OnMouseLeave(e);}
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Left){if(CloseArea.Contains(e.Location)){Close();return;}if(e.Y<56){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}}
            base.OnMouseDown(e);
        }
        protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Escape){HideToTray();e.Handled=true;}base.OnKeyDown(e);}
        void HideToTray(){tray.Visible=true;Hide();}
        void RestoreWindow(){Show();WindowState=FormWindowState.Normal;Activate();}
        void UpdateGameStatus() {
            if(preview || closing)return;
            var processes=Process.GetProcessesByName("Minecraft.Windows");
            bool running;
            try {running=processes.Length==1;}
            finally {foreach(var process in processes)process.Dispose();}

            gameDot.ForeColor=running?Color.MediumSeaGreen:Color.Gray;
            gameStatus.Text=running?"Minecraft: запущен":"Minecraft: не запущен";
            if(busy)return;
            if(!running) {
                fixDot.ForeColor=Color.Gray;
                fixStatus.Text="Фикс не применён · запусти игру";
            } else if(fixStatus.Text=="Фикс не применён · запусти игру" || fixStatus.Text=="Проверка Minecraft…") {
                fixDot.ForeColor=Color.Gray;
                fixStatus.Text="Фикс не применён";
            }
        }
        static string CurrentProcessKey(Profile profile){
            Process[] ps=Process.GetProcessesByName(profile.ProcessName);
            try {if(ps.Length!=1)return null;return ps[0].Id+":"+ps[0].StartTime.ToUniversalTime().Ticks;}
            finally{foreach(var p in ps)p.Dispose();}
        }
        async Task ApplyFix(bool auto){
            if(busy||closing)return;
            busy=true;apply.Enabled=false;
            try {
                var profile=Profile.Load(BundledFiles.Get("original.xml",Path.Combine("profiles","original.xml")));
                string key=CurrentProcessKey(profile);
                if(key==null){if(!auto)SetStatus("Minecraft not running","Start Minecraft, then press Apply fix.");return;}
                if(applied.Contains(key)){if(!auto)SetStatus("Already applied","Restart Minecraft to remove the patch.");return;}
                if(auto && attempted.Contains(key))return;
                attempted.Add(key);SetStatus("Applying fix...","");
                bool alreadyApplied=await Task.Run(delegate {
                    var result=Engine.Scan(profile);
                    if(result.ProcessId.ToString()!=key.Split(':')[0])throw new InvalidOperationException("Minecraft restarted; try again.");
                    if(!result.CanApply)throw new InvalidOperationException("This Minecraft build does not match the profile.");
                    Engine.Apply(profile,result);
                    return result.AlreadyApplied;
                });
                applied.Add(key);
                if(alreadyApplied)SetStatus("Already applied","Patch verified in the current Minecraft process.");
                else SetStatus("Success!","Patch written and verified.");
            } catch(Exception error){
                SetStatus("Apply fix",error.Message);
                if(!auto && !closing)MessageBox.Show(this,error.Message,"ItemDelayFix 1.26.71",MessageBoxButtons.OK,MessageBoxIcon.Information);
            } finally {busy=false;if(!closing)apply.Enabled=true;}
        }
        void SetStatus(string text,string detail){if(closing)return;apply.Text=text;tip.SetToolTip(apply,detail);apply.Invalidate();if(text=="Success!" || text=="Already applied"){fixDot.ForeColor=Color.MediumSeaGreen;fixStatus.Text="Готово · фикс применён";}else if(text=="Applying fix..."){fixDot.ForeColor=Color.Goldenrod;fixStatus.Text="Применение фикса…";}else if(detail.Length>0){fixDot.ForeColor=Color.IndianRed;fixStatus.Text="Не удалось применить фикс · наведи для подробностей";tip.SetToolTip(fixStatus,detail);}}
        protected override void OnFormClosing(FormClosingEventArgs e) {
            if(busy){e.Cancel=true;return;}
            closing=true;
            timer.Stop();
            stateTimer.Stop();
            tray.Visible=false;
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing) {
            if(disposing) {
                timer.Dispose();
                stateTimer.Dispose();
                var menu=tray.ContextMenuStrip;
                tray.Dispose();
                if(menu!=null)menu.Dispose();
                tip.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
