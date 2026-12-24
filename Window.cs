using System;
using System.ComponentModel;
using System.Drawing;

using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Chronos
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential, Pack=1)]
        public struct Blend {public byte Operation, Flags, Alpha, Format;}
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect {public int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hwnd,int slot);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd,int command);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);

        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd,IntPtr insert,int x,int y,int w,int h,uint flags);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Point pt,uint flags);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc,IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("user32.dll",SetLastError=true,EntryPoint="UpdateLayeredWindow")] public static extern bool UpdateLayer(IntPtr hwnd,IntPtr dest,IntPtr to,ref Size size,IntPtr src,ref Point from,uint key,ref Blend blend,uint flags);

        public static float Scale(Point pt)
        {
            uint x,y;
            if(GetDpiForMonitor(MonitorFromPoint(pt,2),0,out x,out y)==0 && x>0) return x/96f;
            return 1f;
        }
    }

    // Keep a single nonactivating tool window. Its z-order changes only at the user's request.
    internal sealed class ClockWindow : NativeWindow, IDisposable
    {
        public Action<Point> Drag;
        public Action Drop, OpenMenu;
        public bool Dragging {get; private set;}
        Point origin;
        public readonly IntPtr Host;
        public readonly bool Overlay;
        public ClockWindow(IntPtr host,bool overlay=false)
        {
            Host=host;Overlay=overlay;
            bool child=host!=IntPtr.Zero&&!overlay;
            var cp=new CreateParams();
            cp.Caption="Хронос";
            cp.Parent=child?host:IntPtr.Zero;
            cp.Style=!child?unchecked((int)0x80000000):0x44000000;
            cp.ExStyle=0x80000|0x08000000|(!child?0x80:0);
            cp.Width=1;cp.Height=1;
            CreateHandle(cp);
        }
        public bool Pinned
        {
            get {return Host==IntPtr.Zero&&(Native.GetWindowLong(Handle,-20)&8)!=0;}
        }
        public void Move(Point location)
        {
            Native.SetWindowPos(Handle,IntPtr.Zero,location.X,location.Y,0,0,0x15);
        }
        public void Present(Bitmap image, Point to, bool top, bool reveal)
        {
            if(Native.IsIconic(Handle)) Native.ShowWindow(Handle,4);
            Size size=image.Size;
            Point from=Point.Empty;
            IntPtr dc=Native.CreateCompatibleDC(IntPtr.Zero);
            IntPtr bm=IntPtr.Zero,previous=IntPtr.Zero;
            try
            {
                bm=image.GetHbitmap(Color.FromArgb(0));
                previous=Native.SelectObject(dc,bm);
                var blending=new Native.Blend{Alpha=255,Format=1};
                if(!Native.UpdateLayer(Handle,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref from,0,ref blending,2))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
            }
            finally
            {
                if(previous!=IntPtr.Zero) Native.SelectObject(dc,previous);
                if(bm!=IntPtr.Zero) Native.DeleteObject(bm);
                Native.DeleteDC(dc);
            }
            if(Overlay)
            {
                if(!Native.SetWindowPos(Handle,new IntPtr(-1),to.X,to.Y,size.Width,size.Height,0x50))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return;
            }
            if(Host!=IntPtr.Zero)
            {
                // HWND_TOP within the taskbar only. Never assign desktop topmost style here.
                if(!Native.SetWindowPos(Handle,IntPtr.Zero,to.X,to.Y,size.Width,size.Height,0x50))
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                return;
            }
            bool previousTop=Pinned;
            IntPtr order=top?new IntPtr(-1):previousTop?new IntPtr(-2):IntPtr.Zero;
            uint flags=0x50; // SWP_SHOWWINDOW | SWP_NOACTIVATE
            if(!reveal && top==previousTop) flags|=4; // preserve z-order on time updates
            Native.SetWindowPos(Handle,order,to.X,to.Y,size.Width,size.Height,flags);
        }
        protected override void WndProc(ref Message msg)
        {
            switch(msg.Msg)
            {
                case 0x21: msg.Result=new IntPtr(3);return; // MA_NOACTIVATE
                case 0x201: // left down
                    if(Host!=IntPtr.Zero)return;
                    Native.Rect rect;
                    Native.GetWindowRect(Handle,out rect);
                    var p=Cursor.Position;
                    origin=new Point(p.X-rect.Left,p.Y-rect.Top);
                    Dragging=true;
                    Native.SetCapture(Handle);
                    return;
                case 0x200:
                    if(Dragging && Drag!=null)
                    {
                        var cur=Cursor.Position;
                        Drag(new Point(cur.X-origin.X,cur.Y-origin.Y));
                    }
                    return;
                case 0x202:
                    if(Host!=IntPtr.Zero){if(OpenMenu!=null) OpenMenu();return;}
                    goto case 0x215;
                case 0x215:
                    if(Dragging)
                    {
                        Dragging=false;
                        if(msg.Msg==0x202) Native.ReleaseCapture();
                        if(Drop!=null) Drop();
                    }
                    return;
                case 0x205:
                    if(!Dragging && OpenMenu!=null) OpenMenu();
                    return;
                case 0x7B: return;
                case 0x2E0: if(Host!=IntPtr.Zero)return;break;
            }
            base.WndProc(ref msg);
        }
        public void Dispose()
        {
            if(Handle!=IntPtr.Zero && Native.IsWindow(Handle)) DestroyHandle();
        }
    }
}
