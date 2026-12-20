using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;

partial class KeyDeckHUD
{
    KeyboardSettings board;
    bool rawReady;
    bool keyboardEnabled = true;
    ToolStripMenuItem keyboardItem;
    void AddKeyboardMenu(ContextMenuStrip menu)
    {
        menu.Items.Add(new ToolStripSeparator());
        keyboardItem = new ToolStripMenuItem("Keyboard") { Checked = keyboardEnabled, CheckOnClick = true };
        keyboardItem.CheckedChanged += delegate
        {
            if (dragging == this)
                Drop();
            keyboardEnabled = keyboardItem.Checked;
            ClearKeys();
            held = mask = 0;
            SaveBoard();
            Status();
            if (!keyboardEnabled || paused)
                Hide();
            else
            {
                RefreshLayout(Environment.TickCount);
                PaintDeck();
                Show();
            }
            DrawPet();
        };
        menu.Items.Add(keyboardItem);
    }
    string BoardFile
    {
        get {
            return Path.Combine(Path.GetDirectoryName(prefs), "keyboard.txt");
        }
    }
    void LoadBoard()
    {
        rawReady = full;
        var screens = Screen.AllScreens;
        monitor = Array.FindIndex(screens, s => s.Primary);
        if (monitor < 0)
            monitor = 0;
        try
        {
            if (!File.Exists(BoardFile))
                return;
            var lines = File.ReadAllLines(BoardFile);
            int pos, percent;
            bool regular;
            if (lines.Length < 4 || !int.TryParse(lines[0], out percent) || !int.TryParse(lines[1], out pos) ||
                !bool.TryParse(lines[2], out regular))
                return;
            keyboardEnabled = lines.Length < 5 || lines[4] != bool.FalseString;
            scale = Math.Max(50, Math.Min(250, percent)) / 100f;
            corner = Math.Max(0, Math.Min(3, pos));
            full = rawReady && regular;
            int index = Array.FindIndex(screens, s => s.DeviceName == lines[3]);
            if (index >= 0)
                monitor = index;
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    void SaveBoard()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(BoardFile));
            var screens = Screen.AllScreens;
            File.WriteAllLines(BoardFile,
                               new[] { Math.Round(scale * 100).ToString(), corner.ToString(), full.ToString(),
                                       screens[Math.Min(monitor, screens.Length - 1)].DeviceName,
                                       keyboardEnabled.ToString() });
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    void ShowBoard()
    {
        if (board == null || board.IsDisposed)
            board = new KeyboardSettings(this);
        board.Show();
        board.WindowState = FormWindowState.Normal;
        board.Activate();
    }
    sealed class KeyboardSettings : Form
    {
        public KeyboardSettings(KeyDeckHUD a)
        {
            Text = "KeyDeckHUD  /  Keyboard";
            Icon = a.icon.Icon;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(19, 25, 37);
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 14, GraphicsUnit.Pixel);
            ClientSize = new Size(466, 368);
            var mint = Color.FromArgb(95, 255, 203);
            var muted = Color.FromArgb(164, 179, 201);
            Controls.Add(new Label { Text = "Keyboard", Bounds = new Rectangle(24, 18, 300, 40),
                                     Font = new Font("Segoe UI", 25, FontStyle.Bold, GraphicsUnit.Pixel) });
            var reset = new Button { Text = "Reset size", Bounds = new Rectangle(319, 20, 119, 30),
                                     FlatStyle = FlatStyle.Flat, ForeColor = mint, Cursor = Cursors.Hand };
            Controls.Add(reset);
            var readout = new Label { Bounds = new Rectangle(25, 75, 410, 26), ForeColor = mint };
            Controls.Add(readout);
            var slider = new TrackBar { Minimum = 50,
                                        Maximum = 250,
                                        SmallChange = 1,
                                        LargeChange = 10,
                                        Value = (int)Math.Round(a.scale * 100),
                                        TickStyle = TickStyle.None,
                                        Bounds = new Rectangle(16, 105, 434, 40) };
            Controls.Add(slider);
            Controls.Add(new Label { Text = "50%", Bounds = new Rectangle(25, 139, 70, 23), ForeColor = muted });
            Controls.Add(new Label { Text = "250%", Bounds = new Rectangle(398, 139, 50, 23), ForeColor = muted });
            var layout = Choice("Layout", 181, new[] { "Keyboard and arrows", "Game keys" }, a.full ? 0 : 1);
            layout.Enabled = a.rawReady;
            var display = Choice(
                "Display", 226,
                Array.ConvertAll(Screen.AllScreens, s => s.DeviceName.Substring(s.DeviceName.LastIndexOf('\\') + 1) +
                                                         "   " + s.Bounds.Width + " × " + s.Bounds.Height +
                                                         (s.Primary ? "  • primary" : "")),
                Math.Min(a.monitor, Screen.AllScreens.Length - 1));
            var position =
                Choice("Position", 271, new[] { "Top left", "Top right", "Bottom left", "Bottom right" }, a.corner);
            Controls.Add(new Label { Text = "Changes apply immediately and are saved automatically.",
                                     Bounds = new Rectangle(25, 326, 425, 29), ForeColor = muted,
                                     Font = new Font("Segoe UI", 13, GraphicsUnit.Pixel) });
            Action update = delegate
            {
                readout.Text = "Scale    " + slider.Value + "%      •      " + (int)((a.full ? 608 : 300) * a.scale) +
                               " × " + (int)((a.full ? 160 : 150) * a.scale) + " px";
            };
            update();
            var save = new Timer { Interval = 220 };
            save.Tick += delegate
            {
                save.Stop();
                a.SaveBoard();
            };
            EventHandler apply = delegate
            {
                if (layout.SelectedIndex < 0 || display.SelectedIndex < 0 || position.SelectedIndex < 0)
                    return;
                if (a.full != (layout.SelectedIndex == 0))
                {
                    a.ClearKeys();
                    a.mask = a.held = 0;
                    a.full = layout.SelectedIndex == 0;
                    a.Status();
                }
                if (display.SelectedIndex != a.monitor || position.SelectedIndex != a.corner)
                {
                    a.boardPoint = null;
                    a.SavePositions();
                }
                a.monitor = display.SelectedIndex;
                a.corner = position.SelectedIndex;
                a.scale = slider.Value / 100f;
                update();
                a.PaintDeck();
                a.DrawPet();
                save.Stop();
                save.Start();
            };
            slider.ValueChanged += apply;
            layout.SelectedIndexChanged += apply;
            display.SelectedIndexChanged += apply;
            position.SelectedIndexChanged += apply;
            reset.Click += delegate
            {
                slider.Value = 100;
            };
            FormClosed += delegate
            {
                save.Dispose();
                a.SaveBoard();
            };
        }
        ComboBox Choice(string title, int y, string[] names, int selected)
        {
            Controls.Add(new Label { Text = title, Bounds = new Rectangle(25, y + 3, 145, 27) });
            var c = new ComboBox { Bounds = new Rectangle(172, y, 265, 30), DropDownStyle = ComboBoxStyle.DropDownList,
                                   FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(43, 54, 73),
                                   ForeColor = Color.White };
            c.Items.AddRange(names);
            c.SelectedIndex = selected;
            Controls.Add(c);
            return c;
        }
    }
}
