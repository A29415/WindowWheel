using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using WindowWheel;

internal static partial class Checks
{
    static int assertions;
    static void Verify(bool condition, string what)
    {
        assertions++;
        if (!condition) throw new Exception("Failed: " + what);
    }

    static void Geometry()
    {
        var areas = new[] { new Rectangle(-1920,0,1920,1040), new Rectangle(0,-720,1280,680),
            new Rectangle(1920,0,3840,2080), new Rectangle(0,0,800,540) };
        foreach (Rectangle area in areas)
        foreach (int count in new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,31,33,48,49,67,100,257})
        foreach (int dpi in new[]{96,120,144,192,240})
        foreach (var pos in new[]{area.Location, new Point(area.Right-1,area.Bottom-1), new Point(area.Left+area.Width/2,area.Top+area.Height/2)})
        {
            int seen = 0;
            var first = new WheelLayout(count,0,pos,area,dpi);
            Verify(new WheelLayout(count,-1,pos,area,dpi).Page == first.Pages-1, "reverse wrap");
            Verify(new WheelLayout(count,first.Pages,pos,area,dpi).Page == 0, "forward wrap");
            for (int page = 0; page < first.Pages; ++page)
            {
                var w = new WheelLayout(count,page,pos,area,dpi);
                var cards = new WheelLayout(count,page,pos,area,dpi,useCards:true);
                Verify(area.Contains(w.Bounds),"work area");
                Verify(w.Bounds.Size == first.Bounds.Size,"no resize on paging");
                Verify(w.DoubleRing == (w.Count > 8),"rings");
                Verify(w.Hit(new Point(w.Diameter/2,w.Diameter/2)) == -1,"hub");
                Verify(w.HitSwitch(new Point(w.Diameter/2,w.Diameter/2)) &&
                    w.HitSwitch(w.CenterIcon.Location) && !w.HitSwitch(Point.Empty), "switch icon and center");
                Verify(w.Hit(Point.Empty) == -1,"outside");
                foreach(int step in new[]{-1,1})
                {
                    Rectangle b=w.PageButton(step);
                    Verify(first.PageButton(step)==b,"buttons keep their position on short last page");
                    Point mid=new Point(b.X+b.Width/2,b.Y+b.Height/2);
                    Verify(w.PageStep(mid)==(w.Pages>1?step:0) && w.Hit(mid)==-1 && !w.HitSwitch(mid),"page button in hub");
                }
                for (int i = w.First; i < w.First+w.Count; ++i)
                {
                    Verify(i == seen++, "window order");
                    var sector = w.GetSector(i);
                    var centerPoint = Point.Round(cards.Polar((sector.Min+sector.Max)/2, sector.Angle));
                    Verify(cards.Hit(centerPoint) == i && !cards.HitSwitch(centerPoint), "shortcut under pointer at display scale");
                    foreach (double fraction in new[]{-.47,0,.47})
                    {
                        Point center = Point.Round(w.Polar((sector.Min+sector.Max)/2, sector.Angle+fraction*sector.Arc));
                        Verify(w.Hit(center) == i && !w.HitSwitch(center), "pointer maps to rendered window");
                    }
                }
            }
            Verify(seen == count,"all windows reachable");
        }
        CheckHotkeys();
    }

    // Sample just the summary line. The pager and switch icon can change independently.
    static int[] SummaryPixels(List<WindowEntry> items, int total, int page, bool cards)
    {
        var w = new WheelLayout(total,page,Point.Empty,new Rectangle(0,0,1920,1080),96,new RingOptions(2,2),cards);
        using (var bitmap = new Bitmap(w.Diameter,w.Diameter))
        using (var g = Graphics.FromImage(bitmap))
        {
            WheelPainter.Draw(g,w,items,-1,false);
            int x = (int)w.Radius, half = (int)(w.Hub*.85);
            var pixels = new List<int>();
            for (int row = x; row < x + w.Hub*.25; ++row)
                for (int col = x - half; col < x + half; ++col)
                    pixels.Add(bitmap.GetPixel(col,row).ToArgb());
            return pixels.ToArray();
        }
    }

    static void CenterLogo()
    {
        foreach(int dpi in new[]{96,120,144,192})
        {
            var w=new WheelLayout(7,0,Point.Empty,new Rectangle(0,0,2400,1800),dpi);
            var entries=Enumerable.Range(1,7).Select(i=>new WindowEntry(IntPtr.Zero,0,"Test "+i,false)).ToList();
            if (dpi == 96)
            foreach (bool cardsMode in new[]{false,true})
            {
                var first = SummaryPixels(entries,5,0,cardsMode);
                Verify(first.SequenceEqual(SummaryPixels(entries,5,1,cardsMode)), "summary total remains on short last page");
                Verify(!first.SequenceEqual(SummaryPixels(entries,7,0,cardsMode)), "total changes even when first page is full");
                Verify(!SummaryPixels(entries,0,0,cardsMode).SequenceEqual(SummaryPixels(entries,1,0,cardsMode)), "empty and single counts differ");
            }
            using (var bitmap=new Bitmap(w.Diameter,w.Diameter))
            using (var g=Graphics.FromImage(bitmap))
            {
                WheelPainter.Draw(g,w,entries,-1,false);
                int h=(int)w.Hub,r=w.Diameter/2;
                using (var hub=bitmap.Clone(new Rectangle(r-h,r-h,h*2,h*2),bitmap.PixelFormat))
                    hub.Save("build/center-"+dpi+".png");
                int yCenter=r-(int)(.30*w.Hub);
                int radius=(int)Math.Round(w.Hub*.24);
                int solid=0,white=0,blend=0;
                for(int y=-radius;y<=radius;++y)
                for(int x=-radius;x<=radius;++x)
                {
                    if (x*x+y*y>radius*radius) continue;
                    Color c=bitmap.GetPixel(r+x,yCenter+y);
                    if(c.R<45 && c.B>140 && c.G<170) ++solid;
                    if(c.R>247 && c.G>247) ++white;
                    // Cyan is a solid accent, not a transition from blue to white.
                    if(c.R>65 && c.R<190 && c.G<235) ++blend;
                }
                Console.WriteLine("Center @ "+dpi+" DPI: blue="+solid+", white="+white+", edge="+blend);
                Verify(solid>radius*radius*.65 && white>radius*radius*.06,"window outlines and switch badge at "+dpi+" DPI");
                Verify(blend>radius*2 && blend<radius*14,"fine antialiased edges at "+dpi+" DPI");
                Color light = bitmap.GetPixel(r,r-h*4/5);
                Verify(bitmap.GetPixel(r,r-h-12).R > 225 && light.R > 210, "pale window ring and hub");
                var cards = new WheelLayout(7,0,Point.Empty,new Rectangle(0,0,2400,1800),dpi,useCards:true);
                WheelPainter.Draw(g,cards,entries,-1,false,0,WheelTheme.Light);
                Verify(bitmap.GetPixel(r,r+h+12).R > 210 && bitmap.GetPixel(r,r-h*4/5).R > 210, "light shortcut canvas and hub");
                WheelPainter.Draw(g,cards,entries,-1,false,0,WheelTheme.Dark);
                using (var hub=bitmap.Clone(new Rectangle(r-h,r-h,h*2,h*2),bitmap.PixelFormat))
                    hub.Save("build/center-dark-"+dpi+".png");
                Verify(bitmap.GetPixel(r,r+h+12).R < 70 && bitmap.GetPixel(r,r-h*4/5).R < 110, "dark shortcut canvas and hub");
                var rect = w.CenterIcon;
                for (int i=0;i<4;i++)
                {
                    var tile = bitmap.GetPixel(rect.X + rect.Width * (i%2==0?24:66)/100,
                        rect.Y + rect.Height * (i<2?24:66)/100);
                    Verify(tile.B > 210 && tile.B > tile.R + 28, "lavender grid tile");
                }
                var spot = new Point(r,r-h-(int)(24*w.Scale));
                WheelPainter.Draw(g,w,entries,0,false);
                Color blue = bitmap.GetPixel(spot.X,spot.Y);
                WheelPainter.Draw(g,w,entries,0,false,0,WheelTheme.Dark);
                Color purple = bitmap.GetPixel(spot.X,spot.Y);
                Verify(blue.B > blue.R + 110 && purple.R > blue.R + 40 && purple.B > purple.R + 55, "different hover colors");
                int top = (int)(cards.Card(0).Top + 6*w.Scale);
                foreach (var theme in new[]{WheelTheme.Light,WheelTheme.Dark})
                {
                    WheelPainter.Draw(g,cards,entries,-1,false,0,theme);
                    int gapY = r - h - (int)(8*w.Scale);
                    Color gap = bitmap.GetPixel(r,gapY);
                    Verify(bitmap.GetPixel(r,top) == theme.Card, "shortcut card color");
                    WheelPainter.Draw(g,cards,entries,0,false,0,theme);
                    Color hot = bitmap.GetPixel(r,top);
                    Verify(hot.B > hot.R+65 && hot != theme.Card && gap == bitmap.GetPixel(r,gapY), "highlight only within card");
                }
            }
            foreach(var item in entries) item.Dispose();
        }
    }

    static void Render()
    {
        foreach(int dpi in new[]{96,120,144,192})
        {
            var w=new WheelLayout(5,0,Point.Empty,new Rectangle(0,0,2400,1800),dpi);
            using(var frame=WheelFrame.Render(w))
            {
                int half=frame.Width/2, transitions=0;
                for(int x=0; x<w.Diameter/3;++x)
                {
                    int edge=(int)Math.Round(Math.Sqrt(w.Radius*w.Radius-x*x));
                    for(int y=edge-1;y<=edge+1;++y)
                    {
                        int alpha=frame.GetPixel(half+x,half-y).A;
                        if(alpha>110 && alpha<250) ++transitions;
                    }
                }
                Verify(transitions>w.Diameter/16,"smooth alpha edge at "+dpi+" DPI");
            }
        }
        var titles = new[] { "项目资料", "项目进度.xlsx - Excel", "开发文档", "微信", "PowerShell", "main.cpp - Visual Studio Code", "下载", "会议记录.txt", "09 - 浏览器", "10 - 资源管理器", "11 - 编辑器" };
        foreach(int count in new[]{1,5,8,9,16,24,25})
        {
            var data = Enumerable.Range(0,count).Select(i=>new WindowEntry(IntPtr.Zero,0,i<titles.Length?titles[i]:(i+1)+" 号窗口",false)).ToList();
            if(count==5)
            {
                var names=new[] {"项目资料","命令提示符","工作记录.txt","画图","计算器"};
                var paths=new[] {Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    Path.Combine(Environment.SystemDirectory,"cmd.exe"),Path.Combine(Environment.SystemDirectory,"notepad.exe"),
                    Path.Combine(Environment.SystemDirectory,"mspaint.exe"),Path.Combine(Environment.SystemDirectory,"calc.exe")};
                for(int i=0;i<5;++i)
                {
                    data[i].Dispose();
                    data[i]=new WindowEntry(IntPtr.Zero,0,names[i],false);
                    if (!File.Exists(paths[i])) continue;
                    using(var sample=Icon.ExtractAssociatedIcon(paths[i]))
                    using(var draw=Graphics.FromImage(data[i].Image))
                    {
                        draw.Clear(Color.Transparent);
                        draw.DrawIcon(sample,new Rectangle(Point.Empty,data[i].Image.Size));
                    }
                }
            }
            if (count == 25) data[1] = new WindowEntry(IntPtr.Zero,0,"项目进度表（设计稿第二版）.xlsx - Excel",false);
            var w = new WheelLayout(count,0,Point.Empty,new Rectangle(0,0,1920,1080),96);
            using (var bitmap = new Bitmap(w.Diameter,w.Diameter))
            using (var g = Graphics.FromImage(bitmap))
            {
                g.Clear(Color.Transparent);
                WheelPainter.Draw(g,w,data,count==1?0:1,false);
                using (var frame = WheelFrame.Render(w))
                using (var composite = Graphics.FromImage(frame))
                using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    int p=WheelFrame.Margin(w);
                    Verify(frame.GetPixel(0,0).A==0 && frame.GetPixel(frame.Width/2,p+2).A==255,"transparent frame with solid rim");
                    int shadow=frame.GetPixel(frame.Width/2,p+w.Diameter+3).A;
                    Verify(shadow>0 && shadow<128,"translucent shadow");
                    path.AddEllipse(p+2,p+2,w.Diameter-4,w.Diameter-4);
                    composite.SetClip(path);
                    composite.DrawImageUnscaled(bitmap,p,p);
                    frame.Save("build/wheel-"+count+".png");
                }
            }
            foreach(var entry in data) entry.Dispose();
        }
    }

    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    static void Pump(int ms)
    {
        Stopwatch sw=Stopwatch.StartNew();
        do { Application.DoEvents(); Thread.Sleep(5); } while(sw.ElapsedMilliseconds<ms);
    }
    static void Mouse(Form window, int msg, Point p, int button)
    { SendMessage(window.Handle,msg,(IntPtr)button,(IntPtr)((p.Y<<16)|(p.X&65535))); }
    static List<WindowEntry> OwnEntries(Form a,Form b)
    {
        var entries=WindowEntry.Collect(0);
        return entries.Where(x=>x.Handle==a.Handle||x.Handle==b.Handle).OrderBy(x=>x.Title).ToList();
    }
    static void CrossProcess(WheelForm wheel, Point origin)
    {
        using (var child = Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--target") { UseShellExecute=false }))
        {
            WindowEntry target=null;
            try
            {
                for(int i=0;i<60 && !child.HasExited;++i)
                {
                    Pump(50);
                    target=WindowEntry.Collect(0).FirstOrDefault(item=>item.Pid==child.Id);
                    if (target!=null && target.Minimized) break;
                }
                Verify(target!=null && target.Minimized,"discover minimized window in another process");
                Pump(200);
                wheel.Open(origin,new List<WindowEntry> { target });
                Pump(80);
                Verify(wheel.Visible && target.Image.Width>=16,"open with external window");
                var click = new Point(wheel.Width/2,wheel.Height/7);
                Mouse(wheel,0x200,click,0);
                Mouse(wheel,0x201,click,1);
                Mouse(wheel,0x202,click,0);
                Pump(350);
                Verify(!wheel.Visible && !Native.IsIconic(target.Handle),"cross-process restore");
                Verify(Native.GetForegroundWindow()==target.Handle,"cross-process foreground");
                Console.WriteLine("Cross-process switch and restore: OK");
            }
            finally
            {
                if (target!=null && target.Exists()) PostMessage(target.Handle,0x10,IntPtr.Zero,IntPtr.Zero);
                child.WaitForExit(1600);
            }
        }
    }
    static void Target()
    {
        using (var f = new Form { Text="WindowWheel QA target", WindowState=FormWindowState.Minimized })
        using (var timeout = new System.Windows.Forms.Timer { Interval=7000 })
        {
            timeout.Tick+=delegate { f.Close(); };
            timeout.Start();
            Application.Run(f);
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Input { internal uint Type; internal MouseData Data; }
    [StructLayout(LayoutKind.Sequential)]
    struct MouseData { internal int X,Y,Data; internal uint Flags,Time; internal IntPtr Extra; }
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] input, int size);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    static void CheckChord(WheelForm wheel)
    {
        using (var surface = new Form { Text="WindowWheel hotkey test",FormBorderStyle=FormBorderStyle.None,
            TopMost=true, ShowInTaskbar=false,StartPosition=FormStartPosition.Manual, Size=new Size(220,120) })
        {
            Point p = Cursor.Position;
            surface.Location = new Point(p.X-110,p.Y-60);
            int received=0;
            surface.MouseUp+=delegate(object sender, MouseEventArgs e) { if (e.Button==MouseButtons.Right) ++received; };
            surface.Show(); surface.Activate();
            Native.SetForegroundWindow(surface.Handle);
            Pump(250);
            for (int pass=0;pass<2;pass++)
            {
                Input down = new Input { Data=new MouseData { Flags=8 } };
                Input up = new Input { Data=new MouseData { Flags=16 } };
                // KEYBDINPUT begins with two WORDs, then its flags at offset 4.
                Input ctrl = new Input { Type=1,Data=new MouseData { X=17 } };
                Input release = new Input { Type=1,Data=new MouseData { X=17,Y=2 } };
                Input[] batch = pass==0 ? new[]{down,up} : new[]{ctrl,down,up,down,release,up};
                foreach(int key in new[]{1,2,4,16,17,18,91,92})
                    Verify((Native.GetAsyncKeyState(key)&0x8000)==0,"test requires free mouse and modifier keys");
                Verify(Native.GetForegroundWindow()==surface.Handle,"temporary input target is foreground");
                Verify(Cursor.Position==p,"pointer has not moved");
                Verify(WindowFromPoint(p)==surface.Handle,"temporary input target under cursor");
                Verify(SendInput((uint)batch.Length,batch,Marshal.SizeOf(typeof(Input)))==batch.Length,"send test gesture");
                Pump(400);
                Verify(received==1,"ordinary right click passed through, chord suppressed");
                Verify(wheel.Visible==(pass==1),"hook and wheel visibility after release, pass "+pass);
            }
            // Exercise plain right clicks after Ctrl was released, on the wheel.
            wheel.Location=new Point(p.X-wheel.Width/2,p.Y-wheel.Height/7);
            Pump(100);
            Rectangle before=wheel.Bounds;
            Verify(Cursor.Position==p && WindowFromPoint(p)==wheel.Handle &&
                Native.GetForegroundWindow()==wheel.Handle,"right click targets the test sector");
            foreach(int key in new[]{1,2,4,16,17,18,91,92})
                Verify((Native.GetAsyncKeyState(key)&0x8000)==0,"repeat click requires free input");
            var repeat=new[] {new Input { Data=new MouseData { Flags=8 } },new Input { Data=new MouseData { Flags=16 } }};
            Verify(SendInput(2,repeat,Marshal.SizeOf(typeof(Input)))==2,"send repeat right click");
            Pump(150);
            Verify(wheel.Visible && wheel.Bounds==before && received==1,"repeat right click leaves wheel in place");
            Console.WriteLine("Repeated right clicks with and without Ctrl: OK");
            wheel.Cancel();
            // Simulate a click in a transparent corner with no mouse capture
            // and no change of activation. Only the outside-click hook can see it.
            using (var background = new NoActivateSurface())
            {
                background.Bounds = surface.Bounds;
                background.Show();
                wheel.Open(p,new List<WindowEntry> {new WindowEntry(IntPtr.Zero,0,"Test",false)});
                wheel.Location = new Point(p.X-4,p.Y-4);
                Pump(150);
                Verify(wheel.Visible && !wheel.Capture && Native.GetForegroundWindow()==wheel.Handle,"open without mouse capture");
                Verify(Cursor.Position==p,"stationary during outside click test");
                Verify(WindowFromPoint(p)==background.Handle,"outside click targets only the test surface");
                foreach(int key in new[]{1,2,4,16,17,18,91,92})
                    Verify((Native.GetAsyncKeyState(key)&0x8000)==0,"outside click requires free input");
                var click=new[] {new Input { Data=new MouseData { Flags=2 } },new Input { Data=new MouseData { Flags=4 } }};
                Verify(SendInput(2,click,Marshal.SizeOf(typeof(Input)))==2,"send outside click");
                Pump(150);
                Verify(!wheel.Visible && background.Clicked,"click outside without focus change dismisses wheel");
                Console.WriteLine("Outside click through Windows input queue: OK");
            }
            Console.WriteLine("Ctrl + right mouse through Windows input queue: OK");
        }
    }
    sealed class NoActivateSurface : Form
    {
        internal bool Clicked;
        internal NoActivateSurface()
        {
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            TopMost=true;
            ShowInTaskbar=false;
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg==0x21) {m.Result=(IntPtr)3;return;}
            if (m.Msg==0x201) Clicked=true;
            base.WndProc(ref m);
        }
    }
    static void Interaction(Icon icon)
    {
        Application.EnableVisualStyles();
        using (var wheel = new WheelForm(icon))
        using (var hook = new MouseTrigger(wheel.Handle))
        {
            var failures = new List<string>();
            Action<bool,string> check = (ok,name) => {
                Console.WriteLine((ok ? "OK: " : "FAIL: ")+name);
                if (!ok) failures.Add(name);
            };
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            var origin=new Point(area.Left+area.Width/2,area.Top+area.Height/2);
            string title=@"\\server\项目 A & B\资料\文档\"+new string('文',52)+@"\版本-2026-12-29.txt";
            var entry=new WindowEntry(IntPtr.Zero,0,title,false);
            using (var g=Graphics.FromImage(entry.Image))
            {
                g.Clear(Color.Transparent);
                using (var pen=new Pen(Color.White,3)) g.DrawEllipse(pen,5,5,entry.Image.Width-10,entry.Image.Height-10);
            }
            var entries=new List<WindowEntry> {entry, new WindowEntry(IntPtr.Zero,0,"短标题",false)};
            var w=new WheelLayout(2,0,origin,area,96);
            using(var image=new Bitmap(w.Diameter,w.Diameter))
            using(var g=Graphics.FromImage(image))
            {
                WheelPainter.Draw(g,w,entries,-1,false);
                int dark=0;
                for(int x=216;x<256;++x) for(int y=38;y<78;++y)
                    if(image.GetPixel(x,y).GetBrightness()<.65f) dark++;
                check(dark>140,"white icon contrast");
                image.Save("build/contrast.png");
            }
            wheel.Open(origin,entries); Pump(100);
            int d=wheel.Width;
            var top=new Point(d/2,d/7);
            // Place the test sector under the actual stationary pointer. Otherwise
            // Windows sends WM_MOUSELEAVE before the hover delay can expire.
            wheel.Location=Cursor.Position-new Size(top);
            Pump(80);
            Cursor.Current=Cursors.WaitCursor;
            Mouse(wheel,0x200,top,0);
            check(Cursor.Current!=null && Cursor.Current.Handle==Cursors.Arrow.Handle,"arrow during hover");
            Cursor.Current=Cursors.Arrow;
            Pump(650);
            Func<bool> tipVisible=()=>Application.OpenForms.Cast<Form>().Any(f=>f.Visible && f.Text==title);
            check(tipVisible(),"full title popup");
            if (tipVisible())
            {
                var popup=Application.OpenForms.Cast<Form>().Single(f=>f.Visible && f.Text==title);
                check(area.Contains(popup.Bounds),"title tip fits monitor work area");
                check(wheel.Visible && !popup.ContainsFocus,"tip does not activate");
                using(var bmp=new Bitmap(popup.Width,popup.Height))
                {
                    popup.DrawToBitmap(bmp,popup.ClientRectangle);
                    bmp.Save("build/title-tip.png");
                }
            }
            var bottom=new Point(d/2,d*6/7);
            wheel.Location=Cursor.Position-new Size(bottom);
            Mouse(wheel,0x200,bottom,0);
            Pump(500);
            check(!tipVisible(),"previous title cleared");
            check(!Application.OpenForms.Cast<Form>().Any(f=>f.Visible && f.Text=="短标题"),"no popup for short titles");
            wheel.Location=Cursor.Position-new Size(top);
            Mouse(wheel,0x200,top,0);
            Pump(500);
            check(wheel.Visible && tipVisible(),"hover again after changing sectors");
            Mouse(wheel,0x201,new Point(4,4),1);
            check(!wheel.Visible && !tipVisible(),"dismiss on outside button down including transparent corners");
            Mouse(wheel,0x202,new Point(4,4),0);
            wheel.Cancel();
            Verify(failures.Count==0,string.Join(", ",failures));
        }
    }
    static void HeldControl(Icon icon)
    {
        Application.EnableVisualStyles();
        using(var surface=new Form { Text="WindowWheel hold test", FormBorderStyle=FormBorderStyle.None,
            StartPosition=FormStartPosition.Manual, TopMost=true, Size=new Size(220,120), ShowInTaskbar=false })
        using(var wheel=new WheelForm(icon))
        using(var hook=new MouseTrigger(wheel.Handle))
        {
            Point p=Cursor.Position;
            surface.Location=p-new Size(110,60);
            surface.Show();
            Native.SetForegroundWindow(surface.Handle);
            Pump(160);
            Action<Form> guard=delegate(Form expected) {
                string name=expected==surface?"before opening":"on wheel";
                Verify(Cursor.Position==p,"steady pointer "+name);
                Verify(WindowFromPoint(p)==expected.Handle,"test target under mouse "+name);
                Verify(Native.GetForegroundWindow()==expected.Handle,"foreground input target "+name);
                foreach(int key in new[]{1,2,4,16,18,91,92})
                    Verify((Native.GetAsyncKeyState(key)&0x8000)==0,"hold test needs free mouse and modifiers");
            };
            Input ctrl=new Input {Type=1,Data=new MouseData {X=17}};
            Input release=new Input {Type=1,Data=new MouseData {X=17,Y=2}};
            Input[] right={new Input {Data=new MouseData {Flags=8}},new Input {Data=new MouseData {Flags=16}}};
            int size=Marshal.SizeOf(typeof(Input));
            guard(surface);
            Verify((Native.GetAsyncKeyState(17)&0x8000)==0,"Ctrl initially up");
            Verify(SendInput(1,new[]{ctrl},size)==1,"test Ctrl down");
            try
            {
                Pump(650);
                guard(surface);
                Verify((Native.GetAsyncKeyState(17)&0x8000)!=0,"long hold before right click");
                Verify(SendInput(2,right,size)==2,"right click with Ctrl held");
                Pump(120);
                Verify(wheel.Visible,"opens with Ctrl held");
                Application.RaiseIdle(EventArgs.Empty);
                // SendInput doesn't auto-repeat like a hardware key. Reproduce its
                // repeat messages on the test wheel only, with the previous-state bit.
                for(int n=0;n<12;n++)
                {
                    PostMessage(wheel.Handle,0x100,(IntPtr)17,(IntPtr)0x401d0001);
                    Pump(32);
                    Verify(wheel.Visible,"held Ctrl repeat "+(n+1)+" must not dismiss");
                }
                wheel.Location=p-new Size(wheel.Width/2,wheel.Height/2);
                Pump(60);
                guard(wheel);
                Rectangle before=wheel.Bounds;
                Verify(SendInput(2,right,size)==2,"second right click while still held");
                Pump(100);
                Verify(wheel.Visible && before==wheel.Bounds,"repeat right while holding Ctrl");
            }
            finally
            {
                Verify(SendInput(1,new[]{release},size)==1,"release test Ctrl");
                Pump(100);
            }
            Verify(wheel.Visible,"Ctrl release keeps wheel open");
            PostMessage(wheel.Handle,0x100,(IntPtr)17,(IntPtr)0x001d0001);
            Pump(80);
            Verify(!wheel.Visible,"fresh Ctrl press closes wheel");
            Console.WriteLine("Held Ctrl, repeats, second right click, release and fresh press: OK");
        }
    }
    static void Dismissal(Icon icon)
    {
        Application.EnableVisualStyles();
        using(var wheel=new WheelForm(icon))
        using(var hook=new MouseTrigger(wheel.Handle))
        {
            int failures=0;
            var area=Screen.PrimaryScreen.WorkingArea;
            var origin=new Point(area.Left+area.Width/2,area.Top+area.Height/2);
            Action open=delegate {
                wheel.Open(origin, new List<WindowEntry> {new WindowEntry(IntPtr.Zero,0,"Test",false)});
                Pump(40);
            };
            open();
            var inside=new Point(wheel.Width/2,wheel.Height/7);
            Mouse(wheel,0x200,inside,0);
            SendMessage(wheel.Handle,0x101,(IntPtr)17,IntPtr.Zero);
            Verify(wheel.Visible,"moving and releasing trigger keys keeps wheel open");
            var original=wheel.Bounds;
            foreach(var point in new[]{inside,new Point(wheel.Width/2,wheel.Height/2)})
            {
                Mouse(wheel,0x204,point,2);
                Mouse(wheel,0x205,point,0);
                Mouse(wheel,0x206,point,2);
                Mouse(wheel,0x205,point,0);
                Verify(wheel.Visible && wheel.Bounds==original,"right click and double click inside stay open");
                var screen=wheel.PointToScreen(point);
                SendMessage(wheel.Handle,MouseTrigger.OpenMessage,(IntPtr)screen.X,(IntPtr)screen.Y);
                Verify(wheel.Visible && wheel.Bounds==original,"queued Ctrl + right does not reposition");
            }
            Mouse(wheel,0x204,new Point(2,2),2);
            Verify(!wheel.Visible,"outside right click dismisses");
            Console.WriteLine("OK: right clicks in hub, sector and outside");
            wheel.Cancel();
            foreach (Keys key in new[] {Keys.ControlKey,Keys.LControlKey,Keys.RControlKey})
            {
                wheel.Open(origin,new List<WindowEntry>(),true);
                for(int i=0;i<40;++i)
                    SendMessage(wheel.Handle,0x100,(IntPtr)key,(IntPtr)0x401d0001);
                Verify(wheel.Visible,"repeated Ctrl never closes the shortcut wheel");
                SendMessage(wheel.Handle,0x101,(IntPtr)key,IntPtr.Zero);
                Verify(wheel.Visible,"release alone still keeps the wheel");
                SendMessage(wheel.Handle,0x100,(IntPtr)key,IntPtr.Zero);
                Verify(!wheel.Visible,"Ctrl pressed after release closes");
            }
            wheel.Open(origin,new List<WindowEntry>(),true);
            SendMessage(wheel.Handle,0x100,(IntPtr)17,(IntPtr)0x401d0001);
            SendMessage(wheel.Handle,0x100,(IntPtr)65,IntPtr.Zero);
            Verify(!wheel.Visible,"another key closes even during a hold");
            Verify((Native.GetAsyncKeyState(17)&0x8000)==0,"fast-release check needs Ctrl released");
            wheel.Open(origin,new List<WindowEntry>(),true);
            Application.RaiseIdle(EventArgs.Empty);
            Verify(wheel.Visible,"release before activation leaves wheel open");
            SendMessage(wheel.Handle,0x100,(IntPtr)17,IntPtr.Zero);
            Verify(!wheel.Visible,"fresh Ctrl works even if key-up went to the previous window");
            Console.WriteLine("OK: left/right Ctrl, release before focus, other key during hold");
            Action<int,int,string> test=delegate(int msg,int key,string name) {
                open();
                if(msg<0x200) PostMessage(wheel.Handle,msg,(IntPtr)key,IntPtr.Zero);
                else Mouse(wheel,msg,inside,key);
                Pump(50);
                Console.WriteLine((wheel.Visible?"FAIL: ":"OK: ")+name);
                if(wheel.Visible) { ++failures; wheel.Cancel(); }
            };
            test(0x100,65,"typing");
            test(0x100,17,"Ctrl without shortcut");
            test(0x100,16,"modifier");
            test(0x104,18,"system key");
            test(0x207,16,"middle button");
            test(0x20b,1<<16,"side button");
            test(0x20a,120<<16,"vertical wheel");
            test(0x20e,-120<<16,"horizontal wheel");
            Verify(failures==0,"dismiss on other input");
        }
    }
    static void Desktop(Icon icon, bool checkChord)
    {
        Application.EnableVisualStyles();
        using (var a = new Form { Text="WindowWheel QA A", Size=new Size(330,180), Icon=icon })
        using (var b = new Form { Text="WindowWheel QA B", Size=new Size(330,180), Icon=icon })
        using (var wheel = new WheelForm(icon))
        using (var hook = new MouseTrigger(wheel.Handle))
        {
            a.Show(); b.Show(); Pump(60);
            b.WindowState=FormWindowState.Minimized;
            Pump(230);
            var entries=OwnEntries(a,b);
            Verify(entries.Count==2,"two real top-level windows from one app");
            Verify(entries[1].Minimized,"minimized included");
            Verify(entries[0].Image.Width>=16,"read native icon");
            uint ownPid=entries[0].Pid;
            Verify(!WindowEntry.Collect(ownPid).Any(x=>x.Pid==ownPid),"exclude own process");
            var area=Screen.PrimaryScreen.WorkingArea;
            Point origin=new Point(area.Left+area.Width/2,area.Top+area.Height/2);
            wheel.Open(origin,entries);
            Pump(80);
            Verify(wheel.Visible,"open remains visible without held keys");
            Verify(!WindowEntry.Collect(0).Any(x=>x.Handle==wheel.Handle),"wheel is not a task window");
            using(var preview=new Preview())
            {
                preview.Set(wheel.Handle,entries[0],new Rectangle(80,80,120,80));
                Console.WriteLine("DWM preview registration: "+preview.Available);
            }
            int d=wheel.ClientSize.Width;
            Point lower = new Point(d/2,d*85/100);
            Mouse(wheel,0x200,lower,0);
            Mouse(wheel,0x201,lower,1);
            Mouse(wheel,0x202,lower,0);
            Pump(300);
            Verify(!wheel.Visible,"click hides wheel");
            Verify(!Native.IsIconic(b.Handle),"restore minimized");
            Verify(Native.GetForegroundWindow()==b.Handle,"target foreground");
            Console.WriteLine("Switch and restore: OK");
            wheel.Open(origin,OwnEntries(a,b),true);
            SendMessage(wheel.Handle,0x100,(IntPtr)17,(IntPtr)0x401d0001);
            var upper=new Point(d/2,d/7);
            Mouse(wheel,0x200,upper,8);
            Mouse(wheel,0x201,upper,9);
            Mouse(wheel,0x202,upper,8);
            Pump(100);
            Verify(!wheel.Visible && Native.GetForegroundWindow()==a.Handle,"switch by left click with Ctrl held");
            Console.WriteLine("Ctrl + left click on a sector: OK");
            wheel.Open(origin,OwnEntries(a,b));
            Pump(60);
            PostMessage(wheel.Handle,0x100,(IntPtr)27,IntPtr.Zero);
            Pump(60);
            Verify(!wheel.Visible && !wheel.IsDisposed,"Esc dismisses and keeps resident");
            wheel.Open(origin,OwnEntries(a,b));
            SendMessage(wheel.Handle,0x112,(IntPtr)0xf060,IntPtr.Zero);
            Verify(!wheel.Visible && !wheel.IsDisposed,"Alt+F4 dismisses and keeps resident");
            var multi=Enumerable.Range(0,25).Select(i=>new WindowEntry(i==24?a.Handle:b.Handle,ownPid,"Test "+i,false)).ToList();
            wheel.Open(origin,multi);
            d=wheel.Width;
            var pt=new Point(d/2,d/7);
            var pageLayout=new WheelLayout(25,0,origin,area,96*d/656f);
            foreach(int direction in new[]{1,-1,1})
            {
                Rectangle button=pageLayout.PageButton(direction);
                Point center=new Point(button.X+button.Width/2,button.Y+button.Height/2);
                Mouse(wheel,0x200,center,0);
                Mouse(wheel,0x201,center,1);
                Mouse(wheel,0x202,center,0);
                Verify(wheel.Visible,"paging keeps wheel open");
            }
            Mouse(wheel,0x201,pt,1);
            Mouse(wheel,0x202,pt,0);
            Pump(100);
            Verify(!wheel.Visible && Native.GetForegroundWindow()==a.Handle,"select window 25 after clicking page arrows");
            wheel.Open(origin,OwnEntries(a,b));
            Mouse(wheel,0x201,new Point(-10,-10),1);
            Mouse(wheel,0x202,new Point(-10,-10),0);
            Verify(!wheel.Visible,"cancel outside");
            wheel.Open(origin,OwnEntries(a,b));
            var stale=OwnEntries(a,b)[1];
            b.Close(); Pump(40);
            Verify(!stale.Activate(),"closed window ignored");
            wheel.Cancel();
            a.Close();
            if(checkChord) CheckChord(wheel);
            CrossProcess(wheel,origin);
        }
    }
    [STAThread] static int Main(string[] args)
    {
        try
        {
            if(args.Contains("--target")) { Target(); return 0; }
            using (Icon icon=Icon.ExtractAssociatedIcon(Path.GetFullPath("WindowWheel.exe")))
            {
                if(args.Contains("--settings")) { SettingsDialog(icon); return 0; }
                if(args.Contains("--switch")) { SwitchChecks(icon); return 0; }
                if(args.Contains("--interaction")) { Interaction(icon); return 0; }
                if(args.Contains("--dismiss")) { Dismissal(icon); return 0; }
                if(args.Contains("--hold")) { HeldControl(icon); return 0; }
                Geometry();
                SettingsChecks();
                CenterLogo();
                Render();
                if (args.Contains("--desktop")) Desktop(icon,args.Contains("--chord"));
            }
            Console.WriteLine("PASS: "+assertions+" checks");
            return 0;
        }
        catch (Exception e) { Console.WriteLine(e); return 1; }
    }
}
