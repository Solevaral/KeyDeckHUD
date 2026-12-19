using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

class KeyDeckHUD : Form
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int k);
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    [DllImport("user32.dll")]
    static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dest, ref Point pos, ref Size size, IntPtr src,
                                           ref Point origin, uint key, ref Blend blend, uint flags);
    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);
    [StructLayout(LayoutKind.Sequential)]
    struct Blend
    {
        public byte op, flags, alpha, format;
    }
    protected override CreateParams CreateParams
    {
        get {
            var p = base.CreateParams;
            p.ExStyle |= 0x8080020;
            return p;
        }
    }
    protected override bool ShowWithoutActivation
    {
        get {
            return true;
        }
    }
    readonly int[] keys = { 81, 87, 69, 82, 65, 83, 68, 70, 1, 2, 16, 17, 32, 67, 86 };
    readonly string[] labels = "Q W E R A S D F LMB RMB Shift Ctrl Space C V".Split();
    readonly int[] last = new int[15];
    int held, mask, corner = 2, monitor, prevTick;
    float scale = 1;
    bool paused, hot;
    NotifyIcon icon = new NotifyIcon();
    System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    ToolStripMenuItem toggle;
    [StructLayout(LayoutKind.Sequential)]
    struct Device
    {
        public ushort page, usage;
        public uint flags;
        public IntPtr target;
    }
    [DllImport("user32.dll")]
    static extern bool RegisterRawInputDevices(Device[] d, uint n, uint size);
    [DllImport("user32.dll")]
    static extern uint GetRawInputData(IntPtr h, uint command, IntPtr data, ref uint size, uint header);
    class Cap
    {
        public int code;
        public string label;
        public RectangleF box;
    }
    System.Collections.Generic.List<Cap> caps = new System.Collections.Generic.List<Cap>();
    bool full = true, dirty;
    bool[] active = new bool[260], lit = new bool[260];
    int[] time = new int[260];
    void Row(float x, float y, int code, string names)
    {
        foreach (string item in names.Split())
        {
            string[] a = item.Split(':');
            float w = a.Length > 1 ? int.Parse(a[1]) / 4f : 1, h = a.Length > 2 ? int.Parse(a[2]) / 4f : 1;
            caps.Add(new Cap { code = code++, label = a[0],
                               box = new RectangleF(2 + x * 32, 2 + y * 32, w * 32 - 4, h * 32 - 4) });
            x += w;
        }
    }
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr window, IntPtr pid);
    [DllImport("user32.dll")]
    static extern IntPtr GetKeyboardLayout(uint thread);
    [DllImport("user32.dll")]
    static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[] layouts);
    [DllImport("user32.dll")]
    static extern uint MapVirtualKeyEx(uint key, uint mode, IntPtr layout);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int ToUnicodeEx(uint vk, uint scan, byte[] state, System.Text.StringBuilder result, int length,
                                  uint flags, IntPtr layout);
    IntPtr current;
    int languageTick;
    readonly int[] gameCodes = { 16, 17, 18, 19, 30, 31, 32, 33, 0, 0, 0, 0, 0, 46, 47 };
    readonly string[] symbols = new string[260];
    void RefreshLayout(int now)
    {
        if (current != IntPtr.Zero && unchecked((uint)(now - languageTick)) < 100)
            return;
        languageTick = now;
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero)
            return;
        SetLayout(GetKeyboardLayout(GetWindowThreadProcessId(window, IntPtr.Zero)));
    }
    void SetLayout(IntPtr layout)
    {
        if (current == layout || layout == IntPtr.Zero)
            return;
        current = layout;
        dirty = true;
        // Translate fixed key positions with an empty modifier state. Flag 4 preserves dead keys.
        var state = new byte[256];
        foreach (var c in caps)
        {
            symbols[c.code] = c.label;
            if (c.code == 14 || c.code >= 58 || c.label.Length != 1)
                continue;
            var result = new System.Text.StringBuilder(8);
            uint scan = (uint)c.code, vk = MapVirtualKeyEx(scan, 1, layout);
            if (ToUnicodeEx(vk, scan, state, result, 8, 4, layout) == 1 && !Char.IsControl(result[0]))
                symbols[c.code] = result.ToString().ToUpperInvariant();
        }
    }
    void LayoutKeys()
    {
        Row(0, 0, 1, "Esc");
        Row(1, 0, 41, "~");
        Row(2, 0, 2, "1 2 3 4 5 6 7 8 9 0 - = ⌫");
        Row(0, 1, 15, "Tab:6 Q W E R T Y U I O P [ ]");
        Row(13.5f, 1, 43, @"\:6");
        Row(0, 2, 58, "Caps:7");
        Row(1.75f, 2, 30, "A S D F G H J K L ; '");
        Row(12.75f, 2, 28, "Enter:9");
        Row(0, 3, 42, "Shift:9");
        Row(2.25f, 3, 44, "Z X C V B N M , . / Shift:11");
        Row(0, 4, 29, "Ctrl:5");
        Row(1.25f, 4, 219, "Win:5");
        Row(2.5f, 4, 56, "Alt:5 Space:25");
        Row(10, 4, 184, "Alt:5");
        Row(11.25f, 4, 220, "Win:5 ≡:5");
        Row(13.75f, 4, 157, "Ctrl:5");
        Row(16.625f, 3, 200, "↑");
        Row(15.625f, 4, 203, "←");
        Row(16.625f, 4, 208, "↓");
        Row(17.625f, 4, 205, "→");
        Row(15.25f, 0, 256, "LMB:5:11 MMB:5:11 RMB:5:11");

        var check = new System.Collections.Generic.HashSet<int>();
        foreach (var c in caps)
            if (!check.Add(c.code))
                throw new Exception(c.label);
        if (check.Count != 69)
            throw new Exception(check.Count.ToString());
    }
    readonly IntPtr rawBuffer = Marshal.AllocHGlobal(64);
    int wheel, wheelTick;
    void TrackWheel(short delta, int now)
    {
        if (delta == 0)
            return;
        wheelTick = now;
        int direction = Math.Sign(delta);
        if (wheel != direction)
        {
            wheel = direction;
            dirty = true;
        }
    }
    void ExpireScroll(int now)
    {
        if (wheel != 0 && unchecked((uint)(now - wheelTick)) >= 220)
        {
            wheel = 0;
            dirty = true;
        }
    }
    void Raw(IntPtr handle)
    {
        uint size = 64, header = (uint)(8 + 2 * IntPtr.Size);
        IntPtr buf = rawBuffer;
        uint received = GetRawInputData(handle, 0x10000003, buf, ref size, header);
        if (received > 64 || received < header + 16)
            return;
        int type = Marshal.ReadInt32(buf);
        if (type == 0)
        {
            // RAWMOUSE stores the signed wheel delta immediately after the button flags.
            if ((Marshal.ReadInt16(buf, (int)header + 4) & 0x400) != 0)
                TrackWheel(Marshal.ReadInt16(buf, (int)header + 6), Environment.TickCount);
            return;
        }
        if (type != 1 || !full)
            return;
        int off = (int)header, k = Marshal.ReadInt16(buf, off), flags = Marshal.ReadInt16(buf, off + 2),
            vk = Marshal.ReadInt16(buf, off + 6);
        if (vk == 255 || k < 1 || k > 127)
            return;
        k = vk == 19 ? 255 : vk == 144 ? 69 : vk == 44 ? 183 : k + ((flags & 2) != 0 ? 128 : 0);
        active[k] = (flags & 1) == 0 && k != 255 && k != 183;
        if ((flags & 1) == 0 || k == 183)
        {
            time[k] = Environment.TickCount;
            if (!lit[k])
                dirty = lit[k] = true;
        }
    }
    void ClearKeys()
    {
        wheel = 0;
        Array.Clear(active, 0, 260);
        Array.Clear(lit, 0, 260);
    }
    void Poll(int now)
    {
        active[256] = GetAsyncKeyState(1) < 0;
        active[257] = GetAsyncKeyState(4) < 0;
        active[258] = GetAsyncKeyState(2) < 0;
        foreach (var c in caps)
        {
            int i = c.code;
            if (active[i])
                time[i] = now;
            bool on = active[i] || (lit[i] && unchecked((uint)(now - time[i])) < 100);
            if (on != lit[i])
            {
                dirty = true;
                lit[i] = on;
            }
        }
        if (dirty)
        {
            dirty = false;
            PaintDeck();
        }
    }
    Bitmap Keyboard()
    {
        var bmp = new Bitmap((int)(608 * scale), (int)(160 * scale), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp)) using (
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center,
                                         FormatFlags = StringFormatFlags.NoWrap | StringFormatFlags.NoClip })
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(scale, scale);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            foreach (var c in caps)
            {
                bool down = lit[c.code], move = c.label.Length == 1 && "WASD".Contains(c.label);
                Color mint = Color.FromArgb(95, 255, 203);
                using (var shape = Round(c.box, 10)) using (
                    var fill = new SolidBrush(
                        down
                            ? mint
                            : Color.FromArgb(
                                  221, 15, 20,
                                  32))) using (var edge =
                                                   new Pen(
                                                       move ? mint : Color.FromArgb(104, 255, 255, 255),
                                                       1)) using (var ink =
                                                                      new SolidBrush(
                                                                          down ? Color.Black
                                                                          : move
                                                                              ? mint
                                                                              : Color
                                                                                    .White)) using (var font =
                                                                                                        new Font(
                                                                                                            "Segoe UI",
                                                                                                            c.label.Length ==
                                                                                                                    1
                                                                                                                ? 14
                                                                                                            : c.label.Length ==
                                                                                                                        3 &&
                                                                                                                    c.box.Width <
                                                                                                                        30
                                                                                                                ? 10
                                                                                                                : 12,
                                                                                                            FontStyle
                                                                                                                .Bold,
                                                                                                            GraphicsUnit
                                                                                                                .Pixel))
                {
                    g.FillPath(fill, shape);
                    g.DrawPath(edge, shape);
                    if (c.code == 257)
                    {
                        var label = c.box;
                        label.Y -= 15;
                        g.DrawString("MMB", font, ink, label, fmt);
                        label.Y += 30;
                        using (var arrowFont = new Font("Segoe UI", 22, FontStyle.Bold, GraphicsUnit.Pixel)) using (
                            var wheelInk = new SolidBrush(down         ? Color.Black
                                                          : wheel != 0 ? mint
                                                                       : Color.FromArgb(164, 178, 200)))
                            g.DrawString(wheel > 0   ? "↑"
                                         : wheel < 0 ? "↓"
                                                     : "↕",
                                         arrowFont, wheelInk, label, fmt);
                    }
                    else
                        g.DrawString(symbols[c.code] ?? c.label, font, ink, c.box, fmt);
                }
            }
        }
        return bmp;
    }

    public KeyDeckHUD()
    {
        LayoutKeys();
        Text = "KeyDeckHUD";
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        Bounds = new Rectangle(0, 0, 1, 1);
    }
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (!RegisterRawInputDevices(new Device[] { new Device { page = 1, usage = 6, flags = 256, target = Handle },
                                                    new Device { page = 1, usage = 2, flags = 256, target = Handle } },
                                     2, (uint)Marshal.SizeOf(typeof(Device))))
            full = false;
        hot = RegisterHotKey(Handle, 1, 0x4003, 0x79);
        var menu = new ContextMenuStrip();
        toggle = new ToolStripMenuItem();
        toggle.Click += delegate
        {
            Toggle();
        };
        menu.Items.Add(toggle);
        var mode = new ToolStripMenuItem("Keyboard and arrows") { Checked = full, CheckOnClick = true, Enabled = full };
        mode.Click += delegate
        {
            full = mode.Checked;
            ClearKeys();
            mask = held = 0;
            Status();
            PaintDeck();
        };
        menu.Items.Add(mode);
        var screens = new ToolStripMenuItem("Display");
        var all = Screen.AllScreens;
        for (int i = 0; i < all.Length; i++)
        {
            int j = i;
            if (all[i].Primary)
                monitor = i;
            screens.DropDownItems.Add((i + 1) + (all[i].Primary ? " • primary" : ""), null, delegate {
                monitor = j;
                PaintDeck();
            });
        }
        menu.Items.Add(screens);
        var corners = new ToolStripMenuItem("Position");
        string[] names = { "Top left", "Top right", "Bottom left", "Bottom right" };
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            corners.DropDownItems.Add(names[i], null, delegate {
                corner = j;
                PaintDeck();
            });
        }
        menu.Items.Add(corners);
        var sizes = new ToolStripMenuItem("Size");
        foreach (int n in new int[] { 75, 100, 125, 150, 200 })
        {
            int j = n;
            sizes.DropDownItems.Add(j + "%", null, delegate {
                scale = j / 100f;
                PaintDeck();
            });
        }
        menu.Items.Add(sizes);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit", null, delegate { Close(); });
        icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        icon.ContextMenuStrip = menu;
        icon.DoubleClick += delegate
        {
            Toggle();
        };
        icon.Visible = true;
        RefreshLayout(Environment.TickCount);
        Status();
        PaintDeck();
        timer.Interval = 15;
        timer.Tick += TickKeys;
        timer.Start();
    }
    void Status()
    {
        toggle.Text = (paused ? "Show" : "Hide and pause") + (hot ? "    Ctrl+Alt+F10" : "");
        icon.Text = "KeyDeckHUD • " + (paused ? "Paused" : (full ? "Keyboard and arrows" : "Game keys"));
    }
    void Toggle()
    {
        ClearKeys();
        paused = !paused;
        held = mask = 0;
        Status();
        if (paused)
        {
            timer.Stop();
            Hide();
        }
        else
        {
            PaintDeck();
            Show();
            timer.Start();
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 255 && !paused && !Disposing && !IsDisposed)
            Raw(m.LParam);
        if (m.Msg == 0x312 && m.WParam.ToInt32() == 1)
        {
            Toggle();
            return;
        }
        base.WndProc(ref m);
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Dispose();
        paused = true;
        Marshal.FreeHGlobal(rawBuffer);
        icon.Visible = false;
        icon.Dispose();
        if (hot)
            UnregisterHotKey(Handle, 1);
        base.OnFormClosed(e);
    }
    void TickKeys(object sender, EventArgs e)
    {
        int now = Environment.TickCount, next = 0;
        RefreshLayout(now);
        ExpireScroll(now);
        if (full)
            Poll(now);
        else
        {
            for (int i = 0; i < keys.Length; i++)
            {
                int bit = 1 << i;
                if (GetAsyncKeyState(keys[i]) < 0)
                {
                    last[i] = now;
                    held |= bit;
                }
                else if (unchecked((uint)(now - last[i])) > 95)
                    held &= ~bit;
                next |= held & bit;
            }
            if (dirty || mask != next)
            {
                dirty = false;
                mask = next;
                PaintDeck();
            }
        }
        if (unchecked((uint)(now - prevTick)) > 1500)
        {
            prevTick = now;
            SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 19);
        }
    }
    static GraphicsPath Round(RectangleF r, float d)
    {
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
    Bitmap Render()
    {
        if (full)
            return Keyboard();
        var bmp = new Bitmap((int)(300 * scale), (int)(150 * scale), PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp)) using (
            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.ScaleTransform(scale, scale);
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for (int i = 0; i < keys.Length; i++)
            {
                int x = i < 8 ? i % 4 : i < 10 ? i - 4 : i < 13 ? i - 10 : i - 9, y = i < 8 ? i / 4 : i < 10 ? 0 : 2;
                var r = new RectangleF(3 + 50 * x, 3 + 50 * y, i == 12 ? 94 : 44, i == 8 || i == 9 ? 94 : 44);
                bool down = (mask & (1 << i)) != 0, move = i == 1 || (i >= 4 && i <= 6);
                Color mint = Color.FromArgb(95, 255, 203);
                using (var shape = Round(r, 16)) using (
                    var fill = new SolidBrush(
                        down
                            ? mint
                            : Color.FromArgb(
                                  218, 15, 20,
                                  32))) using (var edge =
                                                   new Pen(
                                                       down   ? Color.White
                                                       : move ? Color.FromArgb(170, mint)
                                                              : Color.FromArgb(98, 255, 255, 255),
                                                       1.3f)) using (var ink =
                                                                         new SolidBrush(
                                                                             down ? Color.FromArgb(9, 34, 32)
                                                                             : move
                                                                                 ? mint
                                                                                 : Color
                                                                                       .White)) using (var font =
                                                                                                           new Font(
                                                                                                               "Segoe" +
                                                                                                                   " " +
                                                                                                                   "UI",
                                                                                                               labels[i].Length ==
                                                                                                                       1
                                                                                                                   ? 19
                                                                                                               : i == 12
                                                                                                                   ? 16
                                                                                                                   : 13,
                                                                                                               FontStyle
                                                                                                                   .Bold,
                                                                                                               GraphicsUnit
                                                                                                                   .Pixel))
                {
                    g.FillPath(fill, shape);
                    g.DrawPath(edge, shape);
                    if (i == 8 || i == 9)
                    {
                        float a = r.X + 13, b = r.Y + 23;
                        using (var mouse = Round(new RectangleF(a, b, 18, 26), 16)) using (var pen = new Pen(ink, 1.6f))
                        {
                            g.DrawPath(pen, mouse);
                            g.DrawLine(pen, a, b + 11, a + 18, b + 11);
                            g.DrawLine(pen, a + 9, b, a + 9, b + 11);
                            g.SetClip(mouse);
                            g.FillRectangle(ink, a + (i == 8 ? 0 : 9), b, 9, 11);
                            g.ResetClip();
                        }
                        r.Y += 18;
                    }
                    if (i == 8 && wheel != 0)
                    {
                        var tip = r;
                        tip.Y -= 52;
                        g.DrawString(wheel > 0 ? "↑" : "↓", font, ink, tip, fmt);
                    }
                    g.DrawString(symbols[gameCodes[i]] ?? labels[i], font, ink, r, fmt);
                }
            }
        }
        return bmp;
    }
    void PaintDeck()
    {
        using (var b = Render())
        {
            var screens = Screen.AllScreens;
            var area = screens[Math.Min(monitor, screens.Length - 1)].WorkingArea;
            Point pos = new Point((corner & 1) == 0 ? area.Left + 22 : area.Right - b.Width - 22,
                                  corner < 2 ? area.Top + 22 : area.Bottom - b.Height - 22),
                  zero = Point.Empty;
            Size size = b.Size;
            var blend = new Blend { alpha = 255, format = 1 };
            var dc = CreateCompatibleDC(IntPtr.Zero);
            var hb = b.GetHbitmap(Color.FromArgb(0));
            var old = SelectObject(dc, hb);
            bool ok = UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0, ref blend, 2);
            SelectObject(dc, old);
            DeleteObject(hb);
            DeleteDC(dc);
            if (!ok)
                Close();
        }
    }
    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDPIAware();
        Application.EnableVisualStyles();
        if (args.Length == 1 && args[0] == "preview")
        {
            using (var f = new KeyDeckHUD())
            {
                var layouts = new IntPtr[64];
                int n = GetKeyboardLayoutList(layouts.Length, layouts);
                f.TrackWheel(-120, 0);
                if (f.wheel != -1)
                    throw new Exception("Wheel down");
                f.ExpireScroll(220);
                if (f.wheel != 0)
                    throw new Exception("Wheel timeout");
                f.TrackWheel(120, 250);
                if (f.wheel != 1)
                    throw new Exception("Wheel up");
                f.lit[17] = f.lit[32] = f.lit[256] = true;
                for (int i = 0; i < n; i++)
                {
                    f.SetLayout(layouts[i]);
                    using (var b = f.Render())
                        b.Save("layout-" + (layouts[i].ToInt64() & 65535) + ".png", ImageFormat.Png);
                }
            }
            return;
        }
        bool first;
        using (var gate = new Mutex(true, "Local\\KeyDeckHUDInstance", out first))
        {
            if (first)
                Application.Run(new KeyDeckHUD());
        }
    }
}
