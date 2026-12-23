using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ApexTiming {
    // A top-down 32-bit surface shared by GDI+ and the layered window.
    // Per-pixel alpha keeps text and logos opaque over translucent panels.
    internal sealed class LayerSurface : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapHeader {
            public uint Size;
            public int Width, Height;
            public ushort Planes, BitCount;
            public uint Compression, SizeImage;
            public int XPelsPerMeter, YPelsPerMeter;
            public uint ColorsUsed, ColorsImportant;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapInfo { public BitmapHeader Header; public uint Colors; }
        [StructLayout(LayoutKind.Sequential)]
        struct NativeSize { public int Width, Height; }
        [StructLayout(LayoutKind.Sequential)]
        struct NativePoint { public int X, Y; }
        [StructLayout(LayoutKind.Sequential, Pack=1)]
        struct Blend { public byte Operation, Flags, ConstantAlpha, AlphaFormat; }

        [DllImport("gdi32.dll",SetLastError=true)]
        static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll",SetLastError=true)]
        static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("gdi32.dll",SetLastError=true)]
        static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll",SetLastError=true)]
        static extern bool UpdateLayeredWindow(IntPtr window,IntPtr destinationDc,IntPtr destinationPoint,
            ref NativeSize size,IntPtr sourceDc,ref NativePoint sourcePoint,uint colorKey,ref Blend blend,uint flags);

        IntPtr dc, dib, previous;
        Bitmap bitmap;
        public readonly int Width, Height;
        public static byte Alpha(int percent) { return (byte)Math.Round(Math.Max(0,Math.Min(100,percent))*255.0/100); }
        public static byte WindowAlpha(Settings settings) { return settings.BackgroundOnly?(byte)255:Alpha(settings.Opacity); }
        public LayerSurface(int width,int height) {
            Width=width; Height=height;
            try {
                dc=CreateCompatibleDC(IntPtr.Zero);
                if(dc==IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                BitmapInfo info=new BitmapInfo();
                info.Header.Size=(uint)Marshal.SizeOf(typeof(BitmapHeader));
                info.Header.Width=width; info.Header.Height=-height; info.Header.Planes=1; info.Header.BitCount=32;
                IntPtr bits;
                dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
                if(dib==IntPtr.Zero || bits==IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error());
                previous=SelectObject(dc,dib);
                if(previous==IntPtr.Zero || previous==new IntPtr(-1)) throw new Win32Exception(Marshal.GetLastWin32Error());
                bitmap=new Bitmap(width,height,width*4,PixelFormat.Format32bppPArgb,bits);
            } catch { Dispose(); throw; }
        }
        public Graphics BeginDrawing() {
            Graphics g=Graphics.FromImage(bitmap);
            g.Clear(Color.Transparent); return g;
        }
        internal Color PixelAt(int x,int y) { return bitmap.GetPixel(x,y); }
        public void Present(IntPtr window,byte alpha) {
            NativeSize size=new NativeSize{Width=Width,Height=Height};
            NativePoint source=new NativePoint();
            Blend blend=new Blend{Operation=0,ConstantAlpha=alpha,AlphaFormat=1};
            // A null destination point preserves the form's current position.
            if(!UpdateLayeredWindow(window,IntPtr.Zero,IntPtr.Zero,ref size,dc,ref source,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        public void Dispose() {
            if(bitmap!=null) { bitmap.Dispose(); bitmap=null; }
            if(dc!=IntPtr.Zero && previous!=IntPtr.Zero && previous!=new IntPtr(-1)) SelectObject(dc,previous);
            previous=IntPtr.Zero;
            if(dib!=IntPtr.Zero) { DeleteObject(dib); dib=IntPtr.Zero; }
            if(dc!=IntPtr.Zero) { DeleteDC(dc); dc=IntPtr.Zero; }
        }
    }
}
