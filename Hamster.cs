using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

partial class KeyDeckHUD
{
    sealed class Pet : Form
    {
        public Pet()
        {
            Text = "KeyDeckHUD Hamster";
            TopMost = true;
            ShowInTaskbar = false;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = new Rectangle(0, 0, 1, 1);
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
    }
    Pet pet;
    Bitmap[] sprites;
    Voice mic;
    Settings settings;
    ToolStripMenuItem hamster;
    bool noise = true, echo = false, automatic = true;
    int manual = -42, petSize = 176, shown = -1;
    Point lastPosition;
    readonly string prefs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                         "KeyDeckHUD", "voice.txt");
    void SaveVoice()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(prefs));
            File.WriteAllLines(prefs, new[] { hamster.Checked.ToString(), noise.ToString(), echo.ToString(),
                                              automatic.ToString(), manual.ToString(), petSize.ToString() });
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    void AddVoiceMenu(ContextMenuStrip menu)
    {
        hamster = new ToolStripMenuItem("Hamster") { CheckOnClick = true };
        try
        {
            if (File.Exists(prefs))
            {
                var a = File.ReadAllLines(prefs);
                if (a.Length == 6)
                {
                    hamster.Checked = bool.Parse(a[0]);
                    noise = bool.Parse(a[1]);
                    echo = bool.Parse(a[2]);
                    automatic = bool.Parse(a[3]);
                    manual = Math.Max(-75, Math.Min(-5, int.Parse(a[4])));
                    petSize = Math.Max(96, Math.Min(320, int.Parse(a[5])));
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (FormatException)
        {
        }
        catch (OverflowException)
        {
        }
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--hamster") >= 0)
        {
            hamster.Checked = true;
            SaveVoice();
        }
        hamster.CheckedChanged += delegate
        {
            SyncVoice();
            SaveVoice();
        };
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(hamster);
        menu.Items.Add("Hamster settings...", null, delegate {
            if (settings == null || settings.IsDisposed)
                settings = new Settings(this);
            settings.Show();
            settings.WindowState = FormWindowState.Normal;
            settings.Activate();
        });
        SyncVoice();
    }
    void SyncVoice()
    {
        if (mic != null)
        {
            mic.Stop();
            mic = null;
        }
        if (!hamster.Checked || paused)
        {
            if (pet != null)
                pet.Hide();
            return;
        }
        mic = new Voice { Auto = automatic, Manual = manual };
        mic.Start(noise, echo);
        if (pet == null)
        {
            pet = new Pet();
            AttachDrag(pet);
        }
        speechEnergy = 0;
        shown = -1;
        DrawPet();
        pet.Show();
        DrawPet();
    }
    readonly System.Diagnostics.Stopwatch motionClock = System.Diagnostics.Stopwatch.StartNew();
    double previousTime, speechEnergy;
    Point Motion(double time, bool talking, int level, int threshold)
    {
        double dt = Math.Max(0, Math.Min(.12, time - previousTime));
        previousTime = time;
        double target = talking ? .55 + .45 * Math.Min(1, Math.Max(0, level - threshold) / 18.0) : 0;
        speechEnergy += (target - speechEnergy) * (1 - Math.Exp(-dt / (talking ? .065 : .18)));
        double unit = Math.Min(1.45, petSize / 150.0);
        double x = 2.8 * Math.Sin(time * 1.52) + .9 * Math.Sin(time * 2.7);
        double lift = 3.0 + 2.7 * Math.Sin(time * 2.07);
        x += speechEnergy * (6.4 * Math.Sin(time * 13.7) + 2.2 * Math.Sin(time * 23.4));
        lift += speechEnergy * (9 + 6.6 * Math.Sin(time * 20.8) + 2.2 * Math.Sin(time * 31));
        return new Point((int)Math.Round(x * unit), -(int)Math.Round(lift * unit));
    }
    Rectangle petInk;
    static Rectangle VisibleBounds(Bitmap b)
    {
        int l = b.Width, t = b.Height, r = 0, d = 0;
        for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                if (b.GetPixel(x, y).A < 64)
                    continue;
                l = Math.Min(l, x);
                r = Math.Max(r, x + 1);
                t = Math.Min(t, y);
                d = Math.Max(d, y + 1);
            }
        return r > l && d > t ? Rectangle.FromLTRB(l, t, r, d) : new Rectangle(Point.Empty, b.Size);
    }
    Rectangle PetLimits(Point p)
    {
        var ink = petInk;
        ink.Offset(p);
        var screen = Screen.FromRectangle(ink).Bounds;
        return Rectangle.FromLTRB(screen.Left - petInk.Left, screen.Top - petInk.Top, screen.Right - petInk.Right,
                                  screen.Bottom - petInk.Bottom);
    }
    static Point ClampPet(Point p, Rectangle limits)
    {
        return new Point(Math.Max(limits.Left, Math.Min(limits.Right, p.X)),
                         Math.Max(limits.Top, Math.Min(limits.Bottom, p.Y)));
    }
    Point FitPet(Point p)
    {
        return ClampPet(p, PetLimits(p));
    }
    void DrawPet()
    {
        if (mic == null || pet == null)
            return;
        if (sprites == null || sprites[0].Width != petSize)
        {
            if (sprites != null)
                foreach (var old in sprites)
                    old.Dispose();
            sprites = new Bitmap[2];
            using (var stream = typeof(KeyDeckHUD).Assembly.GetManifestResourceStream("hamster.png")) using (
                var sheet = new Bitmap(stream))
            {
                for (int i = 0; i < 2; i++)
                {
                    var b = sprites[i] = new Bitmap(petSize, petSize, PixelFormat.Format32bppPArgb);
                    using (var g = Graphics.FromImage(b))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(sheet, new Rectangle(0, 0, petSize, petSize),
                                    new Rectangle(i * (sheet.Width / 2), 0, sheet.Width / 2, sheet.Height),
                                    GraphicsUnit.Pixel);
                    }
                }
            }
            petInk = Rectangle.Union(VisibleBounds(sprites[0]), VisibleBounds(sprites[1]));
            shown = -1;
        }
        var screens = Screen.AllScreens;
        var area = screens[Math.Min(monitor, screens.Length - 1)].WorkingArea;
        Point pos = new Point(area.Right - petSize - 16, area.Bottom - petSize);
        if (keyboardEnabled && corner == 3 && !boardPoint.HasValue)
            pos.Y -= (int)((full ? 160 : 150) * scale) + 26;
        int state = mic.Talking ? 1 : 0;
        if (petPoint.HasValue)
            pos = dragging == pet ? petPoint.Value : FitPet(petPoint.Value);
        if (locked)
        {
            var offset = Motion(motionClock.Elapsed.TotalSeconds, state == 1, mic.Level, mic.Threshold);
            if (petPoint.HasValue)
            {
                var limits = PetLimits(pos);
                if (pos.X == limits.Left || pos.X == limits.Right)
                    offset.X = (int)Math.Round(offset.X * speechEnergy);
                if (pos.Y == limits.Top || pos.Y == limits.Bottom)
                    offset.Y = (int)Math.Round(offset.Y * speechEnergy);
                pos.Offset(offset);
                pos = ClampPet(pos, limits);
            }
            else
                pos.Offset(offset);
        }
        if (shown == state && sprites != null && sprites[0].Width == petSize)
        {
            if (pos != lastPosition && SetWindowPos(pet.Handle, IntPtr.Zero, pos.X, pos.Y, 0, 0, 0x15))
                lastPosition = pos;
            return;
        }
        if (Present(pet.Handle, sprites[state], pos))
        {
            shown = state;
            lastPosition = pos;
        }
    }
    void CloseVoice()
    {
        if (settings != null)
            settings.Dispose();
        if (mic != null)
            mic.Stop();
        if (pet != null)
            pet.Dispose();
        if (sprites != null)
            foreach (var b in sprites)
                b.Dispose();
    }
    sealed class Meter : Control
    {
        public int Level = -80, Gate = -42;

        public Action<int> Changed;
        public Meter()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleName = "Activation threshold";
        }
        int X(int db)
        {
            return 9 + (Width - 18) * (db + 80) / 80;
        }
        void Drag(int x)
        {
            Changed(Math.Max(-75, Math.Min(-5, (int)Math.Round((x - 9) * 80.0 / (Width - 18)) - 80)));
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Capture = true;
                Drag(e.X);
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Capture && e.Button == MouseButtons.Left)
                Drag(e.X);
        }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Left || k == Keys.Right)
            {
                Drag(X(Gate) + (k == Keys.Right ? 5 : -5));
                return true;
            }
            return base.ProcessCmdKey(ref m, k);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var empty = new SolidBrush(Color.FromArgb(52, 63, 81))) using (
                var fill = new SolidBrush(Color.FromArgb(
                    95, 255, 203))) using (var faint =
                                               new SolidBrush(Color.FromArgb(
                                                   159, 175, 199))) using (var marker =
                                                                               new SolidBrush(
                                                                                   Color.FromArgb(255, 201, 97)))
            {
                for (int i = -80; i < 0; i++)
                    g.FillRectangle(i < Level ? fill : empty, X(i), 12, X(i + 1) - X(i) - 1, 16);
                g.FillRectangle(marker, X(Gate) - 1, 6, 3, 28);
                g.FillEllipse(marker, X(Gate) - 6, 1, 13, 13);
                for (int i = -80; i <= 0; i += 20)
                    g.DrawString(i.ToString(), Font, faint, X(i) - (i == 0 ? 6 : 11), 36);
            }
        }
    }
    sealed class Settings : Form
    {
        KeyDeckHUD app;
        Meter meter = new Meter();
        Label status, value, sizeText;
        CheckBox enabled, auto, ns, aec;
        Timer refresh = new Timer();
        bool updating;
        static Color mint = Color.FromArgb(95, 255, 203), muted = Color.FromArgb(164, 179, 201);
        Label Line(string text, int x, int y, int width, int pixels, Color color)
        {
            var l = new Label { Text = text, ForeColor = color,
                                Font = new Font("Segoe UI", pixels, pixels >= 18 ? FontStyle.Bold : FontStyle.Regular,
                                                GraphicsUnit.Pixel),
                                Bounds = new Rectangle(x, y, width, pixels + 14), AutoSize = false };
            Controls.Add(l);
            return l;
        }
        CheckBox Check(string text, int x, int y, int width, bool initial)
        {
            var c = new CheckBox { Text = text, Bounds = new Rectangle(x, y, width, 30), Checked = initial,
                                   Cursor = Cursors.Hand, FlatStyle = FlatStyle.Flat };
            Controls.Add(c);
            return c;
        }
        public Settings(KeyDeckHUD a)
        {
            app = a;
            Text = "KeyDeckHUD  /  Hamster";
            Icon = a.icon.Icon;
            BackColor = Color.FromArgb(19, 25, 37);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(466, 474);
            AutoScaleMode = AutoScaleMode.None;
            Line("Hamster", 24, 18, 220, 25, ForeColor);
            enabled = Check("Show hamster", 259, 21, 194, a.hamster.Checked);
            Line("Default Windows microphone", 25, 61, 310, 14, muted);
            status = Line("", 25, 85, 420, 15, mint);
            value = Line("", 25, 123, 410, 14, ForeColor);
            meter.Bounds = new Rectangle(19, 151, 428, 60);
            meter.Font = new Font("Segoe UI", 11, FontStyle.Regular, GraphicsUnit.Pixel);
            Controls.Add(meter);
            auto = Check("Automatic threshold", 25, 214, 220, a.automatic);
            Line("Drag the gold marker for manual activation.", 25, 247, 417, 13, muted);
            ns = Check("Noise suppression", 25, 285, 206, a.noise);
            aec = Check("Echo cancellation", 246, 285, 200, a.echo);
            sizeText = Line("", 25, 339, 417, 14, ForeColor);
            var size = new TrackBar { Minimum = 96,
                                      Maximum = 320,
                                      Value = a.petSize,
                                      TickStyle = TickStyle.None,
                                      SmallChange = 8,
                                      LargeChange = 16,
                                      Bounds = new Rectangle(16, 365, 434, 40) };
            Controls.Add(size);
            Line("Only the animation uses these filters. No audio is saved.", 25, 424, 422, 13, muted);
            enabled.CheckedChanged += delegate
            {
                if (!updating)
                    a.hamster.Checked = enabled.Checked;
            };
            auto.CheckedChanged += delegate
            {
                a.automatic = auto.Checked;
                if (a.mic != null)
                    a.mic.Auto = a.automatic;
                a.SaveVoice();
            };
            meter.Changed = delegate(int db)
            {
                a.manual = db;
                if (a.mic != null)
                    a.mic.Manual = db;
                auto.Checked = false;
                UpdateMeter();
                a.SaveVoice();
            };
            ns.CheckedChanged += delegate
            {
                a.noise = ns.Checked;
                a.SyncVoice();
                a.SaveVoice();
            };
            aec.CheckedChanged += delegate
            {
                a.echo = aec.Checked;
                a.SyncVoice();
                a.SaveVoice();
            };
            size.ValueChanged += delegate
            {
                a.petSize = size.Value;
                a.DrawPet();
                a.SaveVoice();
            };
            var retry = new Button { Text = "Retry", Bounds = new Rectangle(345, 56, 96, 28),
                                     FlatStyle = FlatStyle.Flat, ForeColor = mint };
            retry.Click += delegate
            {
                a.SyncVoice();
            };
            Controls.Add(retry);
            retry.BringToFront();
            refresh.Interval = 45;
            refresh.Tick += delegate
            {
                UpdateMeter();
            };
            refresh.Start();
            UpdateMeter();
        }
        void UpdateMeter()
        {
            var v = app.mic;
            updating = true;
            enabled.Checked = app.hamster.Checked;
            updating = false;
            status.Text = app.paused  ? "Overlay paused"
                          : v == null ? "Microphone off"
                                      : v.Error ?? (v.Frames == 0 ? "Starting..."
                                                    : v.Talking   ? "Speaking"
                                                                  : "Listening");
            status.ForeColor = v != null && v.Error != null ? Color.Salmon : mint;
            meter.Level = v == null ? -80 : v.Level;
            meter.Gate = app.automatic ? (v == null ? -48 : v.Threshold) : app.manual;
            value.Text = "Input   " + meter.Level + " dBFS                  Threshold   " + meter.Gate + " dBFS";
            sizeText.Text = "Hamster size    " + app.petSize + " px";
            meter.Invalidate();
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                refresh.Dispose();
            base.Dispose(disposing);
        }
    }
}
