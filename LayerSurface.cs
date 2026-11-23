using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace KeyboardCat
{
    // GDI+ paints premultiplied pixels straight into the DIB used by UpdateLayeredWindow.
    internal sealed class LayerSurface : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo
        {
            public int HeaderSize, Width, Height;
            public short Planes, BitsPerPixel;
            public uint Compression, ImageSize;
            public int XPixelsPerMeter, YPixelsPerMeter;
            public uint ColorsUsed, ColorsImportant;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct Blend
        {
            public byte Op, Flags, Alpha, Format;
        }

        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info, uint usage, out IntPtr pixels, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen, ref Point destination, ref Size size, IntPtr source, ref Point origin, uint colorKey, ref Blend blend, uint flags);

        private IntPtr dc, dib, old;
        private Bitmap bitmap;
        private Graphics graphics;
        public readonly Size Size;

        public LayerSurface(Size size)
        {
            Size = size;
            try
            {
                dc = CreateCompatibleDC(IntPtr.Zero);
                if (dc == IntPtr.Zero) throw new Win32Exception();
                var info = new BitmapInfo { HeaderSize = Marshal.SizeOf(typeof(BitmapInfo)), Width = size.Width, Height = -size.Height, Planes = 1, BitsPerPixel = 32 };
                IntPtr pixels;
                dib = CreateDIBSection(dc, ref info, 0, out pixels, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero) throw new Win32Exception();
                old = SelectObject(dc, dib);
                if (old == IntPtr.Zero || old == new IntPtr(-1)) throw new Win32Exception();
                bitmap = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, pixels);
                graphics = Graphics.FromImage(bitmap);
                graphics.PageUnit = GraphicsUnit.Pixel;
                graphics.ScaleTransform((float)size.Width / PetArt.CanvasWidth, (float)size.Height / PetArt.CanvasHeight);
            }
            catch { Dispose(); throw; }
        }

        public void Paint(IntPtr window, Point destination, PetPose pose)
        {
            graphics.Clear(Color.Transparent);
            var saved = graphics.Save();
            try { PetArt.Draw(graphics, pose); }
            finally { graphics.Restore(saved); }
            graphics.Flush(System.Drawing.Drawing2D.FlushIntention.Sync);
            var origin = Point.Empty;
            var size = Size;
            var blend = new Blend { Alpha = 255, Format = 1 };
            if (!UpdateLayeredWindow(window, IntPtr.Zero, ref destination, ref size, dc, ref origin, 0, ref blend, 2))
                throw new Win32Exception();
        }

        public void Dispose()
        {
            if (graphics != null) { graphics.Dispose(); graphics = null; }
            if (bitmap != null) { bitmap.Dispose(); bitmap = null; }
            if (old != IntPtr.Zero && old != new IntPtr(-1)) { SelectObject(dc, old); old = IntPtr.Zero; }
            if (dib != IntPtr.Zero) { DeleteObject(dib); dib = IntPtr.Zero; }
            if (dc != IntPtr.Zero) { DeleteDC(dc); dc = IntPtr.Zero; }
        }
    }
}
