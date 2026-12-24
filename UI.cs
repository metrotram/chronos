using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using H=System.Windows.HorizontalAlignment;
using V=System.Windows.VerticalAlignment;

namespace Chronos
{
    internal class PanelWindow:Window
    {
        internal readonly StackPanel Box=new StackPanel();
        internal readonly Border Card;
        internal Button Accept;
        static readonly ControlTemplate buttonTemplate=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>
                <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='{TemplateBinding Tag}' Padding='{TemplateBinding Padding}'>
                <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
                </Border></ControlTemplate>");
        static readonly ControlTemplate inputTemplate=(ControlTemplate)XamlReader.Parse(
            @"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='TextBox'>
            <ScrollViewer Name='PART_ContentHost' VerticalAlignment='Center'/></ControlTemplate>");
        protected PanelWindow(string title,int width,bool menu=false)
        {
            Title=title;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;
            ShowInTaskbar=false;Topmost=true;AllowsTransparency=true;Background=Brushes.Transparent;
            SizeToContent=SizeToContent.WidthAndHeight;FontFamily=Theme.Family;FontSize=14;Foreground=Theme.Ink;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
            UseLayoutRounding=true;SnapsToDevicePixels=true;
            Card=new Border{Width=width,CornerRadius=new CornerRadius(menu?6:8),Padding=menu?new Thickness(12,8,12,8):new Thickness(32),
                Background=Theme.White,Child=Box};
            // Only the opaque card supports subpixel text. Keep the transparent window outside it.
            RenderOptions.SetClearTypeHint(Card,ClearTypeHint.Enabled);
            TextOptions.SetTextRenderingMode(Card,TextRenderingMode.ClearType);
            TextOptions.SetTextHintingMode(Card,TextHintingMode.Fixed);
            var surface=WithShadow(Card,new Thickness(22));
            Content=surface;
            var pt=Forms.Cursor.Position;
            var area=Forms.Screen.FromPoint(pt).WorkingArea;
            double dpi=Native.Scale(pt);
            double scale=Math.Min(1,Math.Min((area.Width/dpi-8)/(width+44),(area.Height/dpi-8)/(menu?490:535)));
            if(scale<1)surface.LayoutTransform=new ScaleTransform(scale,scale);
            WindowStartupLocation=WindowStartupLocation.Manual;
            Left=(area.Left+area.Width/2)/dpi-(width+44)*scale/2;
            Top=(area.Top+area.Height/2)/dpi-190*scale;
            SourceInitialized+=delegate{
                var h=new WindowInteropHelper(this).Handle;
                Native.SetForegroundWindow(h);
            };
            SizeChanged+=delegate{
                double d=PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice.M11;
                double x=menu?pt.X/d-22:(area.Left+area.Width*.5)/d-ActualWidth/2;
                double y=menu?pt.Y/d-22:(area.Top+area.Height*.5)/d-ActualHeight/2;
                Left=Math.Max(area.Left/d,Math.Min(x,area.Right/d-ActualWidth));
                Top=Math.Max(area.Top/d,Math.Min(y,area.Bottom/d-ActualHeight));
            };
            PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Close();}};
            if(menu)return;
            var header=new Grid{Height=36,Margin=new Thickness(0,0,0,24),Background=Brushes.Transparent};
            header.Children.Add(Label(title,22,FontWeights.ExtraBold));
            var close=ButtonFor(IconFor("24NavigationCloseLarge",24),delegate{Close();},Theme.Neutral,36);
            close.HorizontalAlignment=H.Right;NameFor(close,"Закрыть");header.Children.Add(close);
            header.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
                if(!e.Handled && e.LeftButton==MouseButtonState.Pressed)DragMove();
            };
            Box.Children.Add(header);
        }
        static DropShadowEffect Shadow(){return new DropShadowEffect{BlurRadius=24,ShadowDepth=6,Direction=270,Color=Color.FromRgb(34,42,57),Opacity=.16};}
        // Applying a WPF effect to a text ancestor rasterizes the whole subtree.
        static Grid WithShadow(Border panel,Thickness margin)
        {
            var layers=new Grid{Margin=margin};
            layers.Children.Add(new Border{Background=panel.Background,CornerRadius=panel.CornerRadius,
                Effect=Shadow(),IsHitTestVisible=false});
            layers.Children.Add(panel);
            return layers;
        }
        protected static void NameFor(UIElement e,string name){AutomationProperties.SetName(e,name);}
        protected static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal};}
        protected static TextBlock Label(string s,double size=14,FontWeight? weight=null,Brush color=null)
        {
            return new TextBlock{Text=s,FontSize=size,FontWeight=weight??FontWeights.Normal,Foreground=color??Theme.Ink,
                VerticalAlignment=V.Center,TextTrimming=TextTrimming.CharacterEllipsis};
        }
        protected static Image IconFor(string name,double size)
        {
            return new Image{Source=new BitmapImage(new Uri("pack://application:,,,/icons/img"+name.ToLowerInvariant()+".png")),
                Height=size,Width=size,VerticalAlignment=V.Center};
        }
        protected static Button ButtonFor(object content,Action click,Brush bg=null,double width=double.NaN,double radius=6,Brush stroke=null)
        {
            Brush basic=bg??Brushes.Transparent;
            var b=new Button{Content=content,Template=buttonTemplate,Width=width,Height=36,Cursor=Cursors.Hand,
                Tag=new CornerRadius(radius),Padding=new Thickness(double.IsNaN(width)?16:0,0,double.IsNaN(width)?16:0,0),
                Background=basic,BorderThickness=new Thickness(stroke==null?0:2),BorderBrush=stroke??Brushes.Transparent,
                HorizontalContentAlignment=H.Center,VerticalContentAlignment=V.Center};
            b.Click+=delegate{click();};
            Action paint=delegate{
                if(!b.IsEnabled)return;
                b.Background=b.IsMouseOver?(basic==Theme.Accent?Theme.AccentHover:basic==Theme.Secondary?Theme.Secondary:Theme.Hover):(b.DataContext as Brush??basic);
                b.BorderBrush=b.IsKeyboardFocused?Theme.Focus:stroke??Brushes.Transparent;
            };
            b.GotKeyboardFocus+=delegate{paint();};b.LostKeyboardFocus+=delegate{paint();};
            b.MouseEnter+=delegate{paint();};b.MouseLeave+=delegate{paint();};
            return b;
        }
        protected void Footer(Action save,string title="Сохранить")
        {
            var row=Row();row.Margin=new Thickness(0,24,0,0);row.HorizontalAlignment=H.Right;
            var cancel=ButtonFor(Label("Отмена",14,FontWeights.SemiBold,Theme.Soft),delegate{Close();},Theme.White,double.NaN,6,Theme.Border);
            cancel.Padding=new Thickness(14,0,14,0);
            Accept=ButtonFor(Label(title,14,FontWeights.SemiBold,Theme.White),save,Theme.Accent);
            Accept.IsDefault=true;Accept.Margin=new Thickness(8,0,0,0);
            row.Children.Add(cancel);row.Children.Add(Accept);Box.Children.Add(row);
        }
        protected static Button SelectField(string label,double width,Action click)
        {
            var grid=new Grid();
            var text=Label(label);text.Margin=new Thickness(0,0,26,0);
            var icon=IconFor("24NavigationChevronDown",20);icon.HorizontalAlignment=H.Right;
            grid.Children.Add(text);grid.Children.Add(icon);
            var b=ButtonFor(grid,click,Theme.White,width,6,Theme.Border);
            b.HorizontalContentAlignment=H.Stretch;b.Padding=new Thickness(10,0,10,0);b.ToolTip=label;NameFor(b,label);
            return b;
        }
        protected static Border Input(string hint,string value,double width,bool search,out TextBox input)
        {
            var t=new TextBox{Text=value,FontSize=14,MaxLength=search?100:32,Template=inputTemplate,Background=Brushes.Transparent,
                CaretBrush=Theme.Ink,Foreground=Theme.Ink,VerticalContentAlignment=V.Center};
            input=t;NameFor(t,hint);
            var grid=new Grid();
            var placeholder=Label(hint,14,null,Theme.Muted);placeholder.IsHitTestVisible=false;
            placeholder.Visibility=value.Length==0?Visibility.Visible:Visibility.Hidden;
            if(search){
                var icon=IconFor("16ActionSearch",20);icon.HorizontalAlignment=H.Left;grid.Children.Add(icon);
                placeholder.Margin=t.Margin=new Thickness(24,0,0,0);
            }
            grid.Children.Add(placeholder);grid.Children.Add(t);
            var frame=new Border{CornerRadius=new CornerRadius(6),BorderThickness=new Thickness(2),BorderBrush=Theme.Border,
                Background=Theme.White,Child=grid,Width=width,Height=36,Padding=new Thickness(10,0,10,0)};
            t.TextChanged+=delegate{placeholder.Visibility=t.Text.Length==0?Visibility.Visible:Visibility.Hidden;};
            t.GotKeyboardFocus+=delegate{frame.BorderBrush=Theme.Accent;};
            t.LostKeyboardFocus+=delegate{frame.BorderBrush=Theme.Border;};
            frame.MouseLeftButtonDown+=delegate{t.Focus();};
            return frame;
        }
        protected static Button Item(string label,bool selected,Action select,bool showCheck=false)
        {
            UIElement content=Label(label,14,null,selected?Theme.Accent:Theme.Ink);
            if(selected && showCheck){
                // @atomaro/icons — CheckLarge16, in the original 16 x 16 view box.
                var check=new System.Windows.Shapes.Path{
                    Data=Geometry.Parse("M14.0304 5.03033L7.03039 12.0303C6.73749 12.3232 6.26262 12.3232 5.96973 12.0303L1.96973 8.03033L3.03039 6.96967L6.50006 10.4393L12.9697 3.96967L14.0304 5.03033Z"),
                    Width=16,Height=16,Fill=Theme.Accent,VerticalAlignment=V.Center,
                    Margin=new Thickness(12,0,0,0),IsHitTestVisible=false};
                DockPanel.SetDock(check,Dock.Right);
                var row=new DockPanel();
                row.Children.Add(check);row.Children.Add(content);content=row;
            }
            var b=ButtonFor(content,select,selected?Theme.Selected:Theme.White);
            if(selected && showCheck)AutomationProperties.SetItemStatus(b,"Выбрано");
            b.Padding=new Thickness(12,0,12,0);b.HorizontalContentAlignment=H.Stretch;
            b.Margin=new Thickness(0,0,0,4);NameFor(b,label);return b;
        }
        protected static Grid ListBoxFor(UIElement content)
        {
            return WithShadow(new Border{Child=content,Background=Theme.White,CornerRadius=new CornerRadius(6),
                Padding=new Thickness(12,8,12,4)},new Thickness(0,8,0,0));
        }
    }

    internal sealed class Options:PanelWindow
    {
        int command;
        public static readonly string[] Sizes={"Маленький","Обычный","Большой"};
        Options(int width):base("Меню часов",width,true)
        {
            // WM_ACTIVATE can arrive inside Window.Close. Defer dismissal and never close twice.
            bool closing=false;
            Closing+=delegate{closing=true;};
            Deactivated+=delegate{
                if(!closing)Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{
                    if(!closing && IsVisible && !IsActive)Close();
                }));
            };
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Up||e.Key==Key.Down){
                    MoveFocus(new TraversalRequest(e.Key==Key.Up?FocusNavigationDirection.Previous:FocusNavigationDirection.Next));e.Handled=true;
                }
            };
            KeyboardNavigation.SetTabNavigation(Box,KeyboardNavigationMode.Cycle);
        }
        void Add(string label,int id,bool active=false)
        {
            var button=Item(label,active,delegate{command=id;DialogResult=true;},showCheck:true);
            Box.Children.Add(button);
        }
        public static int PickSize(int current,Window parent)
        {
            var popup=new Options(232);if(parent!=null)popup.Owner=parent;
            for(int i=0;i<3;i++)popup.Add(Sizes[i],10+i,i==current);
            return popup.ShowDialog()==true?popup.command-10:current;
        }
        internal static Options Menu(Preferences p)
        {
            var menu=new Options(352);
            menu.Add("Часовые пояса и подписи…",8);
            menu.Add("Отображение часов…",9);
            menu.Add("На панели задач",6,p.Docked);
            menu.Add("На рабочем столе",7,!p.Docked);
            menu.Add("Показывать секунды",1,p.Seconds);
            if(!p.Docked){
                menu.Add("Размер",13);menu.Add("Поверх всех окон",2,p.Top);
                menu.Add("Вернуть в правый верхний угол",3);
            }
            menu.Add("Запускать при входе в Windows",4,p.Login);
            menu.Add("Закрыть часы",5);return menu;
        }
        public static int Select(IntPtr owner,Preferences p)
        {
            Native.SetForegroundWindow(owner);
            var menu=Menu(p);
            if(menu.ShowDialog()!=true)return 0;
            return menu.command==13?10+PickSize(p.Size,null):menu.command;
        }
    }

    internal sealed class ZoneEditor:PanelWindow
    {
        readonly List<City> rows;
        readonly List<TextBox> fields=new List<TextBox>();
        readonly List<TextBlock> times=new List<TextBlock>();
        readonly StackPanel body=new StackPanel();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        public City[] Value{get;private set;}
        internal ZoneEditor(City[] cities):base("Часовые пояса и подписи",824)
        {
            rows=new List<City>(cities);
            var header=Row();header.Height=20;
            header.Margin=new Thickness(32,0,0,0);
            foreach(var pair in new[]{Tuple.Create("Время",84),Tuple.Create("Часовой пояс",292),Tuple.Create("Подпись (необязательно)",224)}){
                var item=Label(pair.Item1,14,null,Theme.Muted);item.Width=pair.Item2;header.Children.Add(item);
            }
            Box.Children.Add(header);Box.Children.Add(body);Build();
            PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                Key key=e.Key==Key.System?e.SystemKey:e.Key;
                if(Keyboard.Modifiers!=ModifierKeys.Alt||(key!=Key.Up&&key!=Key.Down))return;
                for(int i=0;i<body.Children.Count-1;i++)if(body.Children[i].IsKeyboardFocusWithin){
                    e.Handled=true;MoveRow(i,i+(key==Key.Up?-1:1));return;
                }
            };
            Footer(delegate{Collect();Value=rows.ToArray();DialogResult=true;});
            timer.Tick+=delegate{Tick();};Loaded+=delegate{timer.Start();};Closed+=delegate{timer.Stop();};
        }
        void Collect(){for(int i=0;i<fields.Count;i++)rows[i]=new City(rows[i].Zone,fields[i].Text);}
        void Tick(){var utc=DateTime.UtcNow;for(int i=0;i<rows.Count;i++)times[i].Text=rows[i].Time(utc,false);}
        internal static string TitleFor(TimeZoneInfo zone)
        {
            var d=zone.GetUtcOffset(DateTime.UtcNow);
            return String.Format("UTC{0}{1:00}:{2:00} · {3}",d.Ticks<0?"−":"+",Math.Abs(d.Hours),Math.Abs(d.Minutes),City.DefaultName(zone));
        }
        void Pick(int index)
        {
            Collect();
            var p=new ZonePicker(index<0?null:rows[index]){Owner=this};
            if(p.ShowDialog()!=true)return;
            if(index<0){if(rows.Count<4)rows.Add(new City(p.Selected));}
            else {
                var old=rows[index];
                rows[index]=new City(p.Selected,old.Alias);
            }
            Build();fields[index<0?rows.Count-1:index].Focus();
        }
        void MoveRow(int from,int to)
        {
            if(from<0||from>=rows.Count||to<0||to>=rows.Count||from==to)return;
            Collect();
            var city=rows[from];rows.RemoveAt(from);rows.Insert(to,city);
            Build();fields[to].Focus();fields[to].CaretIndex=fields[to].Text.Length;
        }
        int Destination(int from,double delta)
        {
            return Math.Max(0,Math.Min(rows.Count-1,from+(int)Math.Round(delta/48,MidpointRounding.AwayFromZero)));
        }
        void EnableReorder(StackPanel row,int from,UIElement grip)
        {
            bool grabbed=false;double start=0;
            Action clear=delegate{
                grabbed=false;
                foreach(UIElement other in body.Children)other.RenderTransform=Transform.Identity;
                Panel.SetZIndex(row,0);row.Background=Brushes.Transparent;
                if(grip.IsMouseCaptured)grip.ReleaseMouseCapture();
            };
            grip.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(rows.Count<2)return;
                start=e.GetPosition(body).Y;
                grabbed=grip.CaptureMouse();if(!grabbed)return;
                Panel.SetZIndex(row,1);row.Background=Theme.Selected;e.Handled=true;
            };
            grip.MouseMove+=delegate(object sender,MouseEventArgs e){
                if(!grabbed)return;
                if(e.LeftButton!=MouseButtonState.Pressed){clear();return;}
                double delta=e.GetPosition(body).Y-start;
                int dest=Destination(from,delta);
                for(int i=0;i<rows.Count;i++){
                    double y=i==from?Math.Max(-from*48,Math.Min((rows.Count-1-from)*48,delta)):
                        (i>from&&i<=dest?-48:i<from&&i>=dest?48:0);
                    body.Children[i].RenderTransform=new TranslateTransform(0,y);
                }
                e.Handled=true;
            };
            grip.MouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
                if(!grabbed)return;
                int dest=Destination(from,e.GetPosition(body).Y-start);
                e.Handled=true;clear();MoveRow(from,dest);
            };
            grip.LostMouseCapture+=delegate{if(grabbed)clear();};
        }
        void RemoveAt(int i){if(rows.Count>1){Collect();rows.RemoveAt(i);Build();}}
        void Build()
        {
            body.Children.Clear();fields.Clear();times.Clear();
            for(int i=0;i<rows.Count;i++){
                int n=i;var city=rows[n];
                var row=Row();row.Margin=new Thickness(0,12,0,0);
                var grip=new Border{Child=IconFor("16EditorDragVerticalDots",20),Width=32,Height=36,
                    Cursor=rows.Count>1?Cursors.SizeNS:Cursors.Arrow,Background=Brushes.Transparent,
                    ToolTip="Перетащите строку или нажмите Alt + ↑ / ↓",Opacity=rows.Count>1?1:.4};
                row.Children.Add(grip);EnableReorder(row,n,grip);
                var time=Label("",18,FontWeights.ExtraBold);time.Width=84;
                times.Add(time);row.Children.Add(time);
                var select=SelectField(TitleFor(city.Zone),280,delegate{Pick(n);});
                select.Margin=new Thickness(0,0,12,0);row.Children.Add(select);
                TextBox input;row.Children.Add(Input(City.DefaultName(city.Zone),city.Alias,224,false,out input));
                fields.Add(input);
                var up=ButtonFor(IconFor(n==0?"16NavigationArrowUp":"16NavigationArrowUp1",20),delegate{MoveRow(n,n-1);},null,36);
                up.Margin=new Thickness(12,0,4,0);up.IsEnabled=n>0;
                var down=ButtonFor(IconFor("16NavigationArrowDown",20),delegate{MoveRow(n,n+1);},null,36);
                down.Margin=new Thickness(0,0,4,0);down.IsEnabled=n+1<rows.Count;
                if(!down.IsEnabled)down.Opacity=.45;
                down.ToolTip="Переместить ниже";NameFor(down,"Переместить ниже");
                var del=ButtonFor(IconFor("16ActionTrash",20),delegate{RemoveAt(n);},null,36);
                del.IsEnabled=rows.Count>1;if(!del.IsEnabled)del.Opacity=.4;
                up.ToolTip="Переместить выше";del.ToolTip="Удалить пояс";NameFor(up,"Переместить выше");NameFor(del,"Удалить пояс");
                row.Children.Add(up);row.Children.Add(down);row.Children.Add(del);body.Children.Add(row);
            }
            Tick();
            bool canAdd=rows.Count<4;
            var addRow=Row();addRow.Margin=new Thickness(0,12,0,0);
            var label=Row();var plus=IconFor("16ActionAddLarge",20);if(!canAdd)plus.Opacity=.4;
            label.Children.Add(plus);label.Children.Add(Label("Добавить пояс",14,FontWeights.SemiBold,canAdd?Theme.Accent:Theme.Disabled));
            var add=ButtonFor(label,delegate{Pick(-1);},canAdd?Theme.Secondary:Theme.Neutral);
            add.IsEnabled=canAdd;NameFor(add,"Добавить пояс");addRow.Children.Add(add);
            var counter=Label(rows.Count+" из 4",14,null,Theme.Muted);counter.Margin=new Thickness(16,0,0,0);
            addRow.Children.Add(counter);body.Children.Add(addRow);
        }
    }
    internal sealed class ZonePicker:PanelWindow
    {
        readonly TextBox filter;
        readonly StackPanel results=new StackPanel();
        readonly ScrollViewer scroll;
        readonly Dictionary<TimeZoneInfo,string> keys=new Dictionary<TimeZoneInfo,string>();
        readonly TimeZoneInfo initial;
        readonly Grid list;
        readonly StackPanel empty=new StackPanel{Margin=new Thickness(0,20,0,20)};
        List<TimeZoneInfo> visible;
        public TimeZoneInfo Selected{get;private set;}
        static string Normalize(string s){return s.ToLowerInvariant().Replace('ё','е').Replace('−','-').Replace(" ","").Trim();}
        internal ZonePicker(City current):base("Выбор часового пояса",496)
        {
            initial=current!=null?current.Zone:TimeZoneInfo.Local;
            foreach(var z in City.All)keys[z]=Normalize(City.SearchIndex(z)+" "+ZoneEditor.TitleFor(z));
            Box.Children.Add(Input("Город или смещение UTC","",432,true,out filter));
            scroll=new ScrollViewer{Content=results,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=200};
            list=ListBoxFor(scroll);Box.Children.Add(list);
            empty.Children.Add(Label("Ничего не найдено",16,FontWeights.ExtraBold));
            var note=Label("Проверьте название или введите смещение UTC.",14,null,Theme.Muted);
            note.Margin=new Thickness(0,6,0,0);empty.Children.Add(note);Box.Children.Add(empty);
            Footer(Confirm,"Выбрать");
            filter.TextChanged+=delegate{Search();};
            filter.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if((e.Key==Key.Up||e.Key==Key.Down)&&visible.Count>0){
                    Choose(Math.Max(0,Math.Min(visible.Count-1,visible.IndexOf(Selected)+(e.Key==Key.Up?-1:1))));
                    e.Handled=true;
                }
            };
            Loaded+=delegate{filter.Focus();ScrollToSelection();};Search();
        }
        void Confirm(){if(Selected!=null)DialogResult=true;}
        void Search()
        {
            string q=Normalize(filter.Text);
            visible=City.All.Where(z=>keys[z].Contains(q)).ToList();
            int idx=visible.FindIndex(z=>z.Id==initial.Id);
            Selected=visible.Count==0?null:visible[Math.Max(idx,0)];
            bool found=Selected!=null;
            scroll.Height=Math.Min(200,40*visible.Count);
            empty.Visibility=found?Visibility.Collapsed:Visibility.Visible;
            list.Visibility=found?Visibility.Visible:Visibility.Collapsed;
            Accept.IsEnabled=found;Accept.Background=found?Theme.Accent:Theme.Neutral;
            ((TextBlock)Accept.Content).Foreground=found?Theme.White:Theme.Disabled;
            results.Children.Clear();
            for(int i=0;i<visible.Count;i++){
                int n=i;var zone=visible[i];
                var b=Item(ZoneEditor.TitleFor(zone),zone==Selected,delegate{Choose(n);});
                b.ToolTip=City.Display(zone);b.MouseDoubleClick+=delegate{Choose(n);Confirm();};
                b.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;Choose(n);Confirm();}};
                results.Children.Add(b);
            }
            ScrollToSelection();
        }
        void ScrollToSelection(){scroll.ScrollToVerticalOffset(Math.Max(0,visible.IndexOf(Selected)-1)*40);}
        void Choose(int n)
        {
            int old=visible.IndexOf(Selected);Selected=visible[n];
            foreach(int i in new[]{old,n}){
                if(i<0)continue;
                var b=(Button)results.Children[i];
                b.DataContext=b.Background=i==n?Theme.Selected:Theme.White;
                ((TextBlock)b.Content).Foreground=i==n?Theme.Accent:Theme.Ink;
            }
            ((Button)results.Children[n]).BringIntoView();
        }
    }

    internal sealed class DisplaySettings:PanelWindow
    {
        readonly StackPanel settings=new StackPanel();
        public bool Docked,Above,Seconds,Login;
        public int ScaleIndex;
        public DisplaySettings(Preferences p):base("Отображение часов",442)
        {
            Docked=p.Docked;Above=p.Top;Seconds=p.Seconds;Login=p.Login;ScaleIndex=p.Size;
            Box.Children.Add(settings);Build();Footer(delegate{DialogResult=true;});
        }
        Button Segment(string title,bool active,double w,Action action)
        {
            var b=ButtonFor(Label(title,14,FontWeights.SemiBold,active?Theme.White:Theme.Accent),action,active?Theme.Accent:Theme.Selected,w,18);
            b.Height=36;return b;
        }
        void Switch(string title,bool value,Action<bool> apply)
        {
            var row=Row();
            var knob=new Border{Width=16,Height=16,Background=Theme.White,CornerRadius=new CornerRadius(8),
                HorizontalAlignment=value?H.Right:H.Left};
            var track=new Border{Width=40,Height=20,Padding=new Thickness(2),Child=knob,CornerRadius=new CornerRadius(10),
                Background=value?Theme.Accent:Theme.ColorBrush("#D2D6DE"),Margin=new Thickness(0,0,8,0)};
            row.Children.Add(track);row.Children.Add(Label(title));
            var b=ButtonFor(row,delegate{
                value=!value;apply(value);knob.HorizontalAlignment=value?H.Right:H.Left;
                track.Background=value?Theme.Accent:Theme.ColorBrush("#D2D6DE");
            });
            b.Height=24;b.Padding=new Thickness(0);b.Margin=new Thickness(0,16,0,0);b.HorizontalAlignment=H.Left;
            NameFor(b,title);settings.Children.Add(b);
        }
        void Build()
        {
            settings.Children.Clear();
            var title=Label("Показывать часы",14,null,Theme.Soft);title.Height=20;settings.Children.Add(title);
            var buttons=Row();
            buttons.Children.Add(Segment("Панель задач",Docked,119,delegate{Docked=true;Build();}));
            buttons.Children.Add(Segment("Рабочий стол",!Docked,116,delegate{Docked=false;Build();}));
            settings.Children.Add(new Border{Background=Theme.Selected,CornerRadius=new CornerRadius(22),
                Margin=new Thickness(0,8,0,0),Padding=new Thickness(4),Child=buttons,HorizontalAlignment=H.Left});
            if(!Docked){
                var size=new Grid{Margin=new Thickness(0,24,0,0)};
                size.Children.Add(Label("Размер"));
                var select=SelectField(Options.Sizes[ScaleIndex],220,delegate{ScaleIndex=Options.PickSize(ScaleIndex,this);Build();});
                select.HorizontalAlignment=H.Right;size.Children.Add(select);settings.Children.Add(size);
            }
            Switch("Показывать секунды",Seconds,v=>Seconds=v);
            if(!Docked)Switch("Поверх всех окон",Above,v=>Above=v);
            Switch("Запускать при входе в Windows",Login,v=>Login=v);
        }
    }
}
