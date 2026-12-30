using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
namespace Lihua {
    internal sealed class Tile : IDisposable {
        public IntPtr Bitmap;
        public int X,Y,W,H;
        internal IntPtr pixels;
        Bitmap surface;
        public Bitmap View {
            get {
                if(Bitmap==IntPtr.Zero)throw new ObjectDisposedException("tile");
                if(surface==null)surface=new Bitmap(W,H,4*W,PixelFormat.Format32bppPArgb,pixels);
                return surface;
            }
        }
        public static Tile Surface(int r) {
            int w=2*r;
            var header=new Native.DibInfo{Size=40,Width=w,Height=-w,Planes=1,Bits=32};
            var tile=new Tile{W=w,H=w,X=r,Y=r};
            tile.Bitmap=Native.CreateDIBSection(IntPtr.Zero,ref header,0,out tile.pixels,IntPtr.Zero,0);
            if(tile.Bitmap==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
            return tile;
        }
        static double Linear(byte channel){
            double v=channel/255d;
            return v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4);
        }
        // Pick the stronger of two outlines in linear light. The empty
        // preference preserves the original gray pointer and white border.
        internal static Color Outline(Color tint){
            if(tint.IsEmpty)return Color.White;
            double l=.2126*Linear(tint.R)+.7152*Linear(tint.G)+.0722*Linear(tint.B);
            return l>.199?Color.FromArgb(22,24,28):Color.White;
        }
        public static Tile Dot(int r) {return Dot(r,Color.Empty);}
        public static Tile Dot(int r,Color tint) {
            int w=2*r;
            var header=new Native.DibInfo {Size=40,Width=w,Height=-w,Planes=1,Bits=32};
            IntPtr bits;
            var t=new Tile{W=w,H=w,X=r,Y=r};
            t.Bitmap=Native.CreateDIBSection(IntPtr.Zero,ref header,0,out bits,IntPtr.Zero,0);
            if(t.Bitmap==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
            t.pixels=bits;
            using(var bmp=new Bitmap(w,w,4*w,PixelFormat.Format32bppPArgb,bits))
            using(var g=Graphics.FromImage(bmp))
            using(var rim=new SolidBrush(Outline(tint)))
            using(var ink=new SolidBrush(tint.IsEmpty?Color.FromArgb(238,110,110,110):Color.FromArgb(255,tint))){
                g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
                g.FillEllipse(rim,1,1,w-2,w-2);
                int pad=Math.Max(2,(int)Math.Round(.36*r));
                g.FillEllipse(ink,pad,pad,w-2*pad,w-2*pad);
            }
            return t;
        }
        public void Dispose() {
            if(surface!=null){surface.Dispose();surface=null;}
            if (Bitmap != IntPtr.Zero) Native.DeleteObject(Bitmap);
            Bitmap = pixels = IntPtr.Zero;
        }
    }
}
