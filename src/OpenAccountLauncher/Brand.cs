// SPDX-License-Identifier: MIT

using System.Runtime.InteropServices;

namespace OpenAccountLauncher;

internal static class Brand
{
    internal static readonly Color Ground = Color.FromArgb(10, 14, 20);
    internal static readonly Color Chrome = Color.FromArgb(21, 27, 36);
    internal static readonly Color Panel = Color.FromArgb(17, 22, 31);
    internal static readonly Color Hover = Color.FromArgb(26, 35, 50);
    internal static readonly Color Line = Color.FromArgb(42, 52, 68);
    internal static readonly Color Ink = Color.FromArgb(221, 229, 240);
    internal static readonly Color InkDim = Color.FromArgb(147, 163, 187);
    internal static readonly Color Cyan = Color.FromArgb(0, 240, 255);
    internal static readonly Color CyanDeep = Color.FromArgb(0, 150, 170);

    internal const string PillColumn = "pill";
    internal const string NotesColumn = "notes";

    private static readonly Lazy<HashSet<string>> Installed = new(() =>
    {
        try
        {
            using var fonts = new System.Drawing.Text.InstalledFontCollection();
            return fonts.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or ExternalException or InvalidOperationException) { return []; }
    });
    private static readonly Dictionary<string, Font> FontCache = [];

    internal static Font Pick(IReadOnlyList<string> families, float size, FontStyle style)
    {
        var key = string.Join("|", families) + "|" + size + "|" + style;
        lock (FontCache)
        {
            if (FontCache.TryGetValue(key, out var cached)) return cached;
            foreach (var name in families.Append("Segoe UI"))
            {
                if (!Installed.Value.Contains(name)) continue;
                foreach (var attempt in new[] { style, FontStyle.Regular })
                {
                    try { return FontCache[key] = new Font(name, size, attempt); }
                    catch (ArgumentException) { }
                }
            }
            return FontCache[key] = new Font(SystemFonts.DefaultFont.FontFamily, size, FontStyle.Regular);
        }
    }

    internal static Font Display(float size, bool bold = false) =>
        bold ? Pick(["Bahnschrift"], size, FontStyle.Bold) : Pick(["Bahnschrift SemiBold", "Bahnschrift"], size, FontStyle.Regular);

    internal static Font Body(float size, FontStyle style = FontStyle.Regular) =>
        Pick(["Segoe UI Variable Text", "Segoe UI Variable", "Segoe UI"], size, style);

    internal static Font Mono(float size) => Pick(["Consolas"], size, FontStyle.Regular);

    private const TextFormatFlags Tight = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    private static int GlyphWidth(Graphics g, char ch, Font font) =>
        TextRenderer.MeasureText(g, "A" + ch + "A", font, Size.Empty, Tight).Width - TextRenderer.MeasureText(g, "AA", font, Size.Empty, Tight).Width;

    internal static int SpacedWidth(Graphics g, string text, Font font, float spacing) =>
        (int)Math.Ceiling(text.Sum(ch => GlyphWidth(g, ch, font) + spacing));

    internal static void DrawSpaced(Graphics g, string text, Font font, Point origin, Color color, float spacing)
    {
        float x = origin.X;
        foreach (var ch in text)
        {
            if (ch != ' ') TextRenderer.DrawText(g, ch.ToString(), font, new Point((int)Math.Round(x), origin.Y), color, Tight);
            x += GlyphWidth(g, ch, font) + spacing;
        }
    }

    internal static System.Drawing.Drawing2D.GraphicsPath Rounded(Rectangle r, int radius)
    {
        var path = new System.Drawing.Drawing2D.GraphicsPath();
        var d = radius * 2;
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private static int ColorRef(Color color) => color.R | color.G << 8 | color.B << 16;

    internal static void DarkTitleBar(Form form)
    {
        void Apply()
        {
            try
            {
                var on = 1;
                var chrome = ColorRef(Chrome);
                var ink = ColorRef(Ink);
                DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int));
                DwmSetWindowAttribute(form.Handle, 35, ref chrome, sizeof(int));
                DwmSetWindowAttribute(form.Handle, 34, ref chrome, sizeof(int));
                DwmSetWindowAttribute(form.Handle, 36, ref ink, sizeof(int));
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
        }
        form.HandleCreated += (_, _) => Apply();
        if (form.IsHandleCreated) Apply();
    }

    internal static TextBox Field() => new()
    {
        Dock = DockStyle.Fill, BackColor = Panel, ForeColor = Ink, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(4)
    };

    internal static string ShortPath(string? path)
    {
        if (string.IsNullOrEmpty(path)) return path ?? "";
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (local.Length > 0 && path.StartsWith(local, StringComparison.OrdinalIgnoreCase)) return "%LOCALAPPDATA%" + path[local.Length..];
        if (profile.Length > 0 && path.StartsWith(profile, StringComparison.OrdinalIgnoreCase)) return "%USERPROFILE%" + path[profile.Length..];
        return path;
    }

    internal static Icon AppIcon(int size)
    {
        using var stream = typeof(Brand).Assembly.GetManifestResourceStream("flawless.ico");
        return stream is null ? SystemIcons.Application : new Icon(stream, new Size(size, size));
    }

    internal static Control Header(Action? report = null, Action? updates = null)
    {
        var header = new Panel { Dock = DockStyle.Top, Height = 72, BackColor = Chrome, Padding = new Padding(14, 10, 14, 10) };
        using var icon = AppIcon(64);
        var emblem = new PictureBox { Image = icon.ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(52, 52), Location = new Point(14, 10), BackColor = Color.Transparent };
        var note = new Label { Text = Strings.NotAffiliated, AutoSize = true, ForeColor = InkDim, Font = Body(8.5f), Anchor = AnchorStyles.Top | AnchorStyles.Right, BackColor = Color.Transparent };
        var reportButton = SmallButton(Strings.ReportButton);
        var updatesButton = SmallButton(Strings.UpdatesButton);
        reportButton.Click += (_, _) => report?.Invoke();
        updatesButton.Click += (_, _) => updates?.Invoke();
        header.Controls.AddRange([emblem, note, reportButton, updatesButton]);
        var stack = 6 + reportButton.PreferredSize.Height + 2 + updatesButton.PreferredSize.Height + 3 + note.PreferredSize.Height + 6;
        header.Height = Math.Max(72, stack);
        header.Layout += (_, _) =>
        {
            var right = header.ClientSize.Width - 14;
            reportButton.Location = new Point(right - reportButton.Width, 6);
            updatesButton.Location = new Point(right - updatesButton.Width, reportButton.Bottom + 2);
            note.Location = new Point(right - note.Width, updatesButton.Bottom + 3);
        };
        header.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            var wordFont = Display(22f, true);
            using (var glow = new SolidBrush(Color.FromArgb(38, Cyan)))
            {
                foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (-2, 0), (2, 0) })
                    g.DrawString("FLAWLESS", wordFont, glow, 72 + dx, 6 + dy, StringFormat.GenericTypographic);
                using var main = new SolidBrush(Cyan);
                g.DrawString("FLAWLESS", wordFont, main, 72, 6, StringFormat.GenericTypographic);
            }
            DrawSpaced(g, "OSRS LAUNCHER", Display(9f), new Point(74, 44), InkDim, 2.2f);
            using var pen = new Pen(CyanDeep, 1);
            g.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        return header;
    }

    private static BrandButton SmallButton(string text)
    {
        var button = (BrandButton)Button(new BrandButton { Text = text, Outline = true, Font = Display(8.5f), Anchor = AnchorStyles.Top | AnchorStyles.Right });
        button.AutoSize = false;
        button.Size = new Size(TextRenderer.MeasureText(text, button.Font).Width + 22, 24);
        return button;
    }

    internal static Button Button(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.Height = 38;
        button.Font = Display(10f);
        button.BackColor = Panel;
        button.ForeColor = Ink;
        button.FlatAppearance.BorderColor = Line;
        button.FlatAppearance.MouseOverBackColor = Hover;
        button.FlatAppearance.MouseDownBackColor = Chrome;
        button.Cursor = Cursors.Hand;
        return button;
    }

    internal static void Accent(Button button)
    {
        if (button is BrandButton brand) brand.Accent = true;
        button.BackColor = CyanDeep;
        button.ForeColor = Color.White;
        button.Font = Display(10f);
        button.FlatAppearance.BorderColor = Cyan;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(0, 180, 200);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(0, 120, 140);
    }

    internal static void FillLastColumn(ListView list)
    {
        if (list.Columns.Count == 0) return;
        var last = list.Columns.Cast<ColumnHeader>().MaxBy(c => c.DisplayIndex)!;
        var used = list.Columns.Cast<ColumnHeader>().Where(c => c != last).Sum(c => c.Width);
        last.Width = Math.Max(120, list.ClientSize.Width - used);
    }

    internal static void DrawRow(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null || e.SubItem is null) { e.DrawDefault = true; return; }
        var g = e.Graphics;
        var selected = e.Item.Selected;
        var shade = e.Item.Index % 2 == 0 ? Panel : Ground;
        using (var back = new SolidBrush(selected ? Color.FromArgb(0, 70, 82) : shade)) g.FillRectangle(back, e.Bounds);
        if (selected && e.Header?.DisplayIndex == 0) using (var bar = new SolidBrush(Cyan)) g.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, 3, e.Bounds.Height);
        var text = e.SubItem.Text;
        var area = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        switch (e.Header?.Tag as string)
        {
            case PillColumn when text.Length > 0:
                DrawPill(g, text, area);
                break;
            case NotesColumn:
                TextRenderer.DrawText(g, text, Pick(["Bahnschrift Light", "Bahnschrift"], 10f, FontStyle.Regular), area, InkDim, flags);
                break;
            default:
                var rowFont = e.ColumnIndex == 0 ? Display(10.5f) : Pick(["Bahnschrift"], 10f, FontStyle.Regular);
                TextRenderer.DrawText(g, text, rowFont, area, selected ? Color.White : Ink, flags);
                break;
        }
    }

    private static void DrawPill(Graphics g, string text, Rectangle area)
    {
        var font = Display(8.5f);
        var size = TextRenderer.MeasureText(g, text, font, Size.Empty, Tight);
        var width = Math.Min(area.Width, size.Width + 20);
        var pill = new Rectangle(area.X, area.Y + (area.Height - 20) / 2, width, 20);
        var smoothing = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var path = Rounded(pill, 8))
        using (var fill = new SolidBrush(Color.FromArgb(24, Cyan)))
        using (var outline = new Pen(CyanDeep))
        {
            g.FillPath(fill, path);
            g.DrawPath(outline, path);
        }
        g.SmoothingMode = smoothing;
        TextRenderer.DrawText(g, text, font, pill, Cyan, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }

    internal static void DrawHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using var back = new SolidBrush(Chrome);
        e.Graphics.FillRectangle(back, e.Bounds);
        using var pen = new Pen(Color.FromArgb(170, Cyan));
        e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        using var divider = new Pen(Line);
        e.Graphics.DrawLine(divider, e.Bounds.Right - 1, e.Bounds.Top + 6, e.Bounds.Right - 1, e.Bounds.Bottom - 7);
        var font = Display(8.5f);
        var text = (e.Header?.Text ?? "").ToUpperInvariant();
        var shown = text;
        var room = e.Bounds.Width - 14;
        while (shown.Length > 1 && SpacedWidth(e.Graphics, shown, font, 1.4f) > room) shown = shown[..^1];
        var y = e.Bounds.Y + Math.Max(0, (e.Bounds.Height - font.Height) / 2);
        DrawSpaced(e.Graphics, shown, font, new Point(e.Bounds.X + 8, y), InkDim, 1.4f);
    }

    internal sealed class MenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Panel;
        public override Color MenuItemSelected => Hover;
        public override Color MenuItemBorder => Line;
        public override Color MenuBorder => Line;
        public override Color MenuItemSelectedGradientBegin => Hover;
        public override Color MenuItemSelectedGradientEnd => Hover;
    }

    internal sealed class StripColors : ProfessionalColorTable
    {
        public override Color StatusStripGradientBegin => Chrome;
        public override Color StatusStripGradientEnd => Chrome;
        public override Color StatusStripBorder => Line;
    }

    internal sealed class BrandButton : System.Windows.Forms.Button
    {
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Accent { get; set; }

        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal bool Outline { get; set; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var hover = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
            Color back, border, ink;
            if (!Enabled) (back, border, ink) = (Ground, Line, Color.FromArgb(91, 106, 128));
            else if (Accent) (back, border, ink) = (hover ? Color.FromArgb(90, 248, 255) : Cyan, hover ? Color.White : Cyan, Ground);
            else if (Outline) (back, border, ink) = (Chrome, hover ? Cyan : CyanDeep, hover ? Cyan : InkDim);
            else (back, border, ink) = (hover ? Hover : Panel, hover ? Cyan : Line, Ink);
            var g = e.Graphics;
            using (var behind = new SolidBrush(Parent?.BackColor ?? Ground)) g.FillRectangle(behind, ClientRectangle);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 6))
            {
                using (var b = new SolidBrush(back)) g.FillPath(b, path);
                using (var pen = new Pen(border)) g.DrawPath(pen, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
    }

    internal sealed class DarkComboBox : ComboBox
    {
        internal DarkComboBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DrawMode = DrawMode.OwnerDrawFixed;
            DropDownStyle = ComboBoxStyle.DropDownList;
            ItemHeight = 30;
            BackColor = Panel;
            ForeColor = Ink;
            Font = Display(10f);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var r = ClientRectangle;
            using (var b = new SolidBrush(Enabled ? Panel : Ground)) e.Graphics.FillRectangle(b, r);
            using (var pen = new Pen(Focused ? CyanDeep : Line)) e.Graphics.DrawRectangle(pen, 0, 0, r.Width - 1, r.Height - 1);
            var text = new Rectangle(10, 0, r.Width - 34, r.Height);
            TextRenderer.DrawText(e.Graphics, SelectedItem?.ToString() ?? "", Font, text, Enabled ? Ink : InkDim, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            var cx = r.Width - 17; var cy = r.Height / 2;
            using var arrow = new Pen(Enabled ? Cyan : InkDim, 2f);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            e.Graphics.DrawLines(arrow, [new Point(cx - 5, cy - 2), new Point(cx, cy + 3), new Point(cx + 5, cy - 2)]);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var selected = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(selected ? Hover : Panel)) e.Graphics.FillRectangle(b, e.Bounds);
            var text = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, Items[e.Index]?.ToString() ?? "", Font, text, Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        }

        protected override void OnSelectedIndexChanged(EventArgs e) { base.OnSelectedIndexChanged(e); Invalidate(); }
    }
}
