using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace WindowWheel
{
    internal sealed class SettingsForm : Form
    {
        private static readonly Color Ink = Color.FromArgb(25, 41, 65);
        private static readonly Color Muted = Color.FromArgb(80, 100, 126);
        private static readonly Color Blue = Color.FromArgb(23, 98, 207);
        private static readonly Color Tint = Color.FromArgb(232, 242, 255);
        private static readonly Color Edge = Color.FromArgb(212, 224, 240);
        private readonly Font body = new Font("Microsoft YaHei UI", 9.5f);
        private readonly Font heading = new Font("Microsoft YaHei UI", 11, FontStyle.Bold);
        private readonly List<WindowEntry> windows, shortcuts;
        private readonly RadioButton shortcutTab, defaultShortcuts, darkTheme;
        private readonly NumericUpDown inner, outer;
        private readonly HotkeyRecorder recorder;
        private readonly ListBox list;
        private readonly Label help, capacity, pageText, empty, defaultHint;
        private readonly Button add, rename, up, down, remove, previous, next, save;
        private readonly Panel preview;
        private WheelLayout layout;
        private bool selecting;
        internal event Action<WheelSettings> Apply;
        internal event Action<bool> RecordingChanged;

        private sealed class Surface : Panel
        {
            internal Surface() { DoubleBuffered = true; ResizeRedraw = true; }
        }

        internal SettingsForm(Icon icon, WheelSettings settings, List<WindowEntry> openWindows)
        {
            windows = openWindows;
            shortcuts = settings.Shortcuts.Select(item => new WindowEntry(item)).ToList();
            SuspendLayout();
            Text = "WindowWheel 设置";
            Icon = icon;
            Font = body;
            ForeColor = Ink;
            BackColor = Color.FromArgb(244, 247, 252);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            AutoScroll = true;
            ClientSize = new Size(764, 658);
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;

            var header = Place(this, new Surface { BackColor = Color.White }, 0, 0, 764, 64);
            var logo = Place(header, new Surface(), 22, 14, 36, 36);
            logo.Paint += (s, e) => WheelLogo.Draw(e.Graphics, logo.ClientRectangle);
            TextAt(header, "轮盘设置", 69, 13, 78, 38, true);
            string version = typeof(SettingsForm).Assembly.GetName().Version.ToString(3);
            TextAt(header, "v" + version, 150, 15, 170, 36).AccessibleName = "当前版本";
            TextAt(header, "轮盘主题", 466, 14, 76, 36);
            var lightTheme = ThemeButton(header, false, 546);
            darkTheme = ThemeButton(header, true, 646);
            darkTheme.Checked = settings.Theme.IsDark;
            lightTheme.Checked = !settings.Theme.IsDark;

            var left = Place(this, new Surface { BackColor = Color.White }, 18, 76, 401, 370);
            TextAt(left, "轮盘内容管理", 18, 8, 265, 32, true);
            var windowTab = Mode(left, "已打开的窗口", 18);
            shortcutTab = Mode(left, "自定义快捷方式", 203);
            help = TextAt(left, "", 18, 83, 365, 30);
            list = Place(left, new ListBox {
                IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(249, 251, 254), AccessibleName = "轮盘项目", AllowDrop = true
            }, 18, 116, 365, 197);
            list.DrawItem += DrawRow;
            list.SelectedIndexChanged += delegate { if (!selecting) UpdatePage(SelectedPage()); };
            list.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (!shortcutTab.Checked || list.SelectedIndex < 0) return;
                if (e.KeyCode == Keys.F2) { RenameShortcut(); e.Handled = true; }
                if (e.KeyCode == Keys.Delete) { RemoveShortcut(); e.Handled = true; }
            };
            empty = TextAt(left, "", 19, 176, 363, 86);
            empty.TextAlign = ContentAlignment.MiddleCenter;
            empty.BackColor = list.BackColor;
            empty.BringToFront();
            empty.AllowDrop = true;
            foreach (Control target in new Control[] { list, empty })
            {
                target.DragEnter += delegate(object sender, DragEventArgs e) {
                    if (shortcutTab.Checked && e.Data.GetDataPresent(DataFormats.FileDrop))
                        e.Effect = DragDropEffects.Copy;
                };
                target.DragDrop += delegate(object sender, DragEventArgs e) {
                    if (shortcutTab.Checked && e.Data.GetDataPresent(DataFormats.FileDrop))
                        AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
                };
            }
            add = Command(left, "＋ 添加", 18, 322, 82, Browse);
            rename = Command(left, "重命名", 107, 322, 74, RenameShortcut);
            up = Command(left, "上移", 188, 322, 60, () => MoveShortcut(-1));
            down = Command(left, "下移", 255, 322, 60, () => MoveShortcut(1));
            remove = Command(left, "移除", 322, 322, 61, RemoveShortcut);

            var right = Place(this, new Surface { BackColor = Color.White }, 435, 76, 311, 370);
            TextAt(right, "每层数量", 18, 8, 108, 32, true);
            capacity = TextAt(right, "", 129, 8, 164, 32);
            capacity.TextAlign = ContentAlignment.MiddleRight;
            capacity.ForeColor = Blue;
            inner = Number(right, "内圈", 18, 1, RingOptions.MaxInner, settings.Rings.Inner);
            outer = Number(right, "外圈", 170, 0, RingOptions.MaxOuter, settings.Rings.Outer);
            TextAt(right, String.Format("内圈 1–{0} 优先排满，外圈 0–{1}（0 关闭）。",
                RingOptions.MaxInner, RingOptions.MaxOuter), 18, 80, 279, 28);
            preview = Place(right, new Surface { AccessibleName = "轮盘预览" }, 54, 110, 202, 202);
            preview.Paint += DrawPreview;
            darkTheme.CheckedChanged += delegate { preview.Invalidate(); };
            preview.MouseClick += delegate(object sender, MouseEventArgs e) {
                if (layout == null || e.Button != MouseButtons.Left) return;
                int index = layout.Hit(e.Location);
                if (index >= 0) list.SelectedIndex = index;
            };
            previous = Command(right, "上一页", 18, 322, 77, () => SelectPage(-1));
            next = Command(right, "下一页", 216, 322, 77, () => SelectPage(1));
            pageText = TextAt(right, "", 97, 322, 117, 34);
            pageText.TextAlign = ContentAlignment.MiddleCenter;

            var keys = Place(this, new Surface { BackColor = Color.White }, 18, 458, 728, 134);
            TextAt(keys, "快捷键", 18, 7, 96, 32, true);
            TextAt(keys, "点击录入框，按下组合键。按 Esc 取消录入。", 120, 7, 444, 32);
            TextAt(keys, "打开轮盘", 18, 47, 96, 30);
            recorder = Place(keys, new HotkeyRecorder(settings.Hotkeys), 120, 44, 279, 38);
            var feedback = TextAt(keys, "", 416, 40, 296, 46);
            feedback.AccessibleName = "快捷键检测结果";
            Command(keys, "恢复默认快捷键", 570, 6, 140, recorder.ResetBinding);

            // Only this radio group controls which wheel opens next time.
            TextAt(keys, "默认打开轮盘", 18, 89, 100, 32);
            var defaultWindows = DefaultOption(keys, "已打开的窗口", 120);
            defaultShortcuts = DefaultOption(keys, "自定义快捷方式", 260);
            defaultWindows.Checked = !settings.UseShortcuts;
            defaultShortcuts.Checked = settings.UseShortcuts;
            defaultHint = TextAt(keys, "", 416, 84, 296, 42);
            defaultHint.AccessibleName = "默认轮盘提示";

            Command(this, "恢复默认数量", 18, 605, 130, delegate {
                var defaults = new RingOptions();
                inner.Value = defaults.Inner;
                outer.Value = defaults.Outer;
            });
            var cancel = Command(this, "取消", 541, 605, 88, Close);
            save = Command(this, "保存设置", 641, 605, 105, SaveSettings);
            save.BackColor = Blue;
            save.ForeColor = Color.White;
            save.FlatAppearance.BorderColor = Blue;
            save.FlatAppearance.MouseOverBackColor = Color.FromArgb(15, 81, 181);
            save.FlatAppearance.MouseDownBackColor = Color.FromArgb(12, 66, 146);
            CancelButton = cancel;
            AcceptButton = save;
            Action refreshGesture = delegate {
                if (RecordingChanged != null) RecordingChanged(recorder.Recording);
                feedback.ForeColor = recorder.Error != null ? Color.FromArgb(187,40,58) :
                    recorder.Recording ? Blue : recorder.Value.IsMouse ? Muted : Color.FromArgb(15,118,82);
                feedback.Text = recorder.Error ?? (recorder.Recording ? "按住 Ctrl、Alt 或 Shift，再按键盘或鼠标键。" :
                    recorder.Value.IsMouse ? "鼠标组合无法自动检测其他软件的占用。" :
                    recorder.Value.SameAs(settings.Hotkeys) ? "已启用当前快捷键" : "未发现全局快捷键冲突");
                UpdateSaveButton();
            };
            recorder.Changed += refreshGesture;
            Deactivate += delegate { recorder.CancelRecording(); };
            refreshGesture();

            defaultShortcuts.CheckedChanged += delegate { UpdateSaveButton(); };
            shortcutTab.Checked = settings.UseShortcuts;
            windowTab.Checked = !settings.UseShortcuts;
            shortcutTab.CheckedChanged += delegate { RefreshItems(0); };
            inner.ValueChanged += delegate { UpdatePage(SelectedPage()); };
            outer.ValueChanged += delegate { UpdatePage(SelectedPage()); };
            ResumeLayout(true);
            RefreshItems(0);
        }

        internal void ShowFromTray()
        {
            if (!Visible) Show();
            // A hidden startup can override the first ShowWindow request. Apply
            // the normal state after creation, even on the first menu click.
            WindowState = FormWindowState.Normal;
            BringToFront();
            Activate();
            if (Native.GetForegroundWindow() != Handle && Enabled)
                Native.SetForegroundWindow(Handle);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            list.ItemHeight = Math.Max(24, list.Height / 5);
            MaximumSize = Screen.FromControl(this).WorkingArea.Size;
            UpdatePage(SelectedPage());
        }

        private static T Place<T>(Control parent, T control, int x, int y, int w, int h) where T : Control
        {
            control.Bounds = new Rectangle(x, y, w, h);
            parent.Controls.Add(control);
            return control;
        }

        private Label TextAt(Control parent, string text, int x, int y, int w, int h, bool bold = false)
        {
            return Place(parent, new Label { Text = text, Font = bold ? heading : Font,
                ForeColor = bold ? Ink : Muted, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false
            }, x, y, w, h);
        }

        private static RadioButton ThemeButton(Control parent, bool dark, int x)
        {
            var button = Mode(parent, dark ? "深色" : "浅色", x, 14, 95);
            button.Padding = new Padding(23,0,0,0);
            button.Paint += delegate(object sender, PaintEventArgs e) {
                var g = e.Graphics;
                var state = g.Save();
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(button.Width * .265f, button.Height * .5f);
                g.ScaleTransform(button.Height / 36f, button.Height / 36f);
                if (dark)
                {
                    using (var moon = new GraphicsPath())
                    using (var fill = new SolidBrush(Color.FromArgb(91,76,164)))
                    {
                        moon.AddBezier(3,-8, -9,-9, -11,7, 0,8);
                        moon.AddBezier(0,8, 4,8, 7,6, 8,2);
                        moon.AddBezier(8,2, 1,4, -2,-4, 3,-8);
                        g.FillPath(fill, moon);
                    }
                }
                else
                {
                    using (var pen = new Pen(Blue, 1.6f))
                    {
                        g.DrawEllipse(pen, -4,-4,8,8);
                        for (int i = 0; i < 8; i++)
                        {
                            g.DrawLine(pen, 6,0,9,0);
                            g.RotateTransform(45);
                        }
                    }
                }
                g.Restore(state);
            };
            return button;
        }

        private static RadioButton DefaultOption(Control parent, string text, int x)
        {
            return Place(parent, new RadioButton { Text = text, AccessibleName = "默认轮盘 · " + text,
                ForeColor = Ink, UseVisualStyleBackColor = true }, x, 89, 139, 32);
        }

        private static RadioButton Mode(Control parent, string text, int x, int y = 46, int width = 180)
        {
            var button = Place(parent, new RadioButton { Text = text, Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.White, ForeColor = Muted }, x, y, width, 36);
            button.FlatAppearance.BorderColor = Edge;
            button.FlatAppearance.CheckedBackColor = Tint;
            button.FlatAppearance.MouseOverBackColor = Tint;
            button.CheckedChanged += delegate {
                button.FlatAppearance.BorderColor = button.Checked ? Blue : Edge;
                button.ForeColor = button.Checked ? Blue : Muted;
            };
            return button;
        }

        private static Button Command(Control parent, string text, int x, int y, int width, Action run)
        {
            var button = Place(parent, new Button { Text = text, FlatStyle = FlatStyle.Flat,
                BackColor = Color.White, ForeColor = Ink }, x, y, width, 34);
            button.FlatAppearance.BorderColor = Edge;
            button.FlatAppearance.MouseOverBackColor = Tint;
            button.Click += delegate { run(); };
            return button;
        }

        private NumericUpDown Number(Control parent, string text, int x, int min, int max, int value)
        {
            TextAt(parent, text, x, 48, 45, 33);
            return Place(parent, new NumericUpDown { AccessibleName = text + "数量", Minimum = min,
                Maximum = max, Value = value, TextAlign = HorizontalAlignment.Center, Font = heading
            }, x + 47, 51, 78, 30);
        }

        private void UpdateSaveButton()
        {
            bool missing = defaultShortcuts.Checked && shortcuts.Count == 0;
            defaultHint.Text = missing ? "请先在上方添加至少一个快捷方式。" : "切换上方的列表不会更改默认轮盘。";
            defaultHint.ForeColor = missing ? Color.FromArgb(187,40,58) : Muted;
            save.Enabled = recorder.CanSave && !missing;
            save.BackColor = save.Enabled ? Blue : Edge;
            save.FlatAppearance.BorderColor = save.BackColor;
        }
        private List<WindowEntry> Items { get { return shortcutTab.Checked ? shortcuts : windows; } }
        private WheelTheme SelectedTheme { get { return darkTheme.Checked ? WheelTheme.Dark : WheelTheme.Light; } }
        private RingOptions Rings { get { return new RingOptions((int)inner.Value, (int)outer.Value); } }
        private int SelectedPage() { return Math.Max(0, list.SelectedIndex) / Rings.PageSize; }

        private void RefreshItems(int selection)
        {
            bool manual = shortcutTab.Checked;
            selecting = true;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var item in Items) list.Items.Add(item.Title);
            list.SelectedIndex = Math.Min(selection, Items.Count - 1);
            list.EndUpdate();
            selecting = false;
            help.Text = manual ? "可添加或拖入 .exe 和 .lnk 文件，按列表顺序排列。" :
                "以下为当前窗口预览，打开轮盘时会重新获取。";
            empty.Text = manual ? "还没有快捷方式\r\n点击「＋ 添加」或将桌面快捷方式拖到这里" : "暂无可切换的窗口";
            foreach (Button button in new[] { add, rename, up, down, remove }) button.Visible = manual;
            list.Height = (manual ? add.Top : add.Bottom) - list.Top - add.Left / 2;
            list.ItemHeight = Math.Max(24, list.Height / 5);
            empty.Bounds = list.Bounds;
            list.Visible = Items.Count != 0;
            empty.Visible = Items.Count == 0;
            UpdateSaveButton();
            UpdatePage(SelectedPage());
        }

        private void UpdatePage(int page)
        {
            var rings = Rings;
            layout = new WheelLayout(Items.Count, page, Point.Empty,
                new Rectangle(0, 0, preview.Width + 12, preview.Height + 12), 96f * preview.Width / 472, rings, shortcutTab.Checked);
            capacity.Text = "每页最多 " + rings.PageSize + " 项";
            pageText.Text = layout.Pages > 1 ? String.Format("第 {0} / {1} 页", layout.Page + 1, layout.Pages) :
                String.Format("内圈 {0} · 外圈 {1}", layout.InnerCount, layout.Count - layout.InnerCount);
            previous.Visible = next.Visible = layout.Pages > 1;
            int i = list.SelectedIndex;
            rename.Enabled = remove.Enabled = i >= 0;
            up.Enabled = i > 0;
            down.Enabled = i >= 0 && i + 1 < Items.Count;
            preview.Invalidate();
            list.Invalidate();
        }

        private void SelectPage(int direction)
        {
            int page = (layout.Page + direction + layout.Pages) % layout.Pages;
            list.SelectedIndex = page * Rings.PageSize;
            list.TopIndex = list.SelectedIndex;
        }

        private void DrawRow(object sender, DrawItemEventArgs e)
        {
            if (selecting || e.Index < 0 || e.Index >= Items.Count) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            var entry = Items[e.Index];
            var area = e.Bounds;
            int h = area.Height, size = h * 3 / 5;
            using (var brush = new SolidBrush(selected ? Tint : list.BackColor)) e.Graphics.FillRectangle(brush, area);
            WheelPainter.DrawIcon(e.Graphics, entry, new Rectangle(h / 4, area.Top + (h - size) / 2, size, size), false);
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
            var rings = Rings;
            string ring = e.Index % rings.PageSize < rings.Inner ? "内圈" : "外圈";
            if (Items.Count > rings.PageSize) ring = "第 " + (1 + e.Index / rings.PageSize) + " 页 · " + ring;
            int tag = TextRenderer.MeasureText(e.Graphics, ring, Font).Width + h / 3;
            TextRenderer.DrawText(e.Graphics, entry.Title, Font, new Rectangle(h, area.Top, area.Width - h - tag, h),
                selected ? Blue : Ink, flags | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, ring, Font, new Rectangle(area.Width - tag, area.Top, tag - h / 6, h),
                Muted, flags | TextFormatFlags.Right);
        }

        private void DrawPreview(object sender, PaintEventArgs e)
        {
            if (layout == null) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            var theme = SelectedTheme;
            using (var baseBrush = new SolidBrush(layout.UseCards ? theme.CanvasBottom : theme.Gap))
            using (var normal = new SolidBrush(theme.Bottom))
            using (var active = new SolidBrush(theme.ActiveTop))
            using (var hub = new SolidBrush(theme.HubTop))
            {
                int d = layout.Diameter, r = d / 2, h = (int)layout.Hub;
                using (var rim = new SolidBrush(theme.IsDark ? theme.Rim : theme.Gap))
                    g.FillEllipse(rim, 0, 0, d, d);
                g.FillEllipse(baseBrush, 1, 1, d - 2, d - 2);
                for (int i = layout.First; i < layout.First + layout.Count; ++i)
                {
                    bool selected = i == list.SelectedIndex;
                    if (layout.UseCards)
                    {
                        WheelPainter.DrawCard(g, layout, i, Items[i], selected, theme);
                        continue;
                    }
                    var sector = layout.GetSector(i);
                    using (var path = WheelPainter.Wedge(layout, sector))
                        g.FillPath(selected ? active : normal, path);
                    Point p = Point.Round(layout.Polar((sector.Min + sector.Max) / 2, sector.Angle));
                    int side = (int)Math.Min((sector.Max - sector.Min) * .61, (sector.Min + sector.Max) * .006 * sector.Arc);
                    WheelPainter.DrawIcon(g, Items[i], new Rectangle(p.X-side/2,p.Y-side/2,side,side), selected, theme.IsDark);
                }
                g.FillEllipse(hub, r-h, r-h, 2*h, 2*h);
                WheelPainter.DrawSwitch(g, new Rectangle(r-h/3, r-h*2/3, 2*h/3, 2*h/3), theme, layout.UseCards, false);
                TextRenderer.DrawText(g, layout.Total + " 项", Font, new Rectangle(r-h, r, 2*h, h*3/4),
                    theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        private void Browse()
        {
            using (var picker = new OpenFileDialog {
                Title = "选择程序或 Windows 快捷方式", Multiselect = true, DereferenceLinks = false,
                Filter = "程序和快捷方式 (*.exe;*.lnk)|*.exe;*.lnk", RestoreDirectory = true,
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            })
                if (picker.ShowDialog(this) == DialogResult.OK) AddFiles(picker.FileNames);
        }

        internal void AddFiles(string[] paths)
        {
            if (!shortcutTab.Checked) return;
            int selected = list.SelectedIndex;
            bool invalid = false;
            foreach (string path in paths)
            {
                if (!File.Exists(path)) { invalid = true; continue; }
                AppShortcut item;
                try { item = new AppShortcut(path); }
                catch (ArgumentException) { invalid = true; continue; }
                selected = shortcuts.FindIndex(x => String.Equals(x.Shortcut.FilePath, item.FilePath, StringComparison.OrdinalIgnoreCase));
                if (selected >= 0) continue;
                selected = shortcuts.Count;
                shortcuts.Add(new WindowEntry(item));
            }
            RefreshItems(selected);
            if (invalid) MessageBox.Show(this, "已跳过无效文件。请选择 .exe 程序或 .lnk 快捷方式。", Text);
        }

        private void MoveShortcut(int delta)
        {
            int i = list.SelectedIndex;
            if (i < 0 || i + delta < 0 || i + delta >= shortcuts.Count) return;
            var entry = shortcuts[i];
            shortcuts.RemoveAt(i);
            shortcuts.Insert(i + delta, entry);
            RefreshItems(i + delta);
        }

        private void RemoveShortcut()
        {
            int i = list.SelectedIndex;
            if (i < 0) return;
            shortcuts[i].Dispose();
            shortcuts.RemoveAt(i);
            RefreshItems(i);
        }

        private void RenameShortcut()
        {
            int index = list.SelectedIndex;
            if (index < 0) return;
            var item = shortcuts[index].Shortcut;
            using (var dialog = new Form {
                Text = "快捷方式名称", FormBorderStyle = FormBorderStyle.FixedDialog, ShowInTaskbar = false,
                MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterParent,
                Font = Font, ClientSize = new Size(430, 153), BackColor = Color.White,
                AutoScaleDimensions = new SizeF(96, 96), AutoScaleMode = AutoScaleMode.Dpi
            })
            {
                dialog.SuspendLayout();
                var input = Place(dialog, new TextBox { Text = item.Name, AccessibleName = "显示名称" }, 18, 19, 394, 30);
                TextAt(dialog, item.FilePath, 18, 51, 394, 30).AutoEllipsis = true;
                var ok = Command(dialog, "确定", 330, 98, 82, () => dialog.DialogResult = DialogResult.OK);
                input.TextChanged += delegate { ok.Enabled = !String.IsNullOrWhiteSpace(input.Text); };
                dialog.AcceptButton = ok;
                dialog.CancelButton = Command(dialog, "取消", 238, 98, 82, dialog.Close);
                dialog.ResumeLayout(true);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                shortcuts[index].Dispose();
                shortcuts[index] = new WindowEntry(new AppShortcut(item.FilePath, input.Text));
                RefreshItems(index);
            }
        }

        private void SaveSettings()
        {
            if (!save.Enabled) return;
            var value = new WheelSettings(Rings, defaultShortcuts.Checked, shortcuts.Select(entry => entry.Shortcut), recorder.Value, SelectedTheme);
            try { if (Apply != null) Apply(value); }
            catch (InvalidOperationException error)
            {
                recorder.Reject(error.Message);
                return;
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "无法保存设置。\r\n" + error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var item in windows) item.Dispose();
                foreach (var item in shortcuts) item.Dispose();
                heading.Dispose();
                body.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
