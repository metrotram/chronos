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
            c.Effect=null;c.Margin=new System.Windows.Thickness(0);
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
                Assert(City.Read(new string[7])[0].Name=="Кёниг","old preferences");
                Snap(new ZoneEditor(City.Defaults()),"editor");
                var extra=City.Defaults().Concat(new[]{new City(City.Find("Ekaterinburg Standard Time"),"Офис"),
                    new City(City.Find("Tokyo Standard Time"),"Друзья")}).ToArray();
                Snap(new ZoneEditor(extra),"maximum");
                Snap(new DisplaySettings(new Preferences{Docked=false,Top=true,Seconds=true}),"display");
                Snap(new DisplaySettings(new Preferences{Docked=true}),"taskbar");
                Snap(Options.Menu(new Preferences{Docked=false}),"menu");
                var menu=Options.Menu(new Preferences());
                menu.ContentRendered+=delegate{
                    ((System.Windows.Controls.Button)menu.Box.Children[0]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                };
                Assert(menu.ShowDialog()==true,"menu click");
                var e=new ZoneEditor(all);
                e.ContentRendered+=delegate{
                    Get<System.Collections.Generic.List<System.Windows.Controls.TextBox>>(e,"fields")[0].Text="Дом";
                    Call(e,"MoveUp",1);Call(e,"RemoveAt",2);
                    e.Accept.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                };
                Assert(e.ShowDialog()==true&&e.Value.Length==3&&e.Value[1].Name=="Дом","editing, moving and removing");
                var picker=new ZonePicker(all[0]);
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
                    Call(app,"Choose",7); Wait(200);w=Get<ClockWindow>(app,"window");
                    Assert(w.Host==IntPtr.Zero&&Native.IsWindowVisible(w.Handle),"return to desktop");
                }
                Console.WriteLine("Zones: "+City.All.Length);
                return 0;
            }catch(Exception err){Console.WriteLine(err);return 1;}
        }
    }
}
