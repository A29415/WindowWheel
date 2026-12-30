using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WindowWheel;

internal static partial class Checks
{
    static void SettingsChecks()
    {
        Verify(ShortcutActivation.Identify(@"C:\A\Weixin.exe") == ShortcutActivation.Client.WeChat &&
               ShortcutActivation.Identify(@"C:\A\WECHAT.EXE") == ShortcutActivation.Client.WeChat &&
               ShortcutActivation.Identify(@"C:\B\qq.exe") == ShortcutActivation.Client.QQ &&
               ShortcutActivation.Identify(@"C:\C\WXWork.exe") == ShortcutActivation.Client.WeCom, "known messenger targets");
        Verify(ShortcutActivation.Identify("WeChatAppEx.exe") == ShortcutActivation.Client.Other &&
               ShortcutActivation.Identify("浏览器.exe") == ShortcutActivation.Client.Other, "generic handling for other programs");
        var wx = ShortcutActivation.Client.WeChat;
        Verify(ShortcutActivation.CanReuse(@"C:\app.exe", "") &&
            ShortcutActivation.CanReuse(@"C:\Weixin.exe", "--scene=desktop") &&
            ShortcutActivation.CanReuse(@"C:\Weixin.exe", "--scene=startmenu"), "ordinary shortcut and Weixin sources");
        Verify(!ShortcutActivation.CanReuse(@"C:\app.exe", "--scene=desktop") &&
            !ShortcutActivation.CanReuse(@"C:\Weixin.exe", "--scene=desktop --other") &&
            !ShortcutActivation.CanReuse(@"C:\app.exe", "https://example.com") &&
            !ShortcutActivation.CanReuse(@"C:\app.exe", @"""D:\A B\file.txt""") &&
            !ShortcutActivation.CanReuse(@"C:\file.txt", ""), "preserve explicit actions and non-application links");
        Verify(TrayActivation.IsIconName(wx, "微信") && TrayActivation.IsIconName(wx, "WeChat (2)") &&
            TrayActivation.IsIconName(wx, "Weixin") && TrayActivation.IsIconName(wx, "微信（3）"), "WeChat tray names");
        Verify(!TrayActivation.IsIconName(wx, "企业微信") && !TrayActivation.IsIconName(wx, "微信开发者工具") &&
            !TrayActivation.IsIconName(wx, "WeChat Work") && !TrayActivation.IsIconName(wx, "显示隐藏的图标") &&
            !TrayActivation.IsIconName(wx, null), "reject unrelated tray buttons");
        var qq = ShortcutActivation.Client.QQ;
        Verify(TrayActivation.IsIconName(qq, "QQ: example") && TrayActivation.IsIconName(qq, "QQ") &&
            TrayActivation.IsIconName(qq, "腾讯QQ（1）"), "QQ tray names");
        Verify(!TrayActivation.IsIconName(qq, "QQ音乐") && !TrayActivation.IsIconName(qq, "QQ浏览器") &&
            !TrayActivation.IsIconName(qq, "微信") && !TrayActivation.IsIconName(wx, "QQ"), "match only the requested client");
        Verify(ShortcutActivation.Rank(wx,"Qt51514QWindowIcon","微信",859,616,0x40000,false)>0, "Weixin tray window");
        Verify(ShortcutActivation.Rank(wx,"WeChatMainWndForPC","",160,28,0,true)>0, "classic WeChat");
        Verify(ShortcutActivation.Rank(wx,"Qt51514QWindowIcon","Weixin",176,199,0x40000,false)==0 &&
               ShortcutActivation.Rank(wx,"WeChatLoginWndForPC","微信",600,800,0x40000,false)==0 &&
               ShortcutActivation.Rank(wx,"Qt51514WxTrayIconMessageWindowClass","",1440,759,0,false)==0, "skip login and helper windows");
        Verify(ShortcutActivation.Rank(ShortcutActivation.Client.WeCom,"WeWorkWindow","企业微信",1126,760,0,false)>0 &&
               ShortcutActivation.Rank(ShortcutActivation.Client.WeCom,"BrowserWindow","",600,720,0,false)==0, "WeCom main window only");
        Verify(ShortcutActivation.Rank(ShortcutActivation.Client.QQ,"Chrome_WidgetWin_1","QQ",953,614,0,false)>0 &&
               ShortcutActivation.Rank(ShortcutActivation.Client.QQ,"Chrome_WidgetWin_1","QQ",72,59,0,false)==0 &&
               ShortcutActivation.Rank(ShortcutActivation.Client.QQ,"Chrome_WidgetWin_1","QQ",160,28,0,true)>0, "QQ normal, auxiliary and minimized");
        var area = new Rectangle(-1400, 0, 1400, 720);
        var sample = new WheelLayout(9, 0, Point.Empty, area, 96, new RingOptions(6,10));
        Verify(sample.InnerCount == 6 && sample.Count - sample.InnerCount == 3, "fill 6 before entering outer ring");
        var last = new WheelLayout(17, 1, Point.Empty, area, 96, new RingOptions(6,10));
        Verify(last.Pages == 2 && last.First == 16 && last.InnerCount == 1 && !last.DoubleRing, "17th starts new page");

        for (int a = 1; a <= RingOptions.MaxInner; a++)
        for (int b = 0; b <= RingOptions.MaxOuter; b++)
        {
            var rings = new RingOptions(a,b);
            foreach(int total in new[]{0,a,a+1,a+b,a+b+1,2*(a+b)+1})
            {
                var first = new WheelLayout(total,0,Point.Empty,area,144,rings);
                Verify(first.Pages == Math.Max(1, (int)Math.Ceiling((double)total/(a+b))), "page count");
                int seen = 0;
                for (int page=0;page<first.Pages;page++)
                {
                    var w = new WheelLayout(total,page,Point.Empty,area,144,rings);
                    var cards = new WheelLayout(total,page,Point.Empty,area,144,rings,true);
                    Verify(cards.Total == total && cards.First == seen && cards.Count == w.Count && cards.Pages == w.Pages,
                        "shortcut total and paging match windows");
                    Verify(w.First == seen && w.InnerCount == Math.Min(w.Count,a) && w.Count-w.InnerCount <= b,"ring limits");
                    Verify(w.Bounds == first.Bounds && first.PageButton(1) == w.PageButton(1),"pager stays put");
                    for (int i=0;i<w.Count;i++)
                    {
                        var s = w.GetSector(seen);
                        var mid = Point.Round(w.Polar((s.Min+s.Max)/2,s.Angle));
                        Verify(w.Hit(mid) == seen && (i < a ? s.Min == w.Hub : s.Min == w.Split),"sector ordering and hits");
                        RectangleF box = cards.Card(seen);
                        Verify(cards.Hit(mid) == seen && cards.Hit(Point.Ceiling(box.Location)) == -1,
                            "rounded card center selects and clipped corner misses");
                        Verify(box.Width > 0 && box.Width * 1.28 < s.Max - s.Min &&
                            (s.Arc == 360 || box.Width * 1.28 < (s.Min+s.Max)*Math.Sin(s.Arc*Math.PI/360)),
                            "cards clear both ring edges and neighbors");
                        seen++;
                    }
                }
                Verify(seen == total, "every item accounted for");
            }
        }

        var dir = Path.GetFullPath("build");
        var path = Path.Combine(dir, Guid.NewGuid().ToString("N") + ".xml");
        var exe = new AppShortcut(Path.GetFullPath("WindowWheel.exe"), "快捷方式 & 测试");
        var missing = new AppShortcut(path + ".lnk");
        try
        {
            var defaults = WheelSettings.Load(path);
            Verify(!defaults.UseShortcuts && defaults.Rings.Inner == 8 && defaults.Rings.Outer == 16 &&
                defaults.Theme == WheelTheme.Light,"first launch defaults");
            new WheelSettings(new RingOptions(6,10),true,new[]{missing,exe}).Save(path);
            var loaded = WheelSettings.Load(path);
            Verify(loaded.UseShortcuts && loaded.Rings.Inner == 6 && loaded.Rings.Outer == 10 &&
                loaded.Theme == WheelTheme.Light,"load light shortcut wheel");
            var items = loaded.Entries(0, loaded.UseShortcuts);
            try
            {
                Verify(items.Count == 2 && items[1].Title == exe.Name && items[0].Shortcut.FilePath == missing.FilePath,"custom order and labels");
                Verify(!items[0].Shortcut.Launch() && items[0].Image.Width > 0, "missing link handled");
                Verify(items[1].Image.Width > 0 && items[1].Handle == IntPtr.Zero, "shortcut icon without window");
                using (var image = new Bitmap(656,656))
                using (var g = Graphics.FromImage(image))
                    WheelPainter.Draw(g,new WheelLayout(2,0,Point.Empty,area,96,new RingOptions(1,1),true),items,1,false,0,loaded.Theme);
            }
            finally { foreach (var item in items) item.Dispose(); }
            new WheelSettings(new RingOptions(4,0),false,loaded.Shortcuts,theme:WheelTheme.Dark).Save(path);
            loaded = WheelSettings.Load(path);
            Verify(!loaded.UseShortcuts && loaded.Shortcuts[1].Name == exe.Name && loaded.Rings.Outer == 0 &&
                loaded.Theme == WheelTheme.Dark,"load dark window wheel and preserve list");
            File.WriteAllText(path, "<WindowWheel inner='5' outer='4' useShortcuts='true'><Shortcut path='C:\\example.exe' name='示例'/></WindowWheel>");
            var old = WheelSettings.Load(path);
            Verify(old.Theme == WheelTheme.Dark && old.Hotkeys.OpenLabel == "Ctrl + 鼠标右键" &&
                old.UseShortcuts && old.Shortcuts.Single().Name == "示例", "v1.4.0 migration");
            var custom = new WheelHotkeys(Keys.Control | Keys.Alt, Keys.XButton2);
            new WheelSettings(old.Rings, true, old.Shortcuts, custom).Save(path);
            Verify(!File.ReadAllText(path).Contains("switch="), "no longer saving a switch key");
            File.WriteAllText(path, File.ReadAllText(path).Replace("<Hotkeys ", "<Hotkeys switch='Tab' "));
            var updated = WheelSettings.Load(path);
            Verify(updated.Hotkeys.OpenLabel == "Ctrl + Alt + 鼠标侧键 2" &&
                updated.UseShortcuts && updated.Rings.Inner == 5 && updated.Shortcuts.Single().Name == "示例", "persist shortcuts and hotkeys");
            File.WriteAllText(path, File.ReadAllText(path).Replace("XButton2", "LButton"));
            var repaired = WheelSettings.Load(path);
            Verify(repaired.Hotkeys.OpenKey == Keys.RButton && repaired.Shortcuts.Count == 1 && repaired.UseShortcuts,
                "bad binding does not remove shortcuts");
            File.WriteAllText(path, "<WindowWheel inner='0' outer='12' useShortcuts='false'/>");
            try { WheelSettings.Load(path); Verify(false,"invalid capacity rejected"); }
            catch (ArgumentOutOfRangeException) { }
        }
        finally { File.Delete(path); }
    }

    static T SettingControl<T>(Form form, string name) where T : Control
    {
        return form.Controls.Cast<Control>().SelectMany(c => c.Controls.Cast<Control>())
            .OfType<T>().Single(c => (c.AccessibleName ?? c.Text) == name);
    }

    static void SettingsDialog(Icon icon)
    {
        Application.EnableVisualStyles();
        WheelSettings original = new WheelSettings(), saved = null;
        foreach (bool cancel in new[]{true,false})
        using (var form = new SettingsForm(icon,original,new List<WindowEntry>()))
        {
            form.Apply += value => saved = value;
            form.ShowInTaskbar = false;
            form.Opacity = 0;
            form.ShowFromTray();
            Pump(50);
            Verify(form.Visible && Native.IsWindowVisible(form.Handle), "first settings click shows a native window");
            var version = SettingControl<Label>(form, "当前版本");
            Verify(version.Visible && version.Text == "v" + typeof(SettingsForm).Assembly.GetName().Version.ToString(3),
                "settings version comes from the application assembly");
            form.WindowState = FormWindowState.Minimized;
            form.ShowFromTray();
            Pump(50);
            Verify(form.WindowState == FormWindowState.Normal && Native.IsWindowVisible(form.Handle),
                "restoring existing settings after minimizing");
            var light = SettingControl<RadioButton>(form,"浅色");
            var dark = SettingControl<RadioButton>(form,"深色");
            var defaultWindows = SettingControl<RadioButton>(form,"默认轮盘 · 已打开的窗口");
            var defaultShortcuts = SettingControl<RadioButton>(form,"默认轮盘 · 自定义快捷方式");
            var defaultHint = SettingControl<Label>(form,"默认轮盘提示");
            var save = (Button)form.AcceptButton;
            Verify(defaultWindows.Checked && !defaultShortcuts.Checked, "default starts on windows");
            Verify(light.Checked && !dark.Checked,"show current wheel theme");
            dark.Checked = true;
            Verify(SettingControl<RadioButton>(form,"已打开的窗口").Checked && !light.Checked,"theme does not change mode");
            SettingControl<RadioButton>(form,"自定义快捷方式").Checked = true;
            Verify(dark.Checked,"mode does not change theme");
            Verify(defaultWindows.Checked && save.Enabled, "editing an empty shortcut list permits saving window default");
            defaultShortcuts.Checked = true;
            Verify(!save.Enabled && defaultHint.Text.Contains("添加"), "empty default shortcut list explains why save is disabled");
            SettingControl<RadioButton>(form,"已打开的窗口").Checked = true;
            Verify(defaultShortcuts.Checked && !save.Enabled, "previewing windows cannot bypass default validation");
            defaultWindows.Checked = true;
            Verify(save.Enabled && !defaultHint.Text.Contains("添加"), "selecting windows clears default validation");
            SettingControl<RadioButton>(form,"自定义快捷方式").Checked = true;
            string exe = Path.GetFullPath("WindowWheel.exe");
            form.AddFiles(new[]{exe,Application.ExecutablePath,exe});
            var list = SettingControl<ListBox>(form,"轮盘项目");
            Verify(list.Items.Count == 2 && list.SelectedIndex == 0 && list.Visible, "add and deduplicate");
            SettingControl<Button>(form,"下移").PerformClick();
            Verify(list.SelectedIndex == 1 && (string)list.Items[1] == "WindowWheel", "reorder");
            SettingControl<Button>(form,"移除").PerformClick();
            Verify(list.Items.Count == 1 && File.Exists(exe), "remove entry only");
            form.AddFiles(new[]{exe});
            SettingControl<NumericUpDown>(form,"内圈数量").Value = 1;
            SettingControl<NumericUpDown>(form,"外圈数量").Value = 0;
            SettingControl<Button>(form,"上一页").PerformClick();
            Verify(list.SelectedIndex == 0,"preview page switch");
            SettingControl<RadioButton>(form,"已打开的窗口").Checked = true;
            Verify(list.Items.Count == 0,"window mode excludes shortcuts");
            SettingControl<RadioButton>(form,"自定义快捷方式").Checked = true;
            Verify(list.Items.Count == 2,"recover manual list");
            SettingControl<NumericUpDown>(form,"内圈数量").Value = 6;
            SettingControl<NumericUpDown>(form,"外圈数量").Value = 10;
            var field = SettingControl<HotkeyRecorder>(form, "打开轮盘快捷键");
            var feedback = SettingControl<Label>(form, "快捷键检测结果");
            Verify(field.Text == "Ctrl + 鼠标右键" && feedback.Text.Contains("无法自动检测"), "default mouse gesture");
            bool recording = false;
            form.RecordingChanged += value => recording = value;
            var point = new Point(field.Width/2, field.Height/2);
            int location = (point.Y << 16) | point.X;
            SendMessage(field.Handle, 0x201, (IntPtr)1, (IntPtr)location);
            SendMessage(field.Handle, 0x202, IntPtr.Zero, (IntPtr)location);
            Verify(field.Recording && recording && !((Button)form.AcceptButton).Enabled, "recording suspends current binding");
            field.QueueKey(Keys.LMenu,false,Keys.None);
            Pump(25);
            Verify(field.Text == "Alt + …", "show pressed modifiers");
            field.RecordMouse(Keys.MButton, Keys.Alt);
            Verify(!recording && field.Text == "Alt + 鼠标中键" && field.CanSave, "mouse combination");
            field.BeginRecording();
            field.QueueKey(Keys.Escape,false,Keys.None);
            Pump(25);
            Verify(field.Text == "Alt + 鼠标中键" && !recording, "escape restores previous input without closing settings");
            SettingControl<Button>(form, "恢复默认快捷键").PerformClick();
            Verify(field.Text == "Ctrl + 鼠标右键" &&
                list.Items.Count == 2 && SettingControl<NumericUpDown>(form,"内圈数量").Value == 6,"restore only hotkeys");
            var wanted = new WheelHotkeys(Keys.Control | Keys.Alt | Keys.Shift, Keys.F8);
            field.BeginRecording();
            field.QueueKey(Keys.F12,false,Keys.Control);
            field.QueueKey(Keys.F12,true,Keys.None);
            Pump(25);
            Verify(field.Error != null && !field.CanSave, "reserved key blocked");
            Verify(wanted.Register(form.Handle, 25) == null, "reserve a test combination outside recorder");
            try
            {
                Verify(wanted.CheckConflict(field.Handle, wanted) == null, "previously registered self not a conflict");
                Verify(field.QueueKey(wanted.OpenKey,false,wanted.Modifiers), "intercept existing global shortcut");
                Verify(field.QueueKey(wanted.OpenKey,true,Keys.None), "intercept corresponding key-up");
                Pump(25);
                Verify(field.Error != null && feedback.Text == field.Error && feedback.ForeColor.R > 170 && !((Button)form.AcceptButton).Enabled,
                    "occupied global combination rejected immediately");
            }
            finally { WheelHotkeys.UnregisterHotKey(form.Handle, 25); }
            field.QueueKey(wanted.OpenKey,false,wanted.Modifiers);
            field.QueueKey(wanted.OpenKey,false,wanted.Modifiers);
            field.QueueKey(Keys.LControlKey,true,wanted.Modifiers);
            field.QueueKey(wanted.OpenKey,true,Keys.None);
            Pump(25);
            Verify(!recording && field.CanSave && field.Text == wanted.OpenLabel &&
                ((Button)form.AcceptButton).Enabled, "retry after conflict");
            Verify(wanted.CheckConflict(form.Handle, original.Hotkeys) == null, "probe released before save");
            Verify(defaultWindows.Checked && SettingControl<RadioButton>(form,"自定义快捷方式").Checked,
                "editing, paging and recording leave the default alone");
            if (cancel) defaultShortcuts.Checked = true;
            if (cancel) form.CancelButton.PerformClick(); else form.AcceptButton.PerformClick();
            Verify(original.Theme == WheelTheme.Light && original.Shortcuts.Count == 0 && !original.UseShortcuts &&
                original.Hotkeys.OpenKey == Keys.RButton, "isolate pending changes");
            Verify(cancel ? saved == null : !saved.UseShortcuts && saved.Rings.Inner == 6 && saved.Rings.Outer == 10 &&
                saved.Theme == WheelTheme.Dark && saved.Hotkeys.SameAs(wanted) &&
                saved.Shortcuts[1].FilePath == exe,"cancel or apply dialog");
        }
        // Persist the result of saving directly from the shortcut editor and check both directions.
        var path = Path.GetFullPath("build/default-" + Guid.NewGuid().ToString("N") + ".xml");
        try
        {
            saved.Save(path);
            foreach (bool start in new[]{false,true})
            {
                var loaded = WheelSettings.Load(path);
                Verify(loaded.UseShortcuts == start && loaded.Shortcuts.Count == 2, "default restored independently of last editor");
                using (var form = new SettingsForm(icon,loaded,new List<WindowEntry>()))
                {
                    form.Apply += value => value.Save(path);
                    form.ShowInTaskbar = false;
                    form.Opacity = 0;
                    form.ShowFromTray();
                    var manual = SettingControl<RadioButton>(form,"默认轮盘 · 自定义快捷方式");
                    var list = SettingControl<ListBox>(form,"轮盘项目");
                    Verify(manual.Checked == start, "dialog loads saved default");
                    SettingControl<RadioButton>(form,"已打开的窗口").Checked = true;
                    manual.Checked = true;
                    Verify(list.Items.Count == 0 && ((Button)form.AcceptButton).Enabled, "changing default leaves editor on windows");
                    if (start)
                    {
                        SettingControl<RadioButton>(form,"自定义快捷方式").Checked = true;
                        var remove = SettingControl<Button>(form,"移除");
                        remove.PerformClick();
                        remove.PerformClick();
                        Verify(!((Button)form.AcceptButton).Enabled && manual.Checked, "removing final default shortcut needs a decision");
                        SettingControl<RadioButton>(form,"默认轮盘 · 已打开的窗口").Checked = true;
                        Verify(SettingControl<RadioButton>(form,"自定义快捷方式").Checked && ((Button)form.AcceptButton).Enabled,
                            "can save empty editor with windows as default");
                    }
                    form.AcceptButton.PerformClick();
                }
            }
            var empty = WheelSettings.Load(path);
            Verify(!empty.UseShortcuts && empty.Shortcuts.Count == 0, "explicitly changed default and cleared list");
        }
        finally { File.Delete(path); }
        Console.WriteLine("PASS settings dialog: " + assertions + " checks");
    }
}
