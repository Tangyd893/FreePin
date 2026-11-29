using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FreePin.Native;
using FreePin.Services;

namespace FreePin.Imaging
{
    public static class ImageUtil
    {
        public static BitmapSource LoadBitmapSource(string path, int decodePixelWidth = 0)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
                image.StreamSource = stream;
                if (decodePixelWidth > 0)
                    image.DecodePixelWidth = decodePixelWidth;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }

        public static BitmapSource ToBitmapSource(Bitmap bitmap)
        {
            return FreePin.Services.ScreenCapture.ToBitmapSource(bitmap);
        }

        public static Bitmap ToBitmap(BitmapSource source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            BitmapSource converted = source;
            if (source.Format != PixelFormats.Bgra32 && source.Format != PixelFormats.Bgr32)
            {
                converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
                converted.Freeze();
            }

            int width = converted.PixelWidth;
            int height = converted.PixelHeight;
            var bitmap = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = width * 4;
                byte[] pixels = new byte[stride * height];
                converted.CopyPixels(pixels, stride, 0);
                for (int y = 0; y < height; y++)
                {
                    IntPtr destination = IntPtr.Add(data.Scan0, y * data.Stride);
                    System.Runtime.InteropServices.Marshal.Copy(pixels, y * stride, destination, stride);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            return bitmap;
        }

        public static BitmapSource ScaleDown(BitmapSource source, int maxDimension)
        {
            if (source == null || source.PixelWidth <= maxDimension && source.PixelHeight <= maxDimension)
                return source;

            double scale = Math.Min((double)maxDimension / source.PixelWidth,
                (double)maxDimension / source.PixelHeight);
            var transformed = new TransformedBitmap(source, new ScaleTransform(scale, scale));
            transformed.Freeze();
            return transformed;
        }

        public static void SaveImage(BitmapSource source, string path, string format, int jpegQuality)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));
            if (string.IsNullOrWhiteSpace(path))
                throw new ArgumentException("保存路径为空。", nameof(path));

            string directory = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
                System.IO.Directory.CreateDirectory(directory);

            string normalized = (format ?? "png").Trim().ToLowerInvariant();
            BitmapEncoder encoder;
            if (normalized == "jpg" || normalized == "jpeg")
            {
                var jpeg = new JpegBitmapEncoder();
                jpeg.QualityLevel = Math.Max(60, Math.Min(100, jpegQuality));
                encoder = jpeg;
            }
            else if (normalized == "bmp")
            {
                encoder = new BmpBitmapEncoder();
            }
            else
            {
                encoder = new PngBitmapEncoder();
            }

            encoder.Frames.Add(BitmapFrame.Create(source));
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                encoder.Save(stream);
            }
        }

        public static void SavePng(BitmapSource source, string path)
        {
            SaveImage(source, path, "png", 92);
        }

        public static void SavePng(Bitmap bitmap, string path)
        {
            bitmap.Save(path, ImageFormat.Png);
        }

        /// <summary>
        /// Writes the image to the clipboard as CF_DIB.
        /// WPF's Clipboard.SetImage() goes through OLE and blocks for a full
        /// second per attempt when another process is holding the clipboard; on
        /// this machine that turned "press Enter" into a 5 s freeze. The Win32
        /// path copies the pixels once and gives up after ~70 ms so the capture
        /// flow never stalls.
        /// </summary>
        public static void CopyToClipboard(BitmapSource source)
        {
            if (source == null)
                throw new ArgumentNullException(nameof(source));

            int width = source.PixelWidth;
            int height = source.PixelHeight;
            if (width <= 0 || height <= 0)
                throw new InvalidOperationException("截图区域无效。");

            BitmapSource frame = source;
            if (frame.Format != PixelFormats.Bgra32 &&
                frame.Format != PixelFormats.Pbgra32 &&
                frame.Format != PixelFormats.Bgr32)
            {
                var converted = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                converted.Freeze();
                frame = converted;
            }

            int stride = width * 4;
            int imageSize = stride * height;
            var pixels = new byte[imageSize];
            frame.CopyPixels(pixels, stride, 0);

            int headerSize = Marshal.SizeOf(typeof(BitmapInfoHeader));
            IntPtr handle = NativeMethods.GlobalAlloc(NativeMethods.GmemMoveable,
                (UIntPtr)(uint)(headerSize + imageSize));
            if (handle == IntPtr.Zero)
                throw new OutOfMemoryException("剪贴板缓冲区申请失败。");

            IntPtr target = NativeMethods.GlobalLock(handle);
            if (target == IntPtr.Zero)
            {
                NativeMethods.GlobalFree(handle);
                throw new OutOfMemoryException("剪贴板缓冲区锁定失败。");
            }

            try
            {
                var header = new BitmapInfoHeader
                {
                    Size = (uint)headerSize,
                    Width = width,
                    Height = height,
                    Planes = 1,
                    BitCount = 32,
                    Compression = 0,
                    SizeImage = (uint)imageSize
                };
                Marshal.StructureToPtr(header, target, false);

                // CF_DIB rows are bottom-up.
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy(pixels, y * stride,
                        IntPtr.Add(target, headerSize + (height - 1 - y) * stride), stride);
                }
            }
            finally
            {
                NativeMethods.GlobalUnlock(handle);
            }

            if (!SetClipboardDib(handle))
            {
                NativeMethods.GlobalFree(handle);
                throw new InvalidOperationException("剪贴板被其他程序占用，未能复制。");
            }
        }

        /// <summary>
        /// Hands the DIB to the clipboard. Ownership of <paramref name="dib"/> is
        /// transferred to the system on success.
        /// </summary>
        private static bool SetClipboardDib(IntPtr dib)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                if (NativeMethods.OpenClipboard(IntPtr.Zero))
                {
                    try
                    {
                        if (!NativeMethods.EmptyClipboard())
                            return false;
                        if (NativeMethods.SetClipboardData(NativeMethods.CfDib, dib) != IntPtr.Zero)
                            return true;
                        Log.Warn("SetClipboardData(CF_DIB) 失败");
                        return false;
                    }
                    finally
                    {
                        NativeMethods.CloseClipboard();
                    }
                }

                System.Threading.Thread.Sleep(12);
            }

            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfoHeader
        {
            public uint Size;
            public int Width;
            public int Height;
            public ushort Planes;
            public ushort BitCount;
            public uint Compression;
            public uint SizeImage;
            public int XPelsPerMeter;
            public int YPelsPerMeter;
            public uint ClrUsed;
            public uint ClrImportant;
        }

        public static BitmapSource LoadIconSource()
        {
            using (Stream stream = typeof(ImageUtil).Assembly.GetManifestResourceStream("FreePin.freepin.ico"))
            {
                if (stream == null)
                    return null;
                BitmapFrame frame = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                frame.Freeze();
                return frame;
            }
        }

        public static Icon LoadTrayIcon()
        {
            using (Stream stream = typeof(ImageUtil).Assembly.GetManifestResourceStream("FreePin.freepin.ico"))
            {
                if (stream == null)
                    return SystemIcons.Application;
                using (var icon = new Icon(stream))
                {
                    return (Icon)icon.Clone();
                }
            }
        }

        public static string HumanFileSize(long bytes)
        {
            if (bytes < 1024)
                return bytes + " B";
            if (bytes < 1024 * 1024)
                return (bytes / 1024.0).ToString("0.0") + " KB";
            return (bytes / (1024.0 * 1024.0)).ToString("0.0") + " MB";
        }

        public static Bitmap CreateBitmapFromPixels(int width, int height, System.Drawing.Imaging.PixelFormat format)
        {
            return new Bitmap(width, height, format);
        }

        public static void DeleteHBitmap(IntPtr hBitmap)
        {
            if (hBitmap != IntPtr.Zero)
                NativeMethods.DeleteObject(hBitmap);
        }
    }
}
