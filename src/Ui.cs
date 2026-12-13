// Agent-bridge — shared UI helpers: light/dark theme, bundled font, Arabic/English texts.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AgentBridge
{
    public static class Theme
    {
        // Light or dark. Default follows the Windows app theme; the controller can switch it.
        public static bool Dark = WindowsDark();

        static bool WindowsDark()
        {
            try
            {
                var v = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
                return v is int && (int)v == 0;
            }
            catch { return false; }
        }

        static Color C(int light, int dark) { int v = Dark ? dark : light; return Color.FromArgb((v >> 16) & 255, (v >> 8) & 255, v & 255); }
        // Navy dashboard palette (dark) and its white-content twin (light).
        public static Color Bg { get { return C(0xF5F6FA, 0x1E1E2F); } }
        public static Color Bar { get { return C(0xFFFFFF, 0x1A1A28); } }
        public static Color Card { get { return C(0xFFFFFF, 0x27293D); } }
        public static Color Line { get { return C(0xE3E5EC, 0x363851); } }
        public static Color Text { get { return C(0x222A42, 0xF0F0F5); } }
        public static Color Muted { get { return C(0x7C8196, 0x9A9AB0); } }
        public static Color Accent { get { return C(0x1D8CF8, 0x1D8CF8); } }
        public static Color Accent2 { get { return C(0x3358F4, 0x3358F4); } }
        public static Color Ok { get { return C(0x00A884, 0x00F2C3); } }
        public static Color Warn { get { return C(0xD9622B, 0xFF8D72); } }
        public static Color WarnBg { get { return C(0xFFF1EA, 0x3A2A33); } }
        public static Color Danger { get { return C(0xE0336F, 0xFD5D93); } }
        public static Color LiveBg { get { return C(0xFDE7EF, 0x3A1E31); } }
        public static Color Pink { get { return C(0xC93FB4, 0xE14ECA); } }
        // Sizes are given in points at 96 DPI but made in pixels, so text keeps the same size as the
        // fixed layout on any display scaling (Windows 7 at 125% otherwise grows text and cuts it off).
        public static Font F(float size, bool bold)
        {
            var fam = Family();
            if (fam == null) return Px("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
            var st = bold && fam.IsStyleAvailable(FontStyle.Bold) ? FontStyle.Bold : FontStyle.Regular;
            return new Font(fam, size * 96f / 72f, st, GraphicsUnit.Pixel);
        }

        public static Font Px(string family, float size) { return Px(family, size, FontStyle.Regular); }
        public static Font Px(string family, float size, FontStyle style) { return new Font(family, size * 96f / 72f, style, GraphicsUnit.Pixel); }

        // A window sized to what it holds (never taller than the screen) and centered again.
        public static void Fit(Form f)
        {
            if (f.FormBorderStyle == FormBorderStyle.Sizable) return;
            Control col = null;
            foreach (Control c in f.Controls) if (c is FlowLayoutPanel && c.Dock == DockStyle.Fill) col = c;
            if (col == null) return;
            var wa = Screen.FromControl(f).WorkingArea;
            var pref = col.GetPreferredSize(new Size(f.ClientSize.Width, 0));
            int w = Math.Min(Math.Max(f.ClientSize.Width, pref.Width), wa.Width - 40);
            int h = Math.Min(pref.Height + 6, wa.Height - 60);
            f.ClientSize = new Size(w, h);
            f.Location = new Point(wa.X + (wa.Width - f.Width) / 2, Math.Max(wa.Y, wa.Y + (wa.Height - f.Height) / 2));
        }

        static void FitOnLoad(object sender, EventArgs e) { Fit((Form)sender); }

        // After content appears or disappears: grow or shrink to fit without moving the window sideways.
        public static void Refit(Form f)
        {
            if (f.FormBorderStyle == FormBorderStyle.Sizable || !f.IsHandleCreated) return;
            Control col = null;
            foreach (Control c in f.Controls) if (c is FlowLayoutPanel && c.Dock == DockStyle.Fill) col = c;
            if (col == null) return;
            var wa = Screen.FromControl(f).WorkingArea;
            int h = Math.Min(col.GetPreferredSize(new Size(f.ClientSize.Width, 0)).Height + 6, wa.Height - 60);
            if (Math.Abs(h - f.ClientSize.Height) < 2) return;
            f.ClientSize = new Size(f.ClientSize.Width, h);
            if (f.Bottom > wa.Bottom) f.Top = Math.Max(wa.Top, wa.Bottom - f.Height);
        }

        // A line with a drawn check mark (fonts on Windows 7 have no proper tick character).
        public static FlowLayoutPanel Check(string text, int width, float size, Color color)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 3, 0, 3) };
            var mark = new Panel { Size = new Size(18, 20), Margin = new Padding(0, 3, 6, 0), BackColor = Color.Transparent };
            mark.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Ok, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    e.Graphics.DrawLines(pen, new[] { new PointF(3, 10), new PointF(7, 14), new PointF(15, 5) });
            };
            var l = Wrap(text, width - 26, size, color);
            l.Margin = new Padding(0, 2, 0, 2);
            row.Controls.Add(mark); row.Controls.Add(l);
            return row;
        }

        // Noto Kufi Arabic (SIL OFL 1.1) ships inside the exe, so every PC shows the same font.
        [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(IntPtr pb, uint cb, IntPtr pdv, ref uint pcFonts);
        static System.Drawing.Text.PrivateFontCollection fonts;
        static bool fontsTried;
        static FontFamily Family()
        {
            if (!fontsTried)
            {
                fontsTried = true;
                try
                {
                    var pfc = new System.Drawing.Text.PrivateFontCollection();
                    var asm = System.Reflection.Assembly.GetExecutingAssembly();
                    foreach (var name in new[] { "font-regular", "font-bold" })
                        using (var st = asm.GetManifestResourceStream(name))
                        {
                            if (st == null) continue;
                            var data = new byte[st.Length]; st.Read(data, 0, data.Length);
                            IntPtr mem = Marshal.AllocCoTaskMem(data.Length); // kept for the life of the app
                            Marshal.Copy(data, 0, mem, data.Length);
                            uint n = 0; AddFontMemResourceEx(mem, (uint)data.Length, IntPtr.Zero, ref n);
                            pfc.AddMemoryFont(mem, data.Length);
                        }
                    if (pfc.Families.Length > 0) fonts = pfc;
                }
                catch { fonts = null; }
            }
            return fonts == null ? null : fonts.Families[0];
        }

        public static void Form(Form f, bool rtl, string title, int w, int h)
        {
            f.Text = title;
            f.BackColor = Bg;
            f.ForeColor = Text;
            f.Font = F(10.5f, false);
            f.ClientSize = new Size(w, h);
            f.StartPosition = FormStartPosition.CenterScreen;
            f.FormBorderStyle = FormBorderStyle.FixedSingle;
            f.MaximizeBox = false;
            f.Icon = AppIcon;
            f.RightToLeft = rtl ? RightToLeft.Yes : RightToLeft.No;
            f.RightToLeftLayout = rtl;
            f.HandleCreated -= DarkFrame; f.HandleCreated += DarkFrame;
            f.Load -= FitOnLoad; f.Load += FitOnLoad;
            if (f.IsHandleCreated) DarkFrame(f, EventArgs.Empty);
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        // Grey hint text inside an empty text box.
        public static void Cue(TextBox b, string hint)
        {
            EventHandler set = (s, e) => SendMessage(b.Handle, 0x1501, (IntPtr)1, hint);
            if (b.IsHandleCreated) set(b, EventArgs.Empty); else b.HandleCreated += set;
        }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string id);
        // Dark scroll bars on lists and scrolling panels (Windows 10/11).
        public static void DarkScroll(Control c)
        {
            EventHandler set = (s, e) => { try { SetWindowTheme(c.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null); } catch { } };
            if (c.IsHandleCreated) set(c, EventArgs.Empty); else c.HandleCreated += set;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        // Windows 10/11: dark title bar, rounded corners, title bar in the app color. Older Windows ignores it.
        static void DarkFrame(object sender, EventArgs e)
        {
            var h = ((Form)sender).Handle;
            try
            {
                int on = Dark ? 1 : 0, round = 2, cap = Bg.R | (Bg.G << 8) | (Bg.B << 16), txt = Muted.R | (Muted.G << 8) | (Muted.B << 16);
                if (DwmSetWindowAttribute(h, 20, ref on, 4) != 0) DwmSetWindowAttribute(h, 19, ref on, 4);
                DwmSetWindowAttribute(h, 33, ref round, 4);
                DwmSetWindowAttribute(h, 35, ref cap, 4);
                DwmSetWindowAttribute(h, 36, ref txt, 4);
                DwmSetWindowAttribute(h, 34, ref cap, 4); // border in the page color
            }
            catch { }
        }

        public static Label L(string text, float size, bool bold, Color color)
        {
            return new Label { Text = text, Font = F(size, bold), ForeColor = color, AutoSize = true, UseMnemonic = false, BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 4) };
        }

        public static Label Wrap(string text, int width, float size, Color color)
        {
            return new Label { Text = text, Font = F(size, false), ForeColor = color, AutoSize = true, UseMnemonic = false, MaximumSize = new Size(width, 0), BackColor = Color.Transparent, Margin = new Padding(0, 4, 0, 4) };
        }

        // Primary: blue gradient. Secondary: outlined in blue, like the template's button group.
        public static Button Btn(string text, bool primary)
        {
            var b = new PillButton
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Accent : Color.Transparent,
                ForeColor = primary ? Color.White : Accent,
                Font = F(9, primary),
                AutoSize = true,
                MinimumSize = new Size(0, 32),
                Padding = new Padding(8, 0, 8, 0),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 3, 6, 3),
            };
            b.FlatAppearance.BorderColor = Accent;
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        // A plain icon button with no box, for the top bar.
        public static Button Icon(string glyph, string tip)
        {
            var b = Btn(glyph, false);
            b.Font = Px("Segoe MDL2 Assets", 10.5f); b.ForeColor = Text; ((PillButton)b).Plain = true;
            b.AutoSize = false; b.MinimumSize = Size.Empty; b.Size = new Size(34, 32); b.Padding = Padding.Empty;
            new ToolTip().SetToolTip(b, tip);
            return b;
        }

        // A rounded card; children with a transparent background sit on it.
        public static void PaintCard(Control c, Graphics g)
        {
            g.Clear(c.Parent != null ? Behind(c) : Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Round(new Rectangle(0, 0, c.Width - 1, c.Height - 1), 4))
            using (var br = new SolidBrush(Card)) g.FillPath(br, path);
        }

        public class CardPanel : Panel
        {
            public CardPanel() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Card; }
            protected override void OnPaintBackground(PaintEventArgs e) { PaintCard(this, e.Graphics); }
        }

        public class CardFlow : FlowLayoutPanel
        {
            public CardFlow() { DoubleBuffered = true; ResizeRedraw = true; BackColor = Card; FlowDirection = FlowDirection.TopDown; WrapContents = false; AutoSize = true; Padding = new Padding(22, 18, 22, 18); }
            protected override void OnPaintBackground(PaintEventArgs e) { PaintCard(this, e.Graphics); }
        }

        // Rounded search/input field.
        public class RoundBox : Panel
        {
            public readonly TextBox Box;
            public RoundBox()
            {
                DoubleBuffered = true; ResizeRedraw = true; Height = 32; Padding = new Padding(12, 6, 12, 2);
                Box = new TextBox { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, BackColor = Card, ForeColor = Theme.Text, Font = F(10, false) };
                Controls.Add(Box);
            }
            protected override void OnPaintBackground(PaintEventArgs e)
            {
                var g = e.Graphics; g.Clear(Behind(this)); g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = Round(new Rectangle(0, 0, Width - 1, Height - 1), 3))
                {
                    using (var br = new SolidBrush(Card)) g.FillPath(br, path);
                    using (var pen = new Pen(Box.Focused ? Accent : Line)) g.DrawPath(pen, path);
                }
            }
        }

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var p = new GraphicsPath(); int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        // The icon built into the running app (blue diamond), used for windows and the tray.
        static System.Drawing.Icon appIcon;
        public static System.Drawing.Icon AppIcon
        {
            get
            {
                if (appIcon == null) try { appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
                return appIcon ?? SystemIcons.Application;
            }
        }

        public static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color Behind(Control c)
        {
            for (var p = c.Parent; p != null; p = p.Parent) if (p.BackColor.A == 255) return p.BackColor;
            return Bg;
        }

        // Table on a card: quiet header, divider lines, the selected row tinted blue.
        // Dark owner-drawn list. Arabic reverses the column order (DisplayIndex) instead of RightToLeftLayout,
        // which leaves the header unpainted and gives the first column the whole row.
        public static void StyleList(ListView lv, int dotCol, bool rtl)
        {
            lv.OwnerDraw = true;
            lv.RightToLeftLayout = false;
            lv.RightToLeft = RightToLeft.No; // inherited RTL leaves the header and the other columns unpainted
            lv.BackColor = Card;
            lv.SmallImageList = new ImageList { ImageSize = new Size(1, 44) };
            if (rtl) for (int i = 0; i < lv.Columns.Count; i++) lv.Columns[i].DisplayIndex = lv.Columns.Count - 1 - i;
            var fl0 = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | (rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left);
            lv.DrawColumnHeader += (s, e) =>
            {
                using (var bg = new SolidBrush(Card)) e.Graphics.FillRectangle(bg, e.Bounds);
                using (var ln = new Pen(Line)) e.Graphics.DrawLine(ln, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                var r = new Rectangle(e.Bounds.X + 12, e.Bounds.Y, e.Bounds.Width - 24, e.Bounds.Height);
                string h = rtl ? e.Header.Text : e.Header.Text.ToUpperInvariant();
                TextRenderer.DrawText(e.Graphics, h, F(8.5f, true), r, Muted, fl0);
            };
            lv.DrawItem += (s, e) => { };
            // The columns fill the width exactly, so no unpainted header strip is left over.
            EventHandler fit = (s, e) =>
            {
                if (lv.Columns.Count == 0) return;
                int used = 0; for (int i = 0; i < lv.Columns.Count - 1; i++) used += lv.Columns[i].Width;
                int w = lv.ClientSize.Width - used - 2; if (w > 60) lv.Columns[lv.Columns.Count - 1].Width = w;
            };
            lv.ClientSizeChanged += fit; lv.HandleCreated += fit;
            lv.DrawSubItem += (s, e) =>
            {
                var cell = e.Bounds;
                if (e.ColumnIndex == 0)
                {
                    // the first sub-item reports the whole row: find its own place from the display order
                    int x = e.Bounds.X, me = lv.Columns[0].DisplayIndex;
                    foreach (ColumnHeader c in lv.Columns) if (c.DisplayIndex < me) x += c.Width;
                    cell = new Rectangle(x, e.Bounds.Y, lv.Columns[0].Width, e.Bounds.Height);
                }
                bool sel = e.Item.Selected;
                var bgc = sel ? Mix(Card, Accent, Dark ? 0.22f : 0.10f) : Card;
                using (var bg = new SolidBrush(bgc)) e.Graphics.FillRectangle(bg, cell);
                var r = new Rectangle(cell.X + 12, cell.Y, cell.Width - 24, cell.Height);
                if (e.ColumnIndex == dotCol)
                {
                    e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    int cx = rtl ? r.Right - 8 : r.X;
                    using (var dot = new SolidBrush(e.SubItem.ForeColor)) e.Graphics.FillEllipse(dot, cx, r.Y + r.Height / 2 - 4, 8, 8);
                    r = rtl ? new Rectangle(r.X, r.Y, r.Width - 16, r.Height) : new Rectangle(r.X + 16, r.Y, r.Width - 16, r.Height);
                }
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, F(e.ColumnIndex == 0 ? 10 : 9.5f, false), r, e.ColumnIndex == 0 ? Text : e.SubItem.ForeColor, fl0);
                using (var ln = new Pen(Line)) e.Graphics.DrawLine(ln, cell.Left, cell.Bottom - 1, cell.Right, cell.Bottom - 1);
            };
        }

        // A mirrored (Arabic) window passes its mirroring to every child window; lists drawn by hand must not get it.
        public class NoMirror : Panel
        {
            protected override CreateParams CreateParams
            {
                get { var cp = base.CreateParams; cp.ExStyle = (cp.ExStyle & ~0x400000) | 0x100000; return cp; } // no WS_EX_LAYOUTRTL, WS_EX_NOINHERITLAYOUT
            }
        }

        public class ListRow
        {
            public string Title = "", Detail = "", Side = "", Side2 = "", Glyph = "";
            public Color Dot = Color.Empty, SideColor = Color.Empty, Side2Color = Color.Empty;
            public bool Dim;
            public object Tag;
        }

        // List in the dashboard style: a tinted icon, a title with a muted line under it and status on the far side.
        public class RowList : Panel
        {
            public const int H = 64;
            List<ListRow> rows = new List<ListRow>();
            int hover = -1;
            public int Selected = -1;
            public bool Rtl;
            public string Empty = "";
            public event Action<ListRow> RowClick, RowDouble;
            public event Action<ListRow, Point> RowMenu;
            public RowList()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                AutoScroll = true; BackColor = Card;
            }
            public void SetRows(List<ListRow> r, int selected)
            {
                rows = r ?? new List<ListRow>(); hover = -1; Selected = selected;
                AutoScrollMinSize = new Size(0, rows.Count * H);
                Invalidate();
            }
            int At(int y) { int i = (y - AutoScrollPosition.Y) / H; return i >= 0 && i < rows.Count ? i : -1; }
            protected override void OnScroll(ScrollEventArgs se) { base.OnScroll(se); Invalidate(); }
            protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); Invalidate(); }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                int i = At(e.Y);
                if (i != hover) { hover = i; Invalidate(); Cursor = i >= 0 && RowClick != null ? Cursors.Hand : Cursors.Default; }
                base.OnMouseMove(e);
            }
            protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                Focus();
                int i = At(e.Y);
                if (i >= 0 && RowClick != null) { Selected = i; Invalidate(); RowClick(rows[i]); }
                base.OnMouseDown(e);
            }
            protected override void OnMouseUp(MouseEventArgs e)
            {
                int i = At(e.Y);
                if (e.Button == MouseButtons.Right && i >= 0 && RowMenu != null) RowMenu(rows[i], e.Location);
                base.OnMouseUp(e);
            }
            protected override void OnMouseDoubleClick(MouseEventArgs e)
            {
                int i = At(e.Y);
                if (e.Button == MouseButtons.Left && i >= 0 && RowDouble != null) RowDouble(rows[i]);
                base.OnMouseDoubleClick(e);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.Clear(BackColor);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int w = ClientSize.Width;
                var dir = Rtl ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left;
                var far = Rtl ? TextFormatFlags.Left : TextFormatFlags.Right;
                var fl = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
                if (rows.Count == 0)
                {
                    TextRenderer.DrawText(g, Empty, F(10, false), new Rectangle(0, 0, w, 80), Muted, fl | TextFormatFlags.HorizontalCenter);
                    return;
                }
                int y0 = AutoScrollPosition.Y;
                int first = Math.Max(0, -y0 / H), last = Math.Min(rows.Count - 1, (-y0 + ClientSize.Height) / H);
                using (var glyphFont = Px("Segoe MDL2 Assets", 12f))
                using (var title = F(10.5f, true)) using (var small = F(9, false))
                for (int i = first; i <= last; i++)
                {
                    var r = rows[i];
                    int y = y0 + i * H;
                    float tint = i == Selected ? (Dark ? 0.18f : 0.10f) : i == hover ? (Dark ? 0.09f : 0.05f) : 0;
                    if (tint > 0) using (var hb = new SolidBrush(Mix(Card, Accent, tint))) FillRound(g, hb, new Rectangle(0, y + 4, w, H - 8), 4);
                    else if (i < rows.Count - 1 && i + 1 != Selected && i + 1 != hover) using (var ln = new Pen(Line)) g.DrawLine(ln, 2, y + H - 1, w - 2, y + H - 1);
                    // icon with an optional status dot
                    var ic = new Rectangle(Rtl ? w - 6 - 38 : 6, y + (H - 38) / 2, 38, 38);
                    using (var ib = new SolidBrush(Mix(Card, Accent, Dark ? 0.22f : 0.12f))) FillRound(g, ib, ic, 4);
                    TextRenderer.DrawText(g, r.Glyph, glyphFont, ic, r.Dim ? Muted : Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                    if (r.Dot != Color.Empty)
                    {
                        var dr = new Rectangle(Rtl ? ic.Left - 3 : ic.Right - 9, ic.Bottom - 9, 12, 12);
                        using (var rim = new SolidBrush(tint > 0 ? Mix(Card, Accent, tint) : Card)) g.FillEllipse(rim, dr);
                        dr.Inflate(-2, -2);
                        using (var db = new SolidBrush(r.Dot)) g.FillEllipse(db, dr);
                    }
                    // status on the far side
                    int tw = 190;
                    var tr = new Rectangle(Rtl ? 10 : w - 10 - tw, y, tw, H);
                    if (r.Side2.Length > 0)
                    {
                        TextRenderer.DrawText(g, r.Side, small, new Rectangle(tr.X, y + 11, tw, 22), r.SideColor == Color.Empty ? Muted : r.SideColor, fl | far);
                        TextRenderer.DrawText(g, r.Side2, small, new Rectangle(tr.X, y + 33, tw, 20), r.Side2Color == Color.Empty ? Muted : r.Side2Color, fl | far);
                    }
                    else TextRenderer.DrawText(g, r.Side, small, tr, r.SideColor == Color.Empty ? Muted : r.SideColor, fl | far);
                    // title and detail
                    int tx = Rtl ? tr.Right + 12 : ic.Right + 14;
                    int tW = Rtl ? ic.Left - 14 - tx : tr.Left - 12 - tx;
                    TextRenderer.DrawText(g, r.Title, title, new Rectangle(tx, y + 11, tW, 22), r.Dim ? Muted : Theme.Text, fl | dir);
                    TextRenderer.DrawText(g, r.Detail, small, new Rectangle(tx, y + 33, tW, 20), Muted, fl | dir);
                }
            }
            static void FillRound(Graphics g, Brush b, Rectangle r, int rad)
            {
                using (var p = new GraphicsPath())
                {
                    int d = rad * 2;
                    p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                    p.CloseFigure(); g.FillPath(b, p);
                }
            }
        }

        public class PillButton : Button
        {
            bool hover, down;
            public bool Plain; // no outline, only a hover tint
            public PillButton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true); }
            public override Size GetPreferredSize(Size proposed)
            {
                var m = TextRenderer.MeasureText(Text, Font);
                return new Size(Math.Max(MinimumSize.Width, m.Width + Padding.Horizontal + 12), Math.Max(MinimumSize.Height, m.Height + Padding.Vertical + 8));
            }
            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                var back = Behind(this);
                g.Clear(back);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);
                bool outline = BackColor.A == 0;
                using (var path = Round(r, 3))
                {
                    if (outline)
                    {
                        var edge = Plain ? Color.Empty : FlatAppearance.BorderColor;
                        if (edge.A > 0 || hover)
                        {
                            float a = down ? 0.22f : hover ? 0.12f : 0f;
                            var tint = edge.A > 0 ? edge : Theme.Text;
                            using (var br = new SolidBrush(Mix(back, tint, a))) g.FillPath(br, path);
                        }
                        if (edge.A > 0) using (var pen = new Pen(Enabled ? edge : Mix(edge, back, 0.5f))) g.DrawPath(pen, path);
                    }
                    else if (BackColor.ToArgb() == Accent.ToArgb())
                    {
                        var c1 = Accent; var c2 = Accent2;
                        if (hover) { c1 = Mix(c1, Color.White, 0.10f); c2 = Mix(c2, Color.White, 0.10f); }
                        if (down) { c1 = Mix(c1, Color.Black, 0.15f); c2 = Mix(c2, Color.Black, 0.15f); }
                        if (!Enabled) { c1 = Mix(c1, back, 0.5f); c2 = Mix(c2, back, 0.5f); }
                        using (var br = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), c1, c2, 0f)) g.FillPath(br, path);
                    }
                    else
                    {
                        var fill = BackColor;
                        if (!Enabled) fill = Mix(fill, back, 0.5f);
                        else if (down) fill = Mix(fill, Color.Black, 0.18f);
                        else if (hover) fill = Mix(fill, Color.White, 0.10f);
                        using (var br = new SolidBrush(fill)) g.FillPath(br, path);
                    }
                }
                var fl = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | (RightToLeft == RightToLeft.Yes ? TextFormatFlags.RightToLeft : 0);
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Muted, fl);
            }
        }

        public static TextBox Box(int width)
        {
            return new TextBox { Width = width, BackColor = Bar, ForeColor = Text, BorderStyle = BorderStyle.FixedSingle, Font = F(11, false), Margin = new Padding(0, 2, 0, 8) };
        }

        public static FlowLayoutPanel Column(int pad)
        {
            return new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(pad) };
        }

        public static FlowLayoutPanel Row()
        {
            return new FlowLayoutPanel { FlowDirection = FlowDirection.LeftToRight, AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 4), BackColor = Color.Transparent };
        }
    }

    public class Tr
    {
        public string Lang = "ar";
        readonly Dictionary<string, string[]> map = new Dictionary<string, string[]>();
        public Tr(string lang) { Lang = lang == "en" ? "en" : "ar"; }
        public bool Rtl { get { return Lang == "ar"; } }
        public void Add(string key, string ar, string en) { map[key] = new[] { ar, en }; }
        public string this[string key]
        {
            get
            {
                string[] v;
                if (!map.TryGetValue(key, out v)) return key;
                return Lang == "en" ? v[1] : v[0];
            }
        }
    }
}
