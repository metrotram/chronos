using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Threading=System.Threading;

[assembly: AssemblyTitle("Хронос")]
[assembly: AssemblyProduct("Хронос")]
[assembly: AssemblyDescription("До четырёх часовых поясов на панели задач или рабочем столе")]
[assembly: AssemblyVersion("4.2.2.0")]

namespace Chronos
{
    internal sealed class Preferences
    {
#if UNITTEST
        static readonly string Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"testing");
#else
        static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Chronos");
#endif
        static readonly string Config=Path.Combine(Folder,"settings.txt");
        const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string RunName
        {
            get
            {
                const string old="BalticClocks.KaliningradMoscow";
                string legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BalticClocks","BalticClocks.exe");
                using(var k=Registry.CurrentUser.OpenSubKey(RunKey))
                    if(k!=null && k.GetValue("Chronos.ClockWidget")==null &&
                      String.Equals(k.GetValue(old) as string,"\""+legacy+"\" /login",StringComparison.OrdinalIgnoreCase))return old;
                return "Chronos.ClockWidget";
            }
        }
        public bool Seconds,Top,Docked=true;
        public int Size=1;
        public City[] Cities=City.Defaults();
        public Point? Position;
        public Preferences()
        {
            try
            {
                if(!File.Exists(Config))return;
                string[] s=File.ReadAllLines(Config);
                if(s.Length<5)return;
                int x,y,scale;
                if(int.TryParse(s[0],out x)&&int.TryParse(s[1],out y)) Position=new Point(x,y);
                if(int.TryParse(s[2],out scale)&&scale>=0&&scale<=2) Size=scale;
                Seconds=s[3]=="1";
                Cities=City.Read(s);
                // Migrate desktop clocks to the taskbar without losing their former position.
                if(s.Length>=7 && s[5]=="3")
                {
                    Docked=s[6]=="1";
                    Top=!Docked&&s[4]=="1";
                }
            }
            catch(IOException){} catch(UnauthorizedAccessException){}
        }
        public void Store()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                var lines=new System.Collections.Generic.List<string>{Position.HasValue?Position.Value.X.ToString():"",
                  Position.HasValue?Position.Value.Y.ToString():"",Size.ToString(),Seconds?"1":"0",Top?"1":"0","3",Docked?"1":"0"};
                lines.Add("clocks-v1");
                foreach(var city in Cities){lines.Add(city.Zone.Id);lines.Add(city.Alias);}
                File.WriteAllLines(Config,lines);
            }
            catch(IOException){} catch(UnauthorizedAccessException){}
        }
        public bool Login
        {
            get
            {
                using(var k=Registry.CurrentUser.OpenSubKey(RunKey))
                    return k!=null && k.GetValue(RunName)!=null;
            }
            set
            {
                using(var k=Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if(value) k.SetValue("Chronos.ClockWidget","\""+Application.ExecutablePath+"\" /login");
                    else k.DeleteValue(RunName,false);
                }
            }
        }
    }

    internal sealed class SignalWindow : NativeWindow, IDisposable
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int RegisterWindowMessage(string name);
        readonly int TaskbarCreated=RegisterWindowMessage("TaskbarCreated");
        public Action Update;
        public SignalWindow()
        {
            CreateHandle(new CreateParams{Caption="Chronos.Messages",Style=unchecked((int)0x80000000),ExStyle=0x80});
        }
        protected override void WndProc(ref Message msg)
        {
            if(msg.Msg==0x7E || msg.Msg==0x1A || msg.Msg==0x1E || msg.Msg==0x218 || msg.Msg==0x2E0 || msg.Msg==0x31a || msg.Msg==TaskbarCreated)
            {
                if(Update!=null) Update();
            }
            if(msg.Msg==0x10) { Application.ExitThread();return; }
            base.WndProc(ref msg);
        }
        public void Dispose() {if (Handle!=IntPtr.Zero) DestroyHandle();}
    }

    internal sealed class App : ApplicationContext
    {
        readonly Face face=new Face();
        readonly Preferences prefs=new Preferences();
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Timer timer=new Timer();
        readonly SignalWindow signal=new SignalWindow();
        readonly Icon icon;

        readonly Control dispatcher=new Control();
        readonly Threading.RegisteredWaitHandle listener;
        ClockWindow window;
        Size dimensions;
        Point position;

        long lastStamp=-1;
        int labelWidth;
        IntPtr incompatibleHost;
        bool warned;
        DateTime retryBar;
        bool inMenu,closed,layoutDirty,compact,usingDesktop;
        System.Windows.Window editor;

        string lastHint;
        static readonly float[] scales={.82f,1f,1.25f};

        public App(Threading.EventWaitHandle request)
        {
            var handle=dispatcher.Handle;
            icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Icon=icon;
            tray.Text="Хронос";
            tray.MouseUp+=delegate(object sender,MouseEventArgs e)
            {
                if(e.Button==MouseButtons.Right) RequestMenu();
                if(e.Button==MouseButtons.Left) Reveal();
            };
            tray.Visible=true;
            signal.Update=delegate {layoutDirty=true;timer.Interval=120;};
            timer.Tick+=delegate { Refresh(false); };
            listener=Threading.ThreadPool.RegisterWaitForSingleObject(request,delegate
            {
                if(!closed && dispatcher.IsHandleCreated)
                {
                    try {dispatcher.BeginInvoke((Action)Reveal);} catch(InvalidOperationException){}
                }
            },null,-1,false);

            Layout();
            Refresh(true);
            prefs.Store();
            timer.Start();
        }
        void DispatchMenu()
        {
            if(closed||inMenu)return;
            if(editor!=null){editor.Activate();return;}
            int selection;
            try
            {
                inMenu=true;
                selection=Options.Select(signal.Handle,prefs);
            }
            finally { inMenu=false; }
            Choose(selection);
        }
        void RequestMenu()
        {
            if(!closed) dispatcher.BeginInvoke((Action)DispatchMenu);
        }
        void Choose(int selection)
        {
            switch(selection)
            {
                case 1: prefs.Seconds=!prefs.Seconds;break;
                case 2: prefs.Top=!prefs.Top;break;
                case 3: prefs.Position=null;break;
                case 4:
                    try {prefs.Login=!prefs.Login;}
                    catch(Exception ex)
                    {
                        MessageBox.Show("Не удалось изменить настройку автозапуска. "+ex.Message,
                            "Хронос",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                    }
                    return;
                case 5: ExitThread();return;
                case 8:
                    var form=new ZoneEditor(prefs.Cities);
                    editor=form;
                    try
                    {
                        if(form.ShowDialog()!=true)return;
                        prefs.Cities=form.Value;
                    }
                    finally{editor=null;}
                    break;
                case 9:
                    var display=new DisplaySettings(prefs);
                    editor=display;
                    try
                    {
                        if(display.ShowDialog()!=true)return;
                        if(display.Login!=prefs.Login)
                        {
                            try{prefs.Login=display.Login;}
                            catch(Exception ex){MessageBox.Show("Не удалось изменить настройку автозапуска. "+ex.Message,"Хронос");}
                        }
                        prefs.Size=display.ScaleIndex;
                        prefs.Docked=display.Docked;
                        prefs.Top=!display.Docked&&display.Above;
                        prefs.Seconds=display.Seconds;
                    }
                    finally{editor=null;}
                    break;
                case 6: prefs.Docked=true;prefs.Top=false;break;
                case 7: prefs.Docked=false;prefs.Top=false;break;
                case 10: case 11: case 12: prefs.Size=selection-10;break;
                default: return;
            }

            prefs.Store();
            Layout();
            Refresh(true);
        }
        void Reveal()
        {
            if(closed) return;

            Layout();
            Refresh(true);
        }
        Point Clamp(Point p, Rectangle box)
        {
            return new Point(Math.Max(box.Left,Math.Min(p.X,box.Right-dimensions.Width)),
                Math.Max(box.Top,Math.Min(p.Y,box.Bottom-dimensions.Height)));
        }
        void Layout()
        {
            layoutDirty=false;
            if(prefs.Docked && !usingDesktop)return;
            var screen=prefs.Position.HasValue?Screen.FromPoint(prefs.Position.Value):Screen.PrimaryScreen;
            Rectangle area=screen.WorkingArea;
            float dpi=Native.Scale(new Point(area.Left+area.Width/2,area.Top+area.Height/2));
            int baseWidth=Face.BaseWidth(prefs.Cities,prefs.Seconds);
            float k=Math.Min(scales[prefs.Size]*dpi,Math.Min((float)area.Width/baseWidth,(float)area.Height/Face.Height));
            dimensions=new Size((int)Math.Round(baseWidth*k),(int)Math.Round(Face.Height*k));
            int gap=(int)Math.Round(24*dpi);
            position=Clamp(prefs.Position??new Point(area.Right-dimensions.Width-gap,area.Top+gap),area);
        }
        void Drag(Point p)
        {
            Rectangle area=Screen.FromPoint(Cursor.Position).WorkingArea;
            position=Clamp(p,area);
            window.Move(position);
        }
        void Drop()
        {
            prefs.Position=position;
            Layout();
            prefs.Position=position;
            prefs.Store();
            Refresh(true);
        }
        void ClearWindow()
        {
            if(window!=null)window.Dispose();
            window=null;
            lastStamp=-1;
        }
        void Hint(DateTime utc)
        {
            var hint=City.Hint(prefs.Cities,utc);
            if(lastHint!=hint){tray.Text=hint;lastHint=hint;}
        }
        void Refresh(bool reveal)
        {
            if(closed)return;
            if(inMenu || (window!=null && window.Dragging))
            {
                timer.Interval=250;
                return;
            }
            bool redraw=reveal||layoutDirty;
            if(layoutDirty) {layoutDirty=false;Layout();}
            var utc=DateTime.UtcNow;
            IntPtr host=prefs.Docked?Bar.Handle:IntPtr.Zero;
            bool small=false,overlay=false;
            if(labelWidth==0||redraw)labelWidth=Face.BarLabelWidth(prefs.Cities);
            var slot=host==IntPtr.Zero?Rectangle.Empty:Bar.Slot(host,prefs.Seconds,redraw,prefs.Cities.Length,labelWidth,out small,out overlay);
            bool docked=host!=IntPtr.Zero&&!slot.IsEmpty&&(reveal||utc>=retryBar);
            if(!docked){host=IntPtr.Zero;overlay=false;}
            else if(host==incompatibleHost)overlay=true;
            if(overlay)slot.Offset(Bar.ClientArea(host).Location);
            if(window!=null && (window.Host!=host || !Native.IsWindow(window.Handle) ||
                window.Overlay!=overlay || (docked && !overlay && Bar.GetParent(window.Handle)!=host))) ClearWindow();
            if(docked)
            {
                usingDesktop=false;warned=false;
                if(overlay&&!Bar.Exposed(host,slot))
                {
                    if(window!=null&&Native.IsWindowVisible(window.Handle))Native.ShowWindow(window.Handle,0);
                    timer.Interval=350;return;
                }
                if(position!=slot.Location||dimensions!=slot.Size||compact!=small)
                {
                    redraw=true;position=slot.Location;dimensions=slot.Size;compact=small;
                }
            }
            else if(!usingDesktop||window==null)
            {
                usingDesktop=true;
                if(prefs.Docked&&!warned){
                    warned=true;
                    tray.ShowBalloonTip(4500,"Хронос","Сейчас разместить часы на панели не удалось. «Хронос» повторит попытку автоматически.",ToolTipIcon.Info);
                }
                Layout();
                redraw=true;
            }
            if(window==null || !Native.IsWindow(window.Handle))
            {
                ClearWindow();
                try { window=new ClockWindow(host,overlay); }
                catch(System.ComponentModel.Win32Exception)
                {
                    if(!docked)throw;
                    if(!overlay)incompatibleHost=host;
                    else retryBar=utc.AddSeconds(15);
                    Hint(utc);timer.Interval=100;return;
                }
                if(!docked)
                {
                    window.Drag=Drag;
                    window.Drop=Drop;
                }
                window.OpenMenu=RequestMenu;
                reveal=redraw=true;
            }
            int period=prefs.Seconds?1000:60000;
            long stamp=utc.Ticks/TimeSpan.TicksPerMillisecond/period;
            if(redraw || stamp!=lastStamp || !Native.IsWindowVisible(window.Handle)
                || Native.IsIconic(window.Handle) || window.Pinned!=prefs.Top ||
                (docked && !overlay && Bar.GetWindow(host,5)!=window.Handle)
                || (overlay && Bar.Bounds(window.Handle)!=slot))
            {
                try
                {
                    using(var image=docked?Face.Taskbar(utc,prefs.Seconds,compact,dimensions,prefs.Cities):
                        face.Draw(utc,prefs.Seconds,dimensions.Width,dimensions.Height,prefs.Cities))
                        window.Present(image,position,prefs.Top,reveal);
                }
                catch(System.ComponentModel.Win32Exception)
                {
                    if(!docked)throw;
                    if(!overlay)incompatibleHost=host;
                    else retryBar=utc.AddSeconds(15);
                    ClearWindow();Hint(utc);timer.Interval=100;return;
                }
                lastStamp=stamp;
                Hint(utc);
            }
            long current=DateTime.UtcNow.Ticks/TimeSpan.TicksPerMillisecond;
            long left=current/period==stamp ? period-current%period+16 : 30;
            timer.Interval=(int)Math.Max(30,Math.Min(overlay?450:prefs.Docked?950:12000,left));
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing&&!closed)
            {
                closed=true;
                timer.Stop();
                listener.Unregister(null);
                tray.Visible=false;
                tray.Dispose();icon.Dispose();timer.Dispose();
                if(window!=null)window.Dispose();
                dispatcher.Dispose();signal.Dispose();face.Dispose();
            }
            base.Dispose(disposing);
        }
    }
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using(var signal=new Threading.EventWaitHandle(false,Threading.EventResetMode.AutoReset,
                @"Local\Chronos_318D45D2_ClockWidget",out first))
            {
                if(!first){signal.Set();return;}
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                try
                {
                    var wpf=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
                    using(var app=new App(signal)) Application.Run(app);
                    wpf.Shutdown();
                }
                catch(Exception ex)
                {
                    MessageBox.Show("Не удалось отобразить часы. "+ex.Message,
                        "Хронос",MessageBoxButtons.OK,MessageBoxIcon.Error);
                }
            }
        }
    }
}
