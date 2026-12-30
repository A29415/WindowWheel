using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WindowWheel;

internal static partial class Checks
{
    static void CheckHotkeys()
    {
        bool open;
        var chord = new Chord();
        var defaults = new WheelHotkeys();
        Verify(!chord.Consume(Chord.RightDown, Keys.RButton, Keys.None, defaults, out open) && !open, "normal click");
        Verify(!chord.Consume(Chord.RightUp, Keys.RButton, Keys.Control, defaults, out open), "Ctrl pressed late");
        Verify(!chord.Consume(0x200, Chord.Button(0x200, 0), Keys.Control, defaults, out open), "movement");
        Verify(Chord.Button(0x20b, 3) == Keys.None, "unknown side button ignored");
        int[] down = { 0x204, 0x207, 0x20b, 0x20b };
        foreach (var mods in WheelHotkeys.ModifiersList)
        for (int i = 0; i < down.Length; i++)
        {
            int msg = down[i];
            var button = Chord.Button(msg, i-1);
            Verify(button == WheelHotkeys.MouseKeys[i] && Chord.Button(msg+1, i-1) == button, "pair button messages");
            var keys = new WheelHotkeys(mods, button);
            Verify(!chord.Consume(msg, button, mods ^ Keys.Alt, keys, out open) && !open, "exact modifiers required");
            Verify(chord.Consume(msg, button, mods, keys, out open) && open, "configured mouse gesture");
            Keys other = WheelHotkeys.MouseKeys[(i+1)%4];
            Verify(!chord.Consume(down[(i+1)%4]+1, other, mods, keys, out open), "unrelated mouse up passes");
            Verify(chord.Consume(msg+1, button, Keys.None, defaults, out open) && !open, "release after config or modifier change");
            Verify(!chord.Consume(msg+1, button, mods, keys, out open), "no stuck button");
            Verify(chord.Consume(msg, button, mods, keys, out open) &&
                chord.Consume(msg+1, button, mods, keys, out open) && !open, "mouse up first");
        }
        var keyboard = new WheelHotkeys(Keys.Shift | Keys.Control, Keys.F7, Keys.Space);
        Verify(!keyboard.IsMouse && keyboard.RegistrationFlags == 0x4006, "keyboard registration flags");
        Verify(!chord.Consume(Chord.RightDown, Keys.RButton, Keys.Control, keyboard, out open), "old activation removed");
    }

    static void SwitchChecks(Icon icon)
    {
        var area = Screen.PrimaryScreen.WorkingArea;
        var origin = new Point(area.Left + area.Width / 2, area.Top + area.Height / 2);
        var links = Enumerable.Range(1,4).Select(i => new AppShortcut(Path.GetFullPath("build/missing-" + i + ".lnk"))).ToList();
        using (var wheel = new WheelForm(icon))
        using (var other = new WheelForm(icon))
        {
            Action clickCenter = delegate {
                Point p = new Point(wheel.Width/2, wheel.Height/2 - wheel.Height/20);
                Mouse(wheel, 0x200, p, 0);
                Mouse(wheel, 0x201, p, 1);
                Mouse(wheel, 0x202, p, 0);
            };
            foreach (bool start in new[]{false,true})
            {
                var settings = new WheelSettings(new RingOptions(1,1), start, links,
                    new WheelHotkeys(Keys.Control | Keys.Shift, Keys.MButton, Keys.Tab));
                wheel.Configure(settings);
                wheel.OpenAt(origin, true);
                Verify(wheel.ShowingShortcuts == start, "open with saved mode");
                clickCenter();
                Verify(wheel.Visible && wheel.ShowingShortcuts != start && wheel.Settings == settings &&
                    settings.UseShortcuts == start, "temporary center switch");
                foreach (Keys key in new[]{Keys.ControlKey, Keys.RShiftKey})
                {
                    SendMessage(wheel.Handle,0x100,(IntPtr)key,(IntPtr)0x40000001);
                    SendMessage(wheel.Handle,0x101,(IntPtr)key,IntPtr.Zero);
                }
                Verify(wheel.Visible, "held opening modifiers survive switch");
                PostMessage(wheel.Handle,0x100,(IntPtr)Keys.Tab,(IntPtr)1);
                Pump(60);
                Verify(wheel.Visible && wheel.ShowingShortcuts == start, "switch via Tab without dismissing");
                PostMessage(wheel.Handle,0x100,(IntPtr)Keys.Tab,(IntPtr)0x40000001);
                PostMessage(wheel.Handle,0x101,(IntPtr)Keys.Tab,IntPtr.Zero);
                Pump(40);
                Verify(wheel.Visible && wheel.ShowingShortcuts == start, "holding Tab does not switch repeatedly");
                clickCenter();
                SendMessage(wheel.Handle,0x100,(IntPtr)Keys.Escape,IntPtr.Zero);
                Verify(!wheel.Visible, "Esc after temporary switch");
                wheel.OpenAt(origin);
                Verify(wheel.Visible && wheel.ShowingShortcuts == start, "next opening restores default");
                wheel.Cancel();
            }
            wheel.Configure(new WheelSettings());
            wheel.Open(origin, new List<WindowEntry>());
            clickCenter();
            Verify(wheel.Visible && wheel.ShowingShortcuts, "empty shortcut list still supports switch");
            clickCenter();
            Verify(wheel.Visible && !wheel.ShowingShortcuts, "switch back from empty shortcut list");
            SendMessage(wheel.Handle, 0x100, (IntPtr)Keys.Tab, IntPtr.Zero);
            Verify(!wheel.Visible, "Tab still dismisses with defaults");

            // Navigate the temporary list, then switch back and forth. A click
            // must select the first page again and never execute during a drag.
            var paged = new WheelSettings(new RingOptions(1, 0), false, links);
            wheel.Configure(paged);
            wheel.OpenAt(origin);
            clickCenter();
            var w = new WheelLayout(4, 0, origin, area, 96 * wheel.Width / 472f, paged.Rings);
            var arrow = w.PageButton(1);
            var next = new Point(arrow.X + arrow.Width/2, arrow.Y + arrow.Height/2);
            string warning = null;
            wheel.Report += text => warning = text;
            Mouse(wheel, 0x201, next, 1);
            Mouse(wheel, 0x202, next, 0);
            Verify(wheel.Visible && wheel.ShowingShortcuts && warning == null, "pager does not switch mode");
            clickCenter();
            clickCenter();
            var sector = new Point(wheel.Width / 2, wheel.Height / 7);
            Mouse(wheel, 0x201, sector, 1);
            Mouse(wheel, 0x202, sector, 0);
            Verify(!wheel.Visible && warning != null && warning.Contains("missing-1"), "selection on temporary first page");
            warning = null;
            wheel.OpenAt(origin);
            Verify(!wheel.ShowingShortcuts, "default restored after selection");
            clickCenter();
            Mouse(wheel, 0x201, new Point(wheel.Width/2, wheel.Height/2), 1);
            Mouse(wheel, 0x202, sector, 0);
            Verify(!wheel.Visible && warning == null, "drag from switch does not launch");
            wheel.OpenAt(origin);
            var blank = new Point(wheel.Width/2, wheel.Height/2 + wheel.Height/10);
            Mouse(wheel, 0x201, blank, 1);
            Verify(!wheel.Visible, "blank hub space still cancels");

            var keys = new WheelSettings(null, true, links, new WheelHotkeys(Keys.Control | Keys.Shift | Keys.Alt, Keys.F9, Keys.Space));
            wheel.Configure(keys);
            bool saved = false;
            try { other.Configure(keys, () => saved = true); Verify(false, "in use binding rejected"); }
            catch (InvalidOperationException) { Verify(!saved && other.Settings.Hotkeys.IsMouse, "conflict leaves settings intact"); }
            SendMessage(wheel.Handle,0x312,(IntPtr)1,IntPtr.Zero);
            SendMessage(wheel.Handle,0x100,(IntPtr)Keys.F9,(IntPtr)0x40000001);
            SendMessage(wheel.Handle,0x101,(IntPtr)Keys.F9,IntPtr.Zero);
            Verify(wheel.Visible && wheel.ShowingShortcuts, "global keyboard opens and tolerates repeat");
            PostMessage(wheel.Handle,0x100,(IntPtr)Keys.Space,(IntPtr)1);
            PostMessage(wheel.Handle,0x101,(IntPtr)Keys.Space,IntPtr.Zero);
            Pump(60);
            Verify(wheel.Visible && !wheel.ShowingShortcuts, "character switch key does not dismiss");
            wheel.Cancel();
            wheel.Configure(new WheelSettings());
            try { other.Configure(keys, delegate { throw new IOException(); }); Verify(false, "save error expected"); }
            catch (IOException) { Verify(other.Settings.Hotkeys.IsMouse, "failed save rolls back registration"); }
            wheel.Configure(keys);
            Verify(wheel.Settings == keys, "binding released after change and rollback");
        }
        Console.WriteLine("PASS wheel switch and hotkeys: " + assertions + " checks");
    }
}
