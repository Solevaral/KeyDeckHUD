using System;
using System.IO;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class KeyDeckHUD
{
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    static extern int ReadStyle(IntPtr h, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    static extern int WriteStyle(IntPtr h, int index, int value);
    bool locked = true;
    Form dragging;
    Point grab;
    Point? boardPoint, petPoint;
    string PositionFile
    {
        get {
            return Path.Combine(Path.GetDirectoryName(prefs), "positions.txt");
        }
    }
    static Point? ParsePoint(string text)
    {
        int x, y;
        var fields = text.Split(',');
        if (fields.Length == 2 && int.TryParse(fields[0], out x) && int.TryParse(fields[1], out y) &&
            Math.Abs((long)x) < 1000000 && Math.Abs((long)y) < 1000000)
            return new Point(x, y);
        return null;
    }
    static string Encode(Point? p)
    {
        return p.HasValue ? p.Value.X + "," + p.Value.Y : "";
    }
    void SavePositions()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(PositionFile));
            File.WriteAllLines(PositionFile, new[] { Encode(boardPoint), Encode(petPoint) });
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
    static Point Fit(Point pos, Size size)
    {
        var area = Screen.FromRectangle(new Rectangle(pos, size)).WorkingArea;
        return new Point(Math.Max(area.Left, Math.Min(pos.X, area.Right - size.Width)),
                         Math.Max(area.Top, Math.Min(pos.Y, area.Bottom - size.Height)));
    }
    void PositionMenu(ContextMenuStrip menu)
    {
        try
        {
            if (File.Exists(PositionFile))
            {
                var lines = File.ReadAllLines(PositionFile);
                if (lines.Length == 2)
                {
                    boardPoint = ParsePoint(lines[0]);
                    petPoint = ParsePoint(lines[1]);
                }
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        AttachDrag(this);
        var item = new ToolStripMenuItem("Unlock to move");
        item.Click += delegate
        {
            SetLock(!locked);
            item.Text = locked ? "Unlock to move" : "Lock positions";
        };
        menu.Items.Add(item);
        menu.Items.Add("Reset positions", null, delegate {
            boardPoint = petPoint = null;
            SavePositions();
            PaintDeck();
            DrawPet();
        });
    }
    void SetLock(bool value)
    {
        if (dragging != null)
            Drop();
        locked = value;
        ApplyStyle(this);
        if (pet != null)
            ApplyStyle(pet);
        DrawPet();
    }
    void ApplyStyle(Form f)
    {
        int style = ReadStyle(f.Handle, -20);
        WriteStyle(f.Handle, -20, locked ? style | 32 : style & ~32);
        SetWindowPos(f.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37);
        f.Cursor = locked ? Cursors.Default : Cursors.SizeAll;
    }
    void AttachDrag(Form f)
    {
        f.HandleCreated += delegate
        {
            ApplyStyle(f);
        };
        if (f.IsHandleCreated)
            ApplyStyle(f);
        f.MouseDown += delegate(object sender, MouseEventArgs e)
        {
            if (locked || paused || e.Button != MouseButtons.Left)
                return;
            grab = e.Location;
            dragging = f;
            f.Capture = true;
        };
        f.MouseMove += delegate
        {
            if (dragging == f)
                MoveOverlay(Cursor.Position);
        };
        f.MouseUp += delegate(object sender, MouseEventArgs e)
        {
            if (dragging == f && e.Button == MouseButtons.Left)
                Drop();
        };
        f.MouseCaptureChanged += delegate
        {
            if (dragging == f && !f.Capture)
                Drop();
        };
    }
    void MoveOverlay(Point pointer)
    {
        if (locked || dragging == null)
            return;
        var pos = new Point(pointer.X - grab.X, pointer.Y - grab.Y);
        if (dragging == this)
            boardPoint = pos;
        else
        {
            petPoint = pos;
            lastPosition = pos;
        }
        SetWindowPos(dragging.Handle, IntPtr.Zero, pos.X, pos.Y, 0, 0, 0x15);
    }
    void Drop()
    {
        var f = dragging;
        if (f == null)
            return;
        dragging = null;
        f.Capture = false;
        if (f == this && boardPoint.HasValue)
            boardPoint = Fit(boardPoint.Value, Size);
        if (f == pet && petPoint.HasValue)
            petPoint = FitPet(petPoint.Value);
        SavePositions();
        PaintDeck();
        DrawPet();
    }
}
