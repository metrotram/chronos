using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.IO;
using System.Reflection;
using System.Linq;
using System.Threading;
namespace Chronos
{
    class ReleaseQA
    {
        static void Assert(bool valid,string msg){if(!valid)throw new Exception(msg);Console.WriteLine("OK "+msg);}
        static void Snap(PanelWindow f,string name)
        {
            var c=f.Card;
            Assert(c.Effect==null && System.Windows.Media.RenderOptions.GetClearTypeHint(c)==System.Windows.Media.ClearTypeHint.Enabled &&
                System.Windows.Media.TextOptions.GetTextRenderingMode(c)==System.Windows.Media.TextRenderingMode.ClearType,
                name+": ClearType on opaque content, separate shadow");
            c.Measure(new System.Windows.Size(1500,1000));c.Arrange(new System.Windows.Rect(c.DesiredSize));c.UpdateLayout();
            int w=(int)c.ActualWidth,h=(int)c.ActualHeight;
            var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(w*2,h*2,192,192,System.Windows.Media.PixelFormats.Pbgra32);
            bmp.Render(c);
            var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using(var file=File.Create("testing/"+name+".png"))encoder.Save(file);
            Console.WriteLine(name+" "+w+"x"+h);
        }
        static void Wait(int ms){for(int i=0;i<ms;i+=10){Application.DoEvents();Thread.Sleep(10);}}
        static T Get<T>(object instance,string name){return (T)instance.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(instance);}
        static void Call(object o,string method,params object[] args){o.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(o,args);}
        static void CheckMenu(Preferences prefs,string name)
        {
            var menu=Options.Menu(prefs);
            Snap(menu,name);
            var expected=new System.Collections.Generic.HashSet<string>{
                prefs.Docked?"На панели задач":"На рабочем столе"};
            if(prefs.Seconds)expected.Add("Показывать секунды");
            if(prefs.Top&&!prefs.Docked)expected.Add("Поверх всех окон");
            if(prefs.Login)expected.Add("Запускать при входе в Windows");
            foreach(System.Windows.Controls.Button b in menu.Box.Children){
                string text=System.Windows.Automation.AutomationProperties.GetName(b);
                var row=b.Content as System.Windows.Controls.DockPanel;
                bool active=expected.Remove(text);
                if((row!=null)!=active)throw new Exception("Wrong check: "+text);
                if(!active)continue;
                var icon=(System.Windows.Shapes.Path)row.Children[0];
                if(icon.Fill!=Theme.Accent||System.Windows.Controls.DockPanel.GetDock(icon)!=System.Windows.Controls.Dock.Right||
                    icon.IsHitTestVisible||icon.ActualWidth!=16||System.Windows.Automation.AutomationProperties.GetItemStatus(b)!="Выбрано")
                    throw new Exception("Incorrect check placement: "+text);
            }
            Assert(expected.Count==0,name+": checked items match preferences");
        }
        static void TaskbarScenarios()
        {
            bool small;
            var area=new Rectangle(0,1032,1920,48);
            var tray=new Rectangle(1610,1032,310,48);
            var strip=new Rectangle(158,1032,1452,48);
            var apps=new Rectangle(158,1032,810,48);
            var blank=Rectangle.Empty;
            var none=new Rectangle[0];
            var slot=Bar.Fit(area,tray,strip,apps,none,1,false,2,112,out small);
            Assert(slot.Right<tray.Left&&slot.Left>apps.Right&&!small,"classic taskbar");
            var center=new Rectangle(602,1032,910,48);
            var widgets=new Rectangle(0,1032,158,48);
            var native=new[]{center,widgets,tray};
            slot=Bar.Fit(area,blank,blank,blank,native,1,false,4,112,out small);
            Assert(!slot.IsEmpty&&slot.Left>widgets.Right&&slot.Right<center.Left,"Win11 centered buttons, no TrayNotifyWnd, left gap");
            slot=Bar.Fit(area,tray,strip,blank,none,1,false,2,112,out small);
            Assert(!slot.IsEmpty&&slot.Right<tray.Left,"missing MSAA children");
            slot=Bar.Fit(area,blank,blank,blank,none,1.25f,false,2,112,out small);
            Assert(!slot.IsEmpty&&slot.Right<=area.Width-320,"shell without accessible children");
            var full=new[]{new Rectangle(0,1032,810,48),new Rectangle(810,1032,800,48),tray};
            Assert(Bar.Fit(area,tray,blank,blank,full,1,false,2,112,out small).IsEmpty,"no overlap when full");
            var edge=new Rectangle(-1280,0,1280,60);
            slot=Bar.Fit(edge,new Rectangle(-260,0,260,60),blank,blank,new[]{new Rectangle(-1280,0,861,60)},1.25f,false,2,112,out small);
            Assert(small&&slot.Left>861&&slot.Right<1020,"compact on negative-origin screen at 125 percent");
            for(int count=1;count<=4;count++)
                foreach(var k in new[]{1f,1.25f,1.5f,2f}){
                    var bar=new Rectangle(0,0,1920,(int)(48*k));
                    var sys=new Rectangle(1520,0,400,bar.Height);
                    var row=new[]{new Rectangle(0,0,650,bar.Height),sys};
                    var s=Bar.Fit(bar,sys,blank,blank,row,k,true,count,112,out small);
                    if(s.IsEmpty||s.Left<=650||s.Right>=sys.Left||s.Bottom>bar.Height)throw new Exception("DPI matrix failed");
                }
            Assert(true,"16 combinations of DPI and city count");
            var shell=Bar.Handle;
            var bounds=Bar.ClientArea(shell);
            var results=System.Threading.Tasks.Task.Run(()=>Bar.ReadControls(shell,bounds));
            if(!results.Wait(3600))throw new Exception("Taskbar scan timed out");
            var visible=results.Result;
            var measured=Bar.Fit(bounds,Bar.Bounds(Bar.FindWindowEx(shell,IntPtr.Zero,"TrayNotifyWnd",null)),blank,blank,visible,
                Native.Scale(bounds.Location),false,2,Face.BarLabelWidth(City.Defaults()),out small);
            Console.WriteLine("Taskbar controls: "+visible.Length+", slot: "+measured);
            if(!measured.IsEmpty){
                measured.Offset(bounds.Location);
                Assert(!visible.Any(v=>v.IntersectsWith(measured)),"UIA slot avoids occupied bounds");
            }
            Console.WriteLine("Bridge: "+(Bar.FindWindowEx(shell,IntPtr.Zero,"Windows.UI.Composition.DesktopWindowContentBridge",null)!=IntPtr.Zero));
        }
        [STAThread] static int Main()
        {
            try
            {
                Directory.CreateDirectory("testing");
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var wpf=new System.Windows.Application{ShutdownMode=System.Windows.ShutdownMode.OnExplicitShutdown};
                var utc=new DateTime(2026,1,1,21,30,0,DateTimeKind.Utc);
                var all=City.Defaults().Concat(new[]{new City(City.Find("Nepal Standard Time"),"Офис в Катманду"),
                    new City(City.Find("Eastern Standard Time"),"Друзья")}).ToArray();
                Assert(all[0].Time(utc,false)=="23:30"&&all[1].Time(utc,false)=="00:30"&&all[2].Time(utc,false)=="03:15"&&all[3].Time(utc,false)=="16:30"&&all[3].Time(utc.AddMonths(6),false)=="17:30","midnight, 45-minute offset, DST");
                Assert(City.Read(new string[7])[0].Name=="Калининград"&&City.Defaults()[0].Alias==""&&City.Defaults()[1].Name=="Москва","default names without custom aliases");
                var existing=City.Read(new[]{"","","1","0","0","3","1","clocks-v1","Kaliningrad Standard Time","Дом"});
                Assert(existing.Length==1&&existing[0].Alias=="Дом","custom aliases preserved");
                TaskbarScenarios();
                Snap(new ZoneEditor(City.Defaults()),"editor");
                var extra=City.Defaults().Concat(new[]{new City(City.Find("Ekaterinburg Standard Time"),"Офис"),
                    new City(City.Find("Tokyo Standard Time"),"Друзья")}).ToArray();
                Snap(new ZoneEditor(extra),"maximum");
                Snap(new DisplaySettings(new Preferences{Docked=false,Top=true,Seconds=true}),"display");
                Snap(new DisplaySettings(new Preferences{Docked=true}),"taskbar");
                CheckMenu(new Preferences{Docked=false,Top=true,Seconds=true},"menu");
                CheckMenu(new Preferences{Docked=true,Top=false,Seconds=false},"menu-taskbar");
                var menu=Options.Menu(new Preferences());
                menu.ContentRendered+=delegate{
                    ((System.Windows.Controls.Button)menu.Box.Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                };
                Assert(menu.ShowDialog()==true,"menu click");
                var e=new ZoneEditor(all);
                e.ContentRendered+=delegate{
                    Get<System.Collections.Generic.List<System.Windows.Controls.TextBox>>(e,"fields")[0].Text="Дом";
                    var body=Get<System.Windows.Controls.StackPanel>(e,"body");
                    var r=(System.Windows.Controls.StackPanel)body.Children[0];
                    var down=(System.Windows.Controls.Button)r.Children[5];
                    if(!down.IsEnabled||r.Children[4].IsEnabled)throw new Exception("First row actions");
                    down.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    var f=Get<System.Collections.Generic.List<System.Windows.Controls.TextBox>>(e,"fields");
                    if(f[1].Text!="Дом")throw new Exception("Down arrow");
                    r=(System.Windows.Controls.StackPanel)body.Children[1];
                    ((System.Windows.Controls.Button)r.Children[4]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                    if(f[0].Text!="Дом")throw new Exception("Up arrow");
                    var drag=e.GetType().GetMethod("Destination",BindingFlags.NonPublic|BindingFlags.Instance);
                    int last=(int)drag.Invoke(e,new object[]{0,187.0});int first=(int)drag.Invoke(e,new object[]{last,-399.0});
                    if(first!=0||last!=3)throw new Exception("Drag target");
                    Call(e,"MoveRow",first,last);Call(e,"MoveRow",last,1);Call(e,"RemoveAt",2);
                    e.Accept.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                };
                Assert(e.ShowDialog()==true&&e.Value.Length==3&&e.Value[1].Name=="Дом","editing, moving and removing");
                var picker=new ZonePicker(all[0]);
                var scroll=Get<System.Windows.Controls.ScrollViewer>(picker,"scroll");
                for(System.Windows.DependencyObject node=scroll;node!=null;node=System.Windows.Media.VisualTreeHelper.GetParent(node)){
                    var element=node as System.Windows.UIElement;
                    if(element!=null&&element.Effect!=null)throw new Exception("Effect applied to zone list text");
                }
                picker.ContentRendered+=delegate{
                    System.Windows.Input.Keyboard.ClearFocus();Snap(picker,"select");
                    var input=Get<System.Windows.Controls.TextBox>(picker,"filter");input.Text="альдебаран";
                    Snap(picker,"empty");
                    if(picker.Accept.IsEnabled)throw new Exception("no match");
                    input.Text="москва";
                    Wait(120);Snap(picker,"moscow");
                    picker.Accept.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                };
                Assert(picker.ShowDialog()==true&&picker.Selected.Id=="Russian Standard Time","filter by city");
                string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"testing");
                Directory.CreateDirectory(dir);
                var prefs=new Preferences{Docked=false,Top=false,Position=new Point(50,65)};
                for(int count=1;count<=4;count++)
                {
                    var set=all.Take(count).ToArray();
                    prefs.Cities=set;prefs.Store();
                    var saved=new Preferences();
                    Assert(saved.Cities.Length==count&&saved.Cities.Last().Name==set.Last().Name&&City.Hint(set,utc).Length<=63,count+" saved");
                    using(var face=new Face())
                    foreach(bool sec in new[]{true,false})
                    {
                        using(var image=face.Draw(utc,sec,Face.BaseWidth(set,sec),Face.Height,set))image.Save("testing/desk"+count+sec+".png",ImageFormat.Png);
                        foreach(bool small in new[]{true,false})
                        {
                            int width=small?(sec?149:120)*((count+1)/2):(sec?122:105)*count;
                            using(var bmp=Face.Taskbar(utc,sec,small,new Size(width,50),set))
                            using(var bg=new Bitmap(width,50))
                            using(var g=Graphics.FromImage(bg))
                            {
                                if(bmp.GetPixel(1,1).A>1||bmp.GetPixel(1,1).A==0)throw new Exception("Taskbar fill");
                                if(!small&&count>1&&bmp.GetPixel(width/count,25).A<20)throw new Exception("Missing divider");
                                g.Clear(Color.FromArgb(30,31,34));g.DrawImageUnscaled(bmp,0,0);
                                bg.Save("testing/bar"+count+sec+small+".png",ImageFormat.Png);
                            }
                        }
                    }
                }
                using(var wake=new EventWaitHandle(false,EventResetMode.AutoReset))
                using(var app=new App(wake))
                {
                    Wait(150);
                    var w=Get<ClockWindow>(app,"window");
                    Assert(Native.IsWindowVisible(w.Handle)&&Bar.Bounds(w.Handle).Width>300,"4 desktop clocks");
                    Call(app,"Choose",1); Wait(100);Call(app,"Choose",6);Wait(350);
                    w=Get<ClockWindow>(app,"window");
                    Assert(w.Host==Bar.Handle && Native.IsWindowVisible(w.Handle),"4 taskbar clocks");
                    app.GetType().GetField("incompatibleHost",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(app,Bar.Handle);
                    Call(app,"Refresh",true);Wait(180);w=Get<ClockWindow>(app,"window");
                    Assert(w.Overlay&&Bar.ClientArea(Bar.Handle).Contains(Bar.Bounds(w.Handle))&&Native.IsWindowVisible(w.Handle),"transparent fallback on the real taskbar");
                    Call(app,"Choose",7); Wait(200);w=Get<ClockWindow>(app,"window");
                    Assert(w.Host==IntPtr.Zero&&Native.IsWindowVisible(w.Handle),"return to desktop");
                }
                Console.WriteLine("Zones: "+City.All.Length);
                return 0;
            }catch(Exception err){Console.WriteLine(err);return 1;}
        }
    }
}
