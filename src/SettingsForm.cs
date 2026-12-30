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
        private readonly RadioButton windowMode, shortcutMode;
        private readonly NumericUpDown inner, outer;
        private readonly ComboBox modifiers, openKey, switchKey;
        private readonly ListBox list;
        private readonly Label help, capacity, pageText, empty;
        private readonly Button add, rename, up, down, remove, previous, next, save;
        private readonly Panel preview;
        private WheelLayout layout;
        private bool selecting;
        internal event Action<WheelSettings> Apply;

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
            var gesture = TextAt(header, "", 335, 14, 406, 36);
            gesture.TextAlign = ContentAlignment.MiddleRight;

            var left = Place(this, new Surface { BackColor = Color.White }, 18, 80, 401, 390);
            TextAt(left, "默认轮盘内容", 18, 10, 265, 32, true);
            windowMode = Mode(left, "已打开的窗口", 18);
            shortcutMode = Mode(left, "自定义快捷方式", 203);
            help = TextAt(left, "", 18, 87, 365, 32);
            list = Place(left, new ListBox {
                IntegralHeight = false, DrawMode = DrawMode.OwnerDrawFixed, BorderStyle = BorderStyle.None,
                BackColor = Color.FromArgb(249, 251, 254), AccessibleName = "轮盘项目", AllowDrop = true
            }, 18, 123, 365, 199);
            list.DrawItem += DrawRow;
            list.SelectedIndexChanged += delegate { if (!selecting) UpdatePage(SelectedPage()); };
            list.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (!shortcutMode.Checked || list.SelectedIndex < 0) return;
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
                    if (shortcutMode.Checked && e.Data.GetDataPresent(DataFormats.FileDrop))
                        e.Effect = DragDropEffects.Copy;
                };
                target.DragDrop += delegate(object sender, DragEventArgs e) {
                    if (shortcutMode.Checked && e.Data.GetDataPresent(DataFormats.FileDrop))
                        AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
                };
            }
            add = Command(left, "＋ 添加", 18, 338, 82, Browse);
            rename = Command(left, "重命名", 107, 338, 74, RenameShortcut);
            up = Command(left, "上移", 188, 338, 60, () => MoveShortcut(-1));
            down = Command(left, "下移", 255, 338, 60, () => MoveShortcut(1));
            remove = Command(left, "移除", 322, 338, 61, RemoveShortcut);

            var right = Place(this, new Surface { BackColor = Color.White }, 435, 80, 311, 390);
            TextAt(right, "每层数量", 18, 10, 108, 32, true);
            capacity = TextAt(right, "", 129, 10, 164, 32);
            capacity.TextAlign = ContentAlignment.MiddleRight;
            capacity.ForeColor = Blue;
            inner = Number(right, "内圈", 18, 1, RingOptions.MaxInner, settings.Rings.Inner);
            outer = Number(right, "外圈", 170, 0, RingOptions.MaxOuter, settings.Rings.Outer);
            TextAt(right, String.Format("内圈 1–{0} 优先排满，外圈 0–{1}（0 关闭）。",
                RingOptions.MaxInner, RingOptions.MaxOuter), 18, 84, 279, 30);
            preview = Place(right, new Surface { AccessibleName = "轮盘预览" }, 47, 116, 216, 216);
            preview.Paint += DrawPreview;
            preview.MouseClick += delegate(object sender, MouseEventArgs e) {
                if (layout == null || e.Button != MouseButtons.Left) return;
                int index = layout.Hit(e.Location);
                if (index >= 0) list.SelectedIndex = index;
            };
            previous = Command(right, "上一页", 18, 338, 77, () => SelectPage(-1));
            next = Command(right, "下一页", 216, 338, 77, () => SelectPage(1));
            pageText = TextAt(right, "", 97, 338, 117, 34);
            pageText.TextAlign = ContentAlignment.MiddleCenter;

            var keys = Place(this, new Surface { BackColor = Color.White }, 18, 486, 728, 102);
            TextAt(keys, "快捷键", 18, 9, 68, 32, true);
            TextAt(keys, "点击中心图标或按切换键，只改变本次轮盘内容。", 94, 9, 466, 32);
            TextAt(keys, "打开轮盘", 18, 50, 74, 30);
            modifiers = KeyList(keys, "打开轮盘组合键", 94, 160, WheelHotkeys.ModifiersList, settings.Hotkeys.Modifiers);
            TextAt(keys, "+", 254, 49, 24, 30).TextAlign = ContentAlignment.MiddleCenter;
            openKey = KeyList(keys, "打开轮盘按键", 278, 145, WheelHotkeys.OpenKeys, settings.Hotkeys.OpenKey);
            TextAt(keys, "切换内容", 448, 50, 74, 30);
            switchKey = KeyList(keys, "切换内容按键", 524, 186, WheelHotkeys.SwitchKeys, settings.Hotkeys.SwitchKey);
            EventHandler refreshGesture = delegate { gesture.Text = Hotkeys.OpenLabel + "   打开轮盘"; };
            modifiers.SelectedIndexChanged += refreshGesture;
            openKey.SelectedIndexChanged += refreshGesture;
            refreshGesture(this, EventArgs.Empty);
            Command(keys, "恢复默认快捷键", 570, 7, 140, delegate {
                var defaults = new WheelHotkeys();
                modifiers.SelectedItem = defaults.Modifiers;
                openKey.SelectedItem = defaults.OpenKey;
                switchKey.SelectedItem = defaults.SwitchKey;
            });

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

            shortcutMode.Checked = settings.UseShortcuts;
            windowMode.Checked = !settings.UseShortcuts;
            shortcutMode.CheckedChanged += delegate { RefreshItems(0); };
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

        private static RadioButton Mode(Control parent, string text, int x)
        {
            var button = Place(parent, new RadioButton { Text = text, Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat, TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.White, ForeColor = Muted }, x, 49, 180, 36);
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

        private static ComboBox KeyList(Control parent, string label, int x, int width, Keys[] options, Keys current)
        {
            var combo = Place(parent, new ComboBox {
                AccessibleName = label, DropDownStyle = ComboBoxStyle.DropDownList,
                FormattingEnabled = true, MaxDropDownItems = 12
            }, x, 53, width, 30);
            combo.Format += (s, e) => e.Value = WheelHotkeys.Label((Keys)e.ListItem);
            foreach (Keys option in options) combo.Items.Add(option);
            combo.SelectedItem = current;
            return combo;
        }

        private WheelHotkeys Hotkeys
        {
            get { return new WheelHotkeys((Keys)modifiers.SelectedItem, (Keys)openKey.SelectedItem, (Keys)switchKey.SelectedItem); }
        }
        private List<WindowEntry> Items { get { return shortcutMode.Checked ? shortcuts : windows; } }
        private RingOptions Rings { get { return new RingOptions((int)inner.Value, (int)outer.Value); } }
        private int SelectedPage() { return Math.Max(0, list.SelectedIndex) / Rings.PageSize; }

        private void RefreshItems(int selection)
        {
            bool manual = shortcutMode.Checked;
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
            save.Enabled = !manual || shortcuts.Count > 0;
            save.BackColor = save.Enabled ? Blue : Edge;
            save.FlatAppearance.BorderColor = save.BackColor;
            UpdatePage(SelectedPage());
        }

        private void UpdatePage(int page)
        {
            var rings = Rings;
            layout = new WheelLayout(Items.Count, page, Point.Empty,
                new Rectangle(0, 0, preview.Width + 12, preview.Height + 12), 96f * preview.Width / 472, rings);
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
            using (var baseBrush = new SolidBrush(Edge))
            using (var normal = new SolidBrush(Color.FromArgb(245, 249, 255)))
            using (var active = new SolidBrush(Blue))
            {
                int d = layout.Diameter, r = d / 2, h = (int)layout.Hub;
                g.FillEllipse(baseBrush, 1, 1, d - 2, d - 2);
                for (int i = layout.First; i < layout.First + layout.Count; ++i)
                {
                    var sector = layout.GetSector(i);
                    bool selected = i == list.SelectedIndex;
                    using (var path = WheelPainter.Wedge(layout, sector))
                        g.FillPath(selected ? active : normal, path);
                    Point p = Point.Round(layout.Polar((sector.Min + sector.Max) / 2, sector.Angle));
                    int side = (int)Math.Min((sector.Max - sector.Min) * .61, (sector.Min + sector.Max) * .006 * sector.Arc);
                    WheelPainter.DrawIcon(g, Items[i], new Rectangle(p.X-side/2,p.Y-side/2,side,side), selected);
                }
                g.FillEllipse(Brushes.White, r-h, r-h, 2*h, 2*h);
                WheelLogo.Draw(g, new Rectangle(r-h/3, r-h*2/3, 2*h/3, 2*h/3));
                TextRenderer.DrawText(g, layout.Count + " 项", Font, new Rectangle(r-h, r, 2*h, h*3/4),
                    Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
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
            if (!shortcutMode.Checked) return;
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
            var value = new WheelSettings(Rings, shortcutMode.Checked, shortcuts.Select(entry => entry.Shortcut), Hotkeys);
            try { if (Apply != null) Apply(value); }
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
