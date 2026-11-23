using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KeyboardCat
{
    internal sealed class PetWindow : Form
    {
        private const int WsExTransparent = 0x20;
        private const string RunSubkey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValue = "桌面键盘猫";
        private static readonly int[] SizeOptions = { 50, 60, 75, 100, 125 };
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly PetPose pose = new PetPose();
        private readonly PetMotion motion;
        private readonly Timer timer = new Timer { Interval = 32 };
        private readonly ContextMenuStrip petMenu = new ContextMenuStrip();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly ToolStripMenuItem hints = new ToolStripMenuItem("显示按键名称") { Checked = true };
        private readonly ToolStripMenuItem through = new ToolStripMenuItem("鼠标穿透");
        private readonly ToolStripMenuItem sizes = new ToolStripMenuItem("大小");
        private readonly ToolStripMenuItem startup = new ToolStripMenuItem("开机启动");
        private readonly string settingsPath = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ??
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "桌面键盘猫", "window.txt");
        private PetInput input;
        private LayerSurface surface;
        private Point dragOffset, lastCursor, pressPoint;
        private bool dragging, ready;
        private int percent = 75;
        private uint dpi = 96;
        private double blinkAt = 2.8, petUntil = -5;
        private readonly Random random = new Random();

        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr window, int index, int value);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);

        public PetWindow()
        {
            motion = new PetMotion(pose);
            Text = "桌面键盘猫";
            FormBorderStyle = FormBorderStyle.None;
            Cursor = Cursors.Hand;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Text = Text;
            tray.Icon = Icon;
            tray.ContextMenuStrip = petMenu;
            tray.DoubleClick += delegate { ReturnToCorner(); };
            ConfigureMenu();
            var saved = LoadPosition();
            Location = saved.GetValueOrDefault(Screen.FromPoint(Cursor.Position).WorkingArea.Location);
            Size = new Size(PetArt.CanvasWidth * percent / 100, PetArt.CanvasHeight * percent / 100);
            dpi = GetDpiForWindow(Handle);
            ResizePet();
            if (saved.HasValue) Location = KeepVisible(saved.Value, Screen.FromPoint(saved.Value).WorkingArea);
            else ReturnToCorner();
            lastCursor = PetInput.CursorPosition;
            timer.Tick += delegate { Animate(); };
            SystemEvents.SessionSwitch += SessionChanged;
        }

        private void ConfigureMenu()
        {
            foreach (int level in SizeOptions)
            {
                int choice = level;
                sizes.DropDownItems.Add(level + "%", null, delegate
                {
                    Point bottomRight = new Point(Right, Bottom);
                    var area = Screen.FromControl(this).WorkingArea;
                    percent = choice;
                    ResizePet();
                    Location = KeepVisible(new Point(bottomRight.X - Width, bottomRight.Y - Height), area);
                    RememberWindow();
                });
            }
            hints.CheckOnClick = true;
            hints.CheckedChanged += delegate
            {
                if (!hints.Checked) pose.Bubbles.Clear();
                if (ready) RememberWindow();
            };
            through.CheckOnClick = true;
            through.CheckedChanged += delegate
            {
                int style = GetWindowLong(Handle, -20);
                SetWindowLong(Handle, -20, through.Checked ? style | WsExTransparent : style & ~WsExTransparent);
            };
            startup.Click += delegate { UpdateStartup(!startup.Checked); };
            petMenu.Items.AddRange(new ToolStripItem[] { sizes, hints, through, startup });
            petMenu.Items.Add("回到屏幕右下角", null, delegate { ReturnToCorner(); RememberWindow(); });
            petMenu.Items.Add(new ToolStripSeparator());
            petMenu.Items.Add("退出", null, delegate { Close(); });
            petMenu.Opening += delegate
            {
                foreach (ToolStripMenuItem item in sizes.DropDownItems) item.Checked = item.Text == percent + "%";
                UpdateStartup(null);
            };
        }

        // Opening the menu only reads Windows' registration. A click updates
        // this executable's per-user entry and then reads back its state.
        private void UpdateStartup(bool? requested)
        {
            string command = "\"" + Application.ExecutablePath + "\"";
            try
            {
                using (RegistryKey key = requested == true
                    ? Registry.CurrentUser.CreateSubKey(RunSubkey)
                    : Registry.CurrentUser.OpenSubKey(RunSubkey, requested == false))
                {
                    if (requested == true) key.SetValue(StartupValue, command, RegistryValueKind.String);
                    if (key != null && requested == false) key.DeleteValue(StartupValue, false);
                    string saved = key == null ? null : key.GetValue(StartupValue) as string;
                    startup.Checked = string.Equals(saved, command, StringComparison.OrdinalIgnoreCase);
                }
                startup.Enabled = true;
                startup.ToolTipText = "";
            }
            catch (Exception error)
            {
                if (!(error is UnauthorizedAccessException || error is System.Security.SecurityException || error is IOException))
                    throw;
                startup.Enabled = false;
                startup.ToolTipText = "Windows 无法访问当前账户的启动项。";
                if (requested.HasValue)
                    MessageBox.Show("开机启动设置未能保存。\n" + error.Message, Text,
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80000 | 0x08000000 | 0x80; // layered, no activation, tool window
                if (through != null && through.Checked) cp.ExStyle |= WsExTransparent;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            input = new PetInput(Handle);
            input.KeyChanged += OnKey;
            input.MouseChanged += OnMouseButton;
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            DetachInput();
            base.OnHandleDestroyed(e);
        }

        private void DetachInput()
        {
            if (input == null) return;
            input.KeyChanged -= OnKey;
            input.MouseChanged -= OnMouseButton;
            input.Dispose();
            input = null;
            motion.Reset();
        }

        private void SessionChanged(object sender, SessionSwitchEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.SessionUnlock)
                BeginInvoke(new Action(delegate
                {
                    if (input != null) input.Reset();
                    motion.Reset();
                    petUntil = -5;
                }));
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            ready = true;
            Animate();
            tray.Visible = true;
            timer.Start();
        }

        private void ResizePet()
        {
            double scale = percent / 100.0 * Math.Max(96u, dpi) / 96.0;
            Size = new Size((int)Math.Round(PetArt.CanvasWidth * scale), (int)Math.Round(PetArt.CanvasHeight * scale));
        }

        private Point KeepVisible(Point p, Rectangle area)
        {
            return new Point(Math.Max(area.Left, Math.Min(p.X, area.Right - Width)),
                Math.Max(area.Top, Math.Min(p.Y, area.Bottom - Height)));
        }

        private void ReturnToCorner()
        {
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = KeepVisible(new Point(area.Right - Width - 16, area.Bottom - Height - 12), area);
        }

        private Point? LoadPosition()
        {
            try
            {
                if (!File.Exists(settingsPath)) return null;
                string[] fields = File.ReadAllText(settingsPath).Trim().Split(',');
                int x, y, scale;
                if ((fields.Length == 3 || fields.Length == 4) && int.TryParse(fields[0], out x) && int.TryParse(fields[1], out y)
                    && int.TryParse(fields[2], out scale))
                {
                    // The former smallest preset now opens at 50%, including older saved positions.
                    if (scale == 30) scale = 50;
                    if (Array.IndexOf(SizeOptions, scale) < 0) return null;
                    percent = scale;
                    if (fields.Length == 4) hints.Checked = fields[3] != "0";
                    return new Point(x, y);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }

        private void RememberWindow()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
                File.WriteAllText(settingsPath, string.Join(",", Left, Top, percent, hints.Checked ? 1 : 0));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        protected override void WndProc(ref Message message)
        {
            if (input != null) input.ProcessMessage(ref message);
            if (message.Msg == 0x21) { message.Result = (IntPtr)3; return; } // WM_MOUSEACTIVATE
            base.WndProc(ref message);
            if (message.Msg == 0x02E0 && ready)
            {
                dpi = GetDpiForWindow(Handle);
                ResizePet();
                Location = KeepVisible(Location, Screen.FromControl(this).WorkingArea);
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            dragging = true;
            pressPoint = Cursor.Position;
            if (TouchesHead(e.Location)) petUntil=clock.Elapsed.TotalSeconds+1.8;
            dragOffset = e.Location;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;
            Point cursor = Cursor.Position;
            if (NearPress(cursor)) return;
            petUntil = -5;
            Location = new Point(cursor.X - dragOffset.X, cursor.Y - dragOffset.Y);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) dragging = false;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) petMenu.Show(Cursor.Position);
            if (e.Button != MouseButtons.Left) return;
            dragging = false;
            Capture = false;
            Location = KeepVisible(Location, Screen.FromControl(this).WorkingArea);
            RememberWindow();
        }

        private bool NearPress(Point point)
        {
            var slop = SystemInformation.DragSize;
            return Math.Abs(point.X-pressPoint.X) <= slop.Width/2 &&
                Math.Abs(point.Y-pressPoint.Y) <= slop.Height/2;
        }

        private bool TouchesHead(Point p)
        {
            double x = (p.X * (double)PetArt.CanvasWidth/Width + 18)/.78;
            double y = (p.Y * (double)PetArt.CanvasHeight/Height + 83.5)/.78;
            double centerX=247+(-89+18*pose.LookX)*pose.Lean+(8+34*pose.LookX)*pose.Typing;
            double dx = (x-centerX)/76, dy = (y-(206+23*pose.Lean+35*pose.Typing))/67;
            return dx*dx+dy*dy < 1;
        }

        private void OnKey(int scan, string label, float x, bool down)
        {
            motion.Key(scan,label,x,down,clock.Elapsed.TotalSeconds);
            if (ready) timer.Interval = 16;
        }

        private void OnMouseButton(MouseButtonMask held, MouseButtonMask pressed)
        {
            motion.MouseButton(held,pressed,clock.Elapsed.TotalSeconds);
            if (ready) timer.Interval = 16;
        }

        private static double Aim(double delta, double distance)
        {
            return delta / Math.Sqrt(delta * delta + distance * distance);
        }

        private void Animate()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (input != null && input.HasNewActivity()) motion.NoteActivity(now);
            var cursor = PetInput.CursorPosition;
            if (dragging) lastCursor=cursor;
            else if (Math.Abs(cursor.X-lastCursor.X)+Math.Abs(cursor.Y-lastCursor.Y) > 2)
            {
                motion.MouseMove(now);
                lastCursor=cursor;
            }
            motion.Step(now,Aim(cursor.X-(Left+Width*.485),Width*.64),
                Aim(cursor.Y-(Top+Height*.195),Height*.65),now<petUntil,hints.Checked);
            if (now > blinkAt + .25) blinkAt = now + 2.8 + random.NextDouble() * 3.0;
            if (now >= blinkAt && now < blinkAt+.22)
                pose.Blink=Math.Max(pose.Blink,Math.Sin(Math.PI*(now-blinkAt)/.22));
            if (surface == null || surface.Size != Size)
            {
                if (surface != null) surface.Dispose();
                surface = new LayerSurface(Size);
            }
            surface.Paint(Handle, Location, pose);
            timer.Interval = motion.Moving || (now>blinkAt-.12 && now<blinkAt+.28) ? 16 : 45;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ready = false;
                SystemEvents.SessionSwitch -= SessionChanged;
                DetachInput();
                timer.Dispose();
                tray.Visible = false;
                tray.Dispose();
                petMenu.Dispose();
                if (surface != null) { surface.Dispose(); surface = null; }
            }
            base.Dispose(disposing);
        }
    }
}
