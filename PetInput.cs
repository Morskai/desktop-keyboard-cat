using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace KeyboardCat
{
    // Match the down bits in RAWMOUSE.usButtonFlags. Each up bit is one place higher.
    [Flags]
    internal enum MouseButtonMask
    {
        None = 0, Left = 0x1, Right = 0x4, Middle = 0x10, X1 = 0x40, X2 = 0x100
    }

    // A passive animation input source. The US-style legends describe the drawn
    // keycaps. Modifier state, text composition and foreground windows are unused.
    internal sealed class PetInput : IDisposable
    {
        public event Action<int, string, float, bool> KeyChanged;
        public event Action<MouseButtonMask, MouseButtonMask> MouseChanged;
        public static Point CursorPosition { get { return Cursor.Position; } }

        private const int WmInput = 0x00FF;
        private const uint RidInput = 0x10000003;
        private const uint InputSink = 0x0100;
        private const uint Remove = 1;
        private const int ButtonDownMask = 0x155; // left, right, middle, X1, X2
        private static readonly uint HeaderSize = (uint)Marshal.SizeOf(typeof(RawHeader));
        private static readonly uint PacketSize = (uint)Marshal.SizeOf(typeof(RawPacket));
        private static readonly Dictionary<int, Keycap> Keycaps = BuildKeycaps();
        private readonly HashSet<int> heldKeys = new HashSet<int>();
        private MouseButtonMask heldMouseButtons;
        private LastInputInfo sessionInput = new LastInputInfo { Size = (uint)Marshal.SizeOf(typeof(LastInputInfo)) };
        private bool disposed;

        public PetInput(IntPtr window)
        {
            if (window == IntPtr.Zero) throw new ArgumentException("Missing input window", "window");
            if (!Register(window, InputSink)) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        // Sample once per existing animation frame. Windows tracks the whole
        // session, including fine movement, wheels and keys with no drawn cap.
        public bool HasNewActivity()
        {
            uint previous = sessionInput.Time;
            return GetLastInputInfo(ref sessionInput) && sessionInput.Time != previous;
        }

        public void ProcessMessage(ref Message message)
        {
            if (disposed || message.Msg != WmInput) return;
            uint capacity = PacketSize;
            RawPacket packet;
            uint read = GetRawInputData(message.LParam, RidInput, out packet, ref capacity, HeaderSize);
            if (read == uint.MaxValue || read < HeaderSize) return;
            if (packet.Header.Type == 0 && read >= HeaderSize + 6)
            {
                HandleMouse(packet.Data.MouseButtons);
            }
            else if (packet.Header.Type == 1 && read >= HeaderSize + 16)
            {
                HandleKey(packet.Data);
            }
        }

        private void HandleKey(RawData data)
        {
            if (data.MakeCode == 0xFF || data.VirtualKey >= 0xFF) return;
            int scan = data.MakeCode & 0x7F;
            int prefix = data.Flags & 6;
            if (data.MakeCode == 0)
            {
                // Some keyboards supply only a virtual key. Recover its scan
                // position without translating it into typed text.
                uint mapped = MapVirtualKey(data.VirtualKey, 4); // MAPVK_VK_TO_VSC_EX
                scan = (int)(mapped & 0x7F);
                if (prefix == 0 && (mapped >> 8) == 0xE0) prefix = 2;
                if (prefix == 0 && (mapped >> 8) == 0xE1) prefix = 4;
                // Windows may map navigation VKs to the overlapping keypad
                // scan without an E0 prefix when the device omitted the scan.
                if ((data.VirtualKey >= 0x21 && data.VirtualKey <= 0x28) ||
                    data.VirtualKey == 0x2D || data.VirtualKey == 0x2E) prefix = 2;
                // Some keyboard layouts leave F13–F24 unmapped.
                if (data.VirtualKey >= 0x7C && data.VirtualKey <= 0x87)
                {
                    scan = data.VirtualKey == 0x87 ? 0x76 : 0x64 + data.VirtualKey - 0x7C;
                    prefix = 0;
                }
            }
            // VK_PAUSE and Num Lock can both arrive with make code 0x45.
            if (scan == 0x45 && data.VirtualKey == 0x13) prefix = 4;
            if (prefix == 2) scan += 0x100;
            else if (prefix == 4) scan += 0x200;
            Keycap cap;
            if (!Keycaps.TryGetValue(scan, out cap)) return;
            bool down = (data.Flags & 1) == 0;
            bool changed = down ? heldKeys.Add(scan) : heldKeys.Remove(scan);
            if (changed && KeyChanged != null) KeyChanged(scan, cap.Label, cap.X, down);
        }

        private void HandleMouse(ushort flags)
        {
            MouseButtonMask before = heldMouseButtons;
            var down = (MouseButtonMask)(flags & ButtonDownMask);
            var up = (MouseButtonMask)((flags >> 1) & ButtonDownMask);
            heldMouseButtons = (before | down) & ~up;
            var pressed = down & ~before; // A single report can contain both down and up.
            var changed = MouseChanged;
            if (changed != null && (before != heldMouseButtons || pressed != MouseButtonMask.None))
                changed(heldMouseButtons, pressed);
        }

        public void Reset()
        {
            int[] keys = new int[heldKeys.Count];
            heldKeys.CopyTo(keys);
            heldKeys.Clear();
            bool mouseWasDown = heldMouseButtons != MouseButtonMask.None;
            heldMouseButtons = MouseButtonMask.None;
            foreach (int scan in keys)
            {
                Keycap cap = Keycaps[scan];
                if (KeyChanged != null) KeyChanged(scan, cap.Label, cap.X, false);
            }
            if (mouseWasDown && MouseChanged != null) MouseChanged(MouseButtonMask.None, MouseButtonMask.None);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Register(IntPtr.Zero, Remove);
            Reset();
            KeyChanged = null;
            MouseChanged = null;
        }

        private struct Keycap
        {
            public readonly string Label;
            public readonly float X;
            public Keycap(string label, float x) { Label = label; X = x; }
        }

        private static Dictionary<int, Keycap> BuildKeycaps()
        {
            var caps = new Dictionary<int, Keycap>();
            AddRow(caps, 0x02, .10f, .066f, "1 2 3 4 5 6 7 8 9 0 - =");
            AddRow(caps, 0x10, .14f, .066f, "Q W E R T Y U I O P [ ]");
            AddRow(caps, 0x1E, .16f, .066f, "A S D F G H J K L ; '");
            AddRow(caps, 0x2C, .19f, .066f, "Z X C V B N M , . /");
            AddRow(caps, 0x3B, .13f, .066f, "F1 F2 F3 F4 F5 F6 F7 F8 F9 F10");
            caps[0x01] = new Keycap("Esc", .03f);
            caps[0x0E] = new Keycap("Bksp", .92f);
            caps[0x0F] = new Keycap("Tab", .06f);
            caps[0x1C] = new Keycap("Enter", .90f);
            caps[0x1D] = new Keycap("Ctrl", .04f);
            caps[0x29] = new Keycap("`", .03f);
            caps[0x2A] = new Keycap("Shift", .07f);
            caps[0x2B] = new Keycap("\\", .91f);
            caps[0x36] = new Keycap("Shift", .88f);
            caps[0x38] = new Keycap("Alt", .22f);
            caps[0x39] = new Keycap("Space", .48f);
            caps[0x3A] = new Keycap("Caps", .06f);
            caps[0x45] = new Keycap("Num", .89f);
            caps[0x145] = new Keycap("Num", .89f);
            caps[0x46] = new Keycap("ScrLk", .92f);
            caps[0x146] = new Keycap("Break", .95f);
            caps[0x54] = new Keycap("PrtSc", .90f);
            caps[0x56] = new Keycap("Intl", .15f);
            caps[0x57] = new Keycap("F11", .80f);
            caps[0x58] = new Keycap("F12", .86f);
            AddRow(caps, 0x64, .13f, .066f, "F13 F14 F15 F16 F17 F18 F19 F20 F21 F22 F23");
            caps[0x76] = new Keycap("F24", .86f);
            caps[0x11C] = new Keycap("NumEnter", .97f);
            caps[0x11D] = new Keycap("Ctrl", .85f);
            caps[0x138] = new Keycap("Alt", .71f);
            caps[0x137] = new Keycap("PrtSc", .90f);
            caps[0x15B] = new Keycap("Win", .13f);
            caps[0x15C] = new Keycap("Win", .78f);
            caps[0x15D] = new Keycap("Menu", .83f);
            caps[0x245] = new Keycap("Pause", .95f);
            caps[0x21D] = new Keycap("Pause", .95f);
            caps[0x147] = new Keycap("Home", .94f);
            caps[0x148] = new Keycap("↑", .94f);
            caps[0x149] = new Keycap("PgUp", .98f);
            caps[0x14B] = new Keycap("←", .88f);
            caps[0x14D] = new Keycap("→", .98f);
            caps[0x14F] = new Keycap("End", .94f);
            caps[0x150] = new Keycap("↓", .94f);
            caps[0x151] = new Keycap("PgDn", .98f);
            caps[0x152] = new Keycap("Ins", .89f);
            caps[0x153] = new Keycap("Del", .90f);
            // The miniature board has no numeric pad. Distinct legends keep
            // the right paw on its side instead of finding the top-row digit.
            AddRow(caps, 0x47, .86f, .035f, "Num7 Num8 Num9 Num-");
            AddRow(caps, 0x4B, .86f, .035f, "Num4 Num5 Num6 Num+");
            AddRow(caps, 0x4F, .86f, .035f, "Num1 Num2 Num3");
            caps[0x52] = new Keycap("Num0", .88f);
            caps[0x53] = new Keycap("Num.", .94f);
            caps[0x37] = new Keycap("Num*", .96f);
            caps[0x135] = new Keycap("Num/", .94f);
            caps[0x59] = new Keycap("Num=", .94f);
            return caps;
        }

        private static void AddRow(Dictionary<int, Keycap> caps, int firstScan, float firstX, float spacing, string keys)
        {
            string[] labels = keys.Split(' ');
            for (int i = 0; i < labels.Length; i++) caps[firstScan + i] = new Keycap(labels[i], firstX + i * spacing);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo
        {
            public uint Size, Time;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawDevice
        {
            public ushort UsagePage, Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawHeader
        {
            public uint Type, Size;
            public IntPtr Device, WParam;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct RawData
        {
            [FieldOffset(0)] public ushort MakeCode;
            [FieldOffset(2)] public ushort Flags;
            [FieldOffset(4)] public ushort MouseButtons;
            [FieldOffset(6)] public ushort VirtualKey;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RawPacket
        {
            public RawHeader Header;
            public RawData Data;
        }

        private static bool Register(IntPtr target, uint flags)
        {
            var devices = new[] {
                new RawDevice { UsagePage = 1, Usage = 2, Flags = flags, Target = target },
                new RawDevice { UsagePage = 1, Usage = 6, Flags = flags, Target = target }
            };
            return RegisterRawInputDevices(devices, (uint)devices.Length, (uint)Marshal.SizeOf(typeof(RawDevice)));
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterRawInputDevices([In] RawDevice[] devices, uint count, uint size);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetLastInputInfo(ref LastInputInfo info);

        [DllImport("user32.dll")]
        private static extern uint GetRawInputData(IntPtr raw, uint command, out RawPacket packet, ref uint capacity, uint headerSize);

        [DllImport("user32.dll", EntryPoint = "MapVirtualKeyW")]
        private static extern uint MapVirtualKey(uint key, uint mapType);
    }
}
