using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Drawing.Imaging;
using Microsoft.Win32;
using Bitmap=System.Drawing.Bitmap;
using Size=System.Drawing.Size;

namespace Chronos
{
    // All visuals share the same bundled fonts and Atomaro Pro tokens.
    internal static class Theme
    {
        public static readonly FontFamily Family=new FontFamily(new Uri("pack://application:,,,/"),"./fonts/#Manrope");
        public static readonly Brush Ink=ColorBrush("#0E1117"), Soft=ColorBrush("#445371"), Muted=ColorBrush("#858FA3"),
            White=Brushes.White, Accent=ColorBrush("#0055FF"), AccentHover=ColorBrush("#0048D9"),
            Disabled=ColorBrush("#A2A9B8"), Neutral=ColorBrush("#ECEEF1"), Border=ColorBrush("#E3E5EA"),
            Hover=ColorBrush("#F6F6F8"), Selected=ColorBrush("#F2F7FF"), Secondary=ColorBrush("#E6EEFF"),
            Deep=ColorBrush("#222A39"), DarkPage=ColorBrush("#181D28"), Focus=ColorBrush("#80AAFF");
        public static Brush ColorBrush(string value)
        {
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(value)); b.Freeze(); return b;
        }
        public static Typeface Type(FontWeight w){return new Typeface(Family,FontStyles.Normal,w,FontStretches.Normal);}
        public static bool LightTaskbar()
        {
            try{return Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",0))!=0;}
            catch{return false;}
        }
    }

    internal sealed class Face: IDisposable
    {
        public const int Height=88;
        static readonly Typeface regular=Theme.Type(FontWeights.Normal),medium=Theme.Type(FontWeights.SemiBold),bold=Theme.Type(FontWeights.ExtraBold);
        static readonly CultureInfo ru=CultureInfo.GetCultureInfo("ru-RU");
        static FormattedText Words(string label,Typeface type,double em,Brush brush)
        {
            return new FormattedText(label,ru,FlowDirection.LeftToRight,type,em,brush,1.0);
        }
        public static int BaseWidth(City[] cities,bool seconds)
        {
            int w=48+(cities.Length-1)*24;
            foreach(var c in cities)
                w+=Math.Max(seconds?124:77,Math.Min(140,(int)Math.Ceiling(Words(c.Name,regular,14,Theme.Muted).Width)));
            return w;
        }
        public static int BarLabelWidth(City[] cities)
        {
            int longest=0;
            foreach(var c in cities)longest=Math.Max(longest,(int)Math.Ceiling(Words(c.Name,regular,14,Theme.Muted).Width));
            return Math.Min(130,longest+14);
        }
        public void Reset() {}
        public void Dispose() {}
        static void Print(DrawingContext dc,string text,Typeface tf,double em,Brush ink,double x,double cy,double width,double anchor=.5)
        {
            var t=Words(text,tf,em,ink);
            if(t.Width>width)
            {
                t.MaxTextWidth=width;t.MaxLineCount=1;t.Trimming=TextTrimming.CharacterEllipsis;
            }
            dc.DrawText(t,new Point(x-Math.Min(width,t.Width)*anchor,cy-t.Height/2));
        }
        static Bitmap Render(int w,int h,Action<DrawingContext> draw)
        {
            var visual=new DrawingVisual();
            TextOptions.SetTextFormattingMode(visual,TextFormattingMode.Ideal);
            TextOptions.SetTextRenderingMode(visual,TextRenderingMode.Grayscale);
            using(var dc=visual.RenderOpen())draw(dc);
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(visual);
            var output=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            var bits=output.LockBits(new System.Drawing.Rectangle(0,0,w,h),ImageLockMode.WriteOnly,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            try{target.CopyPixels(Int32Rect.Empty,bits.Scan0,bits.Stride*h,bits.Stride);}
            finally{output.UnlockBits(bits);}
            target.Clear();return output;
        }
        public Bitmap Draw(DateTime utc,bool seconds,int w,int h,City[] cities)
        {
            int width=BaseWidth(cities,seconds);
            return Render(w,h,delegate(DrawingContext dc){
                dc.PushTransform(new ScaleTransform((double)w/width,(double)h/Height));
                bool hc=SystemParameters.HighContrast;
                dc.DrawRoundedRectangle(hc?SystemColors.WindowBrush:Theme.Deep,null,new Rect(0,0,width,Height),6,6);
                double x=24;
                foreach(var c in cities)
                {
                    double col=Math.Max(seconds?124:77,Math.Min(140,Math.Ceiling(Words(c.Name,regular,14,Theme.Muted).Width)));
                    if(x>24)dc.DrawRectangle(hc?SystemColors.WindowTextBrush:Theme.Soft,null,new Rect(x-12,20,1,48));
                    Print(dc,c.Name,regular,14,hc?SystemColors.WindowTextBrush:Theme.Muted,x+col*.5,26,col);
                    Print(dc,c.Time(utc,seconds),bold,28,hc?SystemColors.WindowTextBrush:Theme.Neutral,x+col*.5,56,col+12);
                    x+=col+24;
                }
                dc.Pop();
            });
        }
        public static Bitmap Taskbar(DateTime utc,bool seconds,bool compact,Size size,City[] cities)
        {
            bool light=Theme.LightTaskbar(),hc=SystemParameters.HighContrast;
            Brush ink=hc?SystemColors.WindowTextBrush:light?Theme.Ink:Theme.Neutral;
            Brush secondary=hc?ink:light?Theme.Soft:Theme.Disabled;
            Brush line=hc?ink:Theme.ColorBrush(light?"#40222A39":"#4DECEEF1");
            return Render(size.Width,size.Height,delegate(DrawingContext dc){
                double w=size.Width,h=size.Height;
                // Windows passes clicks through zero-alpha pixels of a layered child.
                // Keep a single alpha step for hit testing, without a visible panel.
                dc.DrawRectangle(Theme.ColorBrush(light?"#01FFFFFF":"#01000000"),null,new Rect(0,0,w,h));
                int cols=compact?(cities.Length+1)/2:cities.Length;
                double col=w/cols,k=Math.Min(h/46,col/(compact?(seconds?119:96):(seconds?98:84)));
                double inset=Math.Round(h*.18);
                for(int n=1;n<cols;n++)
                    dc.DrawRectangle(line,null,new Rect(Math.Round(n*col),inset,Math.Max(1,Math.Round(k)),h-2*inset));
                if(compact)for(int n=0;n<cities.Length/2;n++)
                    dc.DrawRectangle(line,null,new Rect(Math.Round(n*col+6*k),Math.Floor(h/2),Math.Max(1,Math.Round(col-12*k)),1));
                for(int i=0;i<cities.Length;i++){
                    var c=cities[i];double left=(compact?i/2:i)*col;
                    string t=c.Time(utc,seconds);
                    if(compact){
                        double y=(i==cities.Length-1&&i%2==0?.5:(i%2==0?.27:.73))*h;
                        double split=col-(seconds?65:46)*k;
                        Print(dc,c.Name,regular,13*k,secondary,left+6*k,y,split-9*k,0);
                        Print(dc,t,medium,14*k,ink,left+col-5*k,y,col-split-2*k,1);
                    }else{
                        Print(dc,c.Name,regular,14*k,secondary,left+col/2,h*.5-11.2*k,col-8*k);
                        Print(dc,t,medium,16*k,ink,left+col/2,h*.5+9.4*k,col-4*k);
                    }
                }
            });
        }
    }
}
