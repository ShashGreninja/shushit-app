using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace PrivacyScanner
{
    /// <summary>The icon Windows itself shows for an app.</summary>
    static class AppIcon
    {
        public static BitmapSource For(AppRow app)
        {
            string source = app.Id;
            if (!app.IsDesktop)
            {
                Package p = Package.Find(app.Id);
                if (p == null || p.AppId == null) return null;
                source = @"shell:AppsFolder\" + p.AppId;
            }
            else if (!File.Exists(source)) return null;

            IShellItemImageFactory factory;
            Guid wanted = typeof(IShellItemImageFactory).GUID;
            if (SHCreateItemFromParsingName(source, IntPtr.Zero, ref wanted, out factory) != 0) return null;
            IntPtr bitmap;
            if (factory.GetImage(new SIZE { Width = 48, Height = 48 }, 0x4 /* icon only */, out bitmap) != 0) return null;
            try
            {
                BitmapSource image = Imaging.CreateBitmapSourceFromHBitmap(bitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                return image;
            }
            finally { DeleteObject(bitmap); }
        }

        /// <summary>From 0 for a black logo to 1 for a white one, ignoring the transparent parts.</summary>
        public static double Brightness(BitmapSource image)
        {
            var plain = new FormatConvertedBitmap(image, System.Windows.Media.PixelFormats.Bgra32, null, 0);
            var pixels = new byte[plain.PixelWidth * plain.PixelHeight * 4];
            plain.CopyPixels(pixels, plain.PixelWidth * 4, 0);
            double light = 0, seen = 0;
            for (int i = 0; i < pixels.Length; i += 4)
            {
                double alpha = pixels[i + 3] / 255.0;
                light += alpha * (pixels[i] * 0.07 + pixels[i + 1] * 0.72 + pixels[i + 2] * 0.21) / 255;
                seen += alpha;
            }
            return seen == 0 ? 0.5 : light / seen;
        }

        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int Width, Height; }

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr bitmap); }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string path, IntPtr context, ref Guid id, out IShellItemImageFactory item);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    }
}
