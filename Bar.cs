using System;
using System.Drawing;
using System.Runtime.InteropServices;
using Accessibility;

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
        // All coordinates returned to our child window are taskbar client coordinates.
        public static Rectangle Slot(IntPtr shell,bool seconds,bool reset,int count,out bool compact)
        {
            compact=false;
            Rectangle area=ClientArea(shell);
            if(area.Width<300||area.Height<20||area.Height>=area.Width) return Rectangle.Empty;
            IntPtr notify=Child(shell,"TrayNotifyWnd");
            Rectangle tray=Bounds(notify);
            if(tray.IsEmpty||tray.Left<area.Left+area.Width/2||tray.Right>area.Right+2)return Rectangle.Empty;
            IntPtr taskList=Child(Child(Child(shell,"ReBarWindow32"),"MSTaskSwWClass"),"MSTaskListWClass");
            Rectangle strip=Bounds(taskList);
            int end=tray.Left;
            float scale=Math.Min(Math.Max(GetDpiForWindow(shell),96u)/96f,area.Height/36f);
            int start=area.Left+area.Width*4/5;
            if(!strip.IsEmpty)
            {
                end=Math.Min(end,strip.Right);
                DateTime now=DateTime.UtcNow;
                if(reset||prevList!=taskList||prevStrip!=strip||now>=nextCheck||nextCheck-now>TimeSpan.FromSeconds(16))
                {
                    buttons=Buttons(taskList);
                    prevList=taskList;prevStrip=strip;
                    nextCheck=now.AddMilliseconds(buttons.IsEmpty||end-buttons.Right<480*scale?1100:12000);
                }
                if(!buttons.IsEmpty)start=Math.Max(strip.Left,buttons.Right);
                else return Rectangle.Empty;
            }
            int height=Math.Min(area.Height,(int)Math.Round(42*scale));
            int pad=(int)Math.Round(7*scale);
            int width=(int)Math.Round((seconds?98:84)*count*scale);
            if(end-start<width+2*pad)
            {
                compact=true;
                width=(int)Math.Round((seconds?119:96)*((count+1)/2)*scale);
            }
            if(end-start<width+2*pad)return Rectangle.Empty;
            return new Rectangle(end-area.Left-pad-width,(area.Height-height)/2,width,height);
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


