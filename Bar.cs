using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Accessibility;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Automation;

namespace Chronos
{
    internal static class Bar
    {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindow(string cls,string caption);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string caption);
        [DllImport("user32.dll")] internal static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
        [DllImport("user32.dll")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll")] internal static extern bool ClientToScreen(IntPtr hwnd,ref Point point);
        [DllImport("user32.dll")] internal static extern bool GetClientRect(IntPtr hwnd,out Native.Rect r);
        public static IntPtr Handle { get {return FindWindow("Shell_TrayWnd",null);} }
        public static Rectangle Bounds(IntPtr window)
        {
            Native.Rect r;
            if(window==IntPtr.Zero || !Native.GetWindowRect(window,out r))return Rectangle.Empty;
            return Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
        }
        public static Rectangle ClientArea(IntPtr window)
        {
            Native.Rect r;
            Point from=Point.Empty;
            if(window==IntPtr.Zero|| !GetClientRect(window,out r)|| !ClientToScreen(window,ref from)) return Rectangle.Empty;
            return new Rectangle(from.X,from.Y,r.Right-r.Left,r.Bottom-r.Top);
        }
        static IntPtr Child(IntPtr h,string name)
        {
            return h==IntPtr.Zero?IntPtr.Zero:FindWindowEx(h,IntPtr.Zero,name,null);
        }

        static DateTime nextCheck;
        static IntPtr prevList;
        static Rectangle buttons,prevStrip;
        static readonly object gate=new object();
        static bool measuring;
        static IntPtr measuredShell;
        static Rectangle measuredArea;
        static Rectangle[] occupied=new Rectangle[0];
        static DateTime nextScan;
        static readonly int processId=System.Diagnostics.Process.GetCurrentProcess().Id;

        // Windows 11 can expose Start, pinned apps and notification buttons through
        // XAML only. Read their geometry off the UI thread, in one cached request.
        internal static Rectangle[] ReadControls(IntPtr shell,Rectangle area)
        {
            var boxes=new List<Rectangle>();
            var root=AutomationElement.FromHandle(shell);
            if(root==null)return boxes.ToArray();
            var cache=new CacheRequest{AutomationElementMode=AutomationElementMode.None,TreeScope=TreeScope.Element};
            cache.Add(AutomationElement.BoundingRectangleProperty);
            cache.Add(AutomationElement.ProcessIdProperty);
            cache.Add(AutomationElement.ControlTypeProperty);
            cache.Add(AutomationElement.ClassNameProperty);
            cache.Add(AutomationElement.IsOffscreenProperty);
            using(cache.Activate())
            {
                var elements=root.FindAll(TreeScope.Descendants,Automation.ControlViewCondition);
                foreach(AutomationElement e in elements)
                {
                    var c=e.Cached;
                    if(c.ProcessId==processId||c.IsOffscreen)continue;
                    var r=c.BoundingRectangle;
                    if(r.IsEmpty||r.Width<3||r.Height<3||r.Width>area.Width*.55)continue;
                    var type=c.ControlType;
                    string cls=c.ClassName??"";
                    if(type!=ControlType.Button && type!=ControlType.ListItem && type!=ControlType.CheckBox &&
                       type!=ControlType.MenuItem && type!=ControlType.Edit && type!=ControlType.RadioButton &&
                       type!=ControlType.SplitButton && type!=ControlType.Hyperlink &&
                       !cls.Contains("TaskListButton") && !cls.Contains("SystemTray") &&
                       !cls.Contains("Widgets") && !cls.Contains("SearchBox"))continue;
                    var rect=Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),
                        (int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
                    if(rect.IntersectsWith(area))boxes.Add(rect);
                }
            }
            return boxes.ToArray();
        }
        static Rectangle[] Controls(IntPtr shell,Rectangle area,bool reset)
        {
            lock(gate)
            {
                bool same=measuredShell==shell && measuredArea==area;
                var now=DateTime.UtcNow;
                if(!measuring&&(!same||reset||now>=nextScan||nextScan-now>TimeSpan.FromSeconds(6)))
                {
                    measuring=true;
                    ThreadPool.QueueUserWorkItem(delegate{
                        Rectangle[] result=null;
                        try{result=ReadControls(shell,area);}
                        catch(Exception){ /* A provider can disappear when Explorer restarts. */ }
                        finally
                        {
                            lock(gate)
                            {
                                if(result!=null)occupied=result;
                                else if(measuredShell!=shell||measuredArea!=area)occupied=new Rectangle[0];
                                measuredShell=shell;measuredArea=area;measuring=false;
                                nextScan=DateTime.UtcNow.AddMilliseconds(occupied.Length==0?3500:1400);
                            }
                        }
                    });
                }
                return same?occupied:new Rectangle[0];
            }
        }

        // All input rectangles are physical screen coordinates. Output is relative
        // to the taskbar, even when it lives on a monitor with a negative origin.
        internal static Rectangle Fit(Rectangle area,Rectangle tray,Rectangle strip,Rectangle classic,
            Rectangle[] controls,float scale,bool seconds,int count,int labelWidth,out bool compact)
        {
            compact=false;
            if(area.Width<300||area.Height<20||area.Height>=area.Width||count<1||count>4)return Rectangle.Empty;
            int pad=Math.Max(3,(int)Math.Round(6*scale));
            int height=Math.Min(area.Height,(int)Math.Round(42*scale));
            bool haveTray=tray.IntersectsWith(area)&&tray.Left>area.Left+area.Width/2&&tray.Width>8;
            int end=haveTray?Math.Min(area.Right,tray.Left):area.Right;
            int start=area.Left;
            var blocked=new List<Rectangle>();
            if(!classic.IsEmpty&&strip.IntersectsWith(area)){
                start=Math.Max(start,classic.Right);
                end=Math.Min(end,strip.Right);
            }else{
                bool hasSystemArea=false,hasApps=false;
                foreach(var rect in controls){
                    var clipped=Rectangle.Intersect(rect,area);
                    if(clipped.Width<3||clipped.Height<3)continue;
                    if(clipped.Right>area.Right-100*scale)hasSystemArea=true;
                    if(clipped.Left<area.Left+.72*area.Width)hasApps=true;
                    blocked.Add(clipped);
                }
                if(!haveTray&&!hasSystemArea)
                    end=Math.Min(end,area.Right-Math.Min(area.Width/3,(int)Math.Ceiling(256*scale)));
                if(!hasApps)start+=Math.Min(area.Width/3,(int)Math.Round(240*scale));
                blocked.Sort((a,b)=>a.Left.CompareTo(b.Left));
            }
            if(end<=start)return Rectangle.Empty;
            var gaps=new List<Rectangle>();
            int x=start;
            foreach(var b in blocked){
                if(b.Left>=end)break;
                if(b.Left>x)gaps.Add(new Rectangle(x,0,b.Left-x,1));
                x=Math.Max(x,b.Right);
            }
            if(x<end)gaps.Add(new Rectangle(x,0,end-x,1));
            // First try the full city labels, then trim, then use a two-row layout.
            // A centered Start menu can leave more free space on the left.
            int normal=seconds?98:84;
            int[] sizes={Math.Max(normal,labelWidth)*count,normal*count,
                (seconds?119:96)*((count+1)/2),(seconds?76:65)*count};
            for(int mode=0;mode<sizes.Length;mode++){
                if(mode==2&&count==1)continue;
                int width=(int)Math.Round(sizes[mode]*scale);
                for(int i=gaps.Count-1;i>=0;i--){
                    var gap=gaps[i];
                    if(gap.Width<width+2*pad)continue;
                    compact=mode==2;
                    return new Rectangle(gap.Right-area.Left-pad-width,(area.Height-height)/2,width,height);
                }
            }
            return Rectangle.Empty;
        }
        public static Rectangle Slot(IntPtr shell,bool seconds,bool reset,int count,int labelWidth,out bool compact,out bool overlay)
        {
            compact=false;overlay=false;
            Rectangle area=ClientArea(shell);
            if(area.Width<300||area.Height<20||area.Height>=area.Width)return Rectangle.Empty;
            Rectangle tray=Bounds(Child(shell,"TrayNotifyWnd"));
            IntPtr taskList=Child(Child(Child(shell,"ReBarWindow32"),"MSTaskSwWClass"),"MSTaskListWClass");
            Rectangle strip=Bounds(taskList);
            float scale=Math.Min(Math.Max(GetDpiForWindow(shell),96u)/96f,area.Height/36f);
            var classic=Rectangle.Empty;
            if(strip.IntersectsWith(area))
            {
                var now=DateTime.UtcNow;
                if(reset||prevList!=taskList||prevStrip!=strip||now>=nextCheck||nextCheck-now>TimeSpan.FromSeconds(15))
                {
                    buttons=Buttons(taskList);
                    prevList=taskList;prevStrip=strip;
                    nextCheck=now.AddMilliseconds(buttons.IsEmpty?5000:1450);
                }
                if(!buttons.IsEmpty&&buttons.Width<strip.Width-4&&tray.IntersectsWith(area)&&tray.Width>8&&
                    tray.Left>area.Left+area.Width/2)classic=buttons;
            }
            bool xaml=Child(shell,"Windows.UI.Composition.DesktopWindowContentBridge")!=IntPtr.Zero||
                Child(shell,"Microsoft.UI.Content.DesktopChildSiteBridge")!=IntPtr.Zero;
            Rectangle slot=Rectangle.Empty;
            if(!classic.IsEmpty)
                slot=Fit(area,tray,strip,classic,new Rectangle[0],scale,seconds,count,labelWidth,out compact);
            if(!slot.IsEmpty&&!xaml)return slot;
            if(!classic.IsEmpty&&!xaml&&classic.Left<area.Left+area.Width/4)return Rectangle.Empty;
            overlay=true;
            var controls=Controls(shell,area,reset);
            if(!classic.IsEmpty){
                if(controls.Length==0)return slot;
                var all=new List<Rectangle>(controls){classic};
                if(strip.Left>area.Left&&strip.Left<area.Left+area.Width/4)
                    all.Add(new Rectangle(area.Left,area.Top,strip.Left-area.Left,area.Height));
                controls=all.ToArray();
            }
            return Fit(area,tray,strip,Rectangle.Empty,controls,scale,seconds,count,labelWidth,out compact);
        }

        [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]static extern IntPtr GetShellWindow();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int max);
        internal static bool Exposed(IntPtr host,Rectangle target)
        {
            if(!Native.IsWindowVisible(host))return false;
            var screen=System.Windows.Forms.Screen.FromHandle(host).Bounds;
            if(!screen.Contains(target))return false;
            var fg=GetForegroundWindow();
            if(fg==IntPtr.Zero||fg==host||fg==GetShellWindow())return true;
            if(!Bounds(fg).Contains(screen))return true;
            var cls=new System.Text.StringBuilder(100);GetClassName(fg,cls,100);
            return cls.ToString()=="WorkerW"||cls.ToString()=="Progman";
        }
        [DllImport("oleacc.dll")]
        static extern int AccessibleObjectFromWindow(IntPtr window,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)] out IAccessible result);
        [DllImport("oleacc.dll")]
        static extern int AccessibleChildren(IAccessible parent,int start,int count,
            [Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] object[] children,out int obtained);

        // Only look up bounds, never the window titles or contents of applications.
        internal static Rectangle Buttons(IntPtr taskList)
        {
            if(taskList==IntPtr.Zero)return Rectangle.Empty;
            Guid iid=typeof(IAccessible).GUID;
            IAccessible root=null;
            try
            {
                if(AccessibleObjectFromWindow(taskList,0xfffffffc,ref iid,out root)!=0 || root==null)return Rectangle.Empty;
                var span=Rectangle.Empty;
                IncludeButtons(root,Bar.Bounds(taskList),ref span,0);
                return span;
            }
            catch(COMException) { return Rectangle.Empty; }
            catch(UnauthorizedAccessException) { return Rectangle.Empty; }
            catch(InvalidCastException) { return Rectangle.Empty; }
            catch(ArgumentException) { return Rectangle.Empty; }
            catch(InvalidOperationException) { return Rectangle.Empty; }
            catch(NotImplementedException) { return Rectangle.Empty; }
            finally { if(root!=null&&Marshal.IsComObject(root))Marshal.ReleaseComObject(root); }
        }
        static void IncludeButtons(IAccessible node,Rectangle strip,ref Rectangle span,int depth)
        {
            int n=Math.Min(256,node.accChildCount);
            if(n<=0||depth>3)return;
            object[] items=new object[n]; int taken;
            if(AccessibleChildren(node,0,n,items,out taken)<0)return;
            for(int i=0;i<taken;i++)
            {
                IAccessible entry=items[i] as IAccessible;
                try
                {
                    if(entry==null&&!(items[i] is int))continue;
                    int x,y,w,h;
                    (entry??node).accLocation(out x,out y,out w,out h,entry!=null?0:(int)items[i]);
                    var box=Rectangle.Intersect(strip,new Rectangle(x,y,w,h));
#if GEOMETRY
                    Console.WriteLine("level={0} item={1} bounds={2}",depth,i,box);
#endif
                    if(entry!=null && box.Width>=strip.Width-4) IncludeButtons(entry,strip,ref span,depth+1);
                    else if(box.Width>1&&box.Height>1)span=span.IsEmpty?box:Rectangle.Union(span,box);
                }
                finally { if(entry!=null&&Marshal.IsComObject(entry))Marshal.ReleaseComObject(entry); }
            }
        }
    }
}
