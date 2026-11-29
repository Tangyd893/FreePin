using System;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FreePin.Imaging;
using DrawingGraphics = System.Drawing.Graphics;
using DrawingGraphicsUnit = System.Drawing.GraphicsUnit;
using DrawingPixelFormat = System.Drawing.Imaging.PixelFormat;
using DrawingRectangle = System.Drawing.Rectangle;

namespace FreePin.Annotations
{
    public enum MosaicMode
    {
        Pixelate,
        Blur
    }

    public sealed class MosaicAnnotation : Annotation
    {
        private BitmapSource _pixelated;
        private bool _dirty = true;
        private MosaicMode _mode = MosaicMode.Pixelate;

        public Rect Area { get; set; }

        public MosaicMode Mode
        {
            get { return _mode; }
            set
            {
                if (_mode == value) return;
                _mode = value;
                _dirty = true;
            }
        }

        public override Rect Bounds
        {
            get { return Area; }
        }

        public override bool HitTest(Point point, double tolerance)
        {
            Rect outer = Area;
            outer.Inflate(tolerance, tolerance);
            return outer.Contains(point);
        }

        public override void Draw(DrawingContext dc, BitmapSource source)
        {
            if (_pixelated == null)
            {
                var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(100, 60, 60, 60));
                brush.Freeze();
                dc.DrawRectangle(brush, null, Area);
                return;
            }

            dc.DrawImage(_pixelated, Area);
        }

        public void EnsureMosaic(System.Drawing.Bitmap source)
        {
            if (!_dirty && _pixelated != null)
                return;
            _dirty = false;
            _pixelated = null;

            if (source == null || Area.Width < 2 || Area.Height < 2)
                return;

            try
            {
                int x = (int)Math.Round(Area.X);
                int y = (int)Math.Round(Area.Y);
                int width = (int)Math.Round(Area.Width);
                int height = (int)Math.Round(Area.Height);
                if (x < 0)
                {
                    width += x;
                    x = 0;
                }
                if (y < 0)
                {
                    height += y;
                    y = 0;
                }
                width = Math.Min(width, source.Width - x);
                height = Math.Min(height, source.Height - y);
                if (width < 2 || height < 2)
                    return;

                if (Mode == MosaicMode.Blur)
                {
                    _pixelated = CreateBlur(source, new DrawingRectangle(x, y, width, height));
                    return;
                }

                int block = Math.Max(5, Math.Min(12, Math.Min(width, height) / 24));
                int smallWidth = Math.Max(1, width / block);
                int smallHeight = Math.Max(1, height / block);

                using (var small = new System.Drawing.Bitmap(smallWidth, smallHeight, DrawingPixelFormat.Format32bppArgb))
                {
                    using (DrawingGraphics graphics = DrawingGraphics.FromImage(small))
                    {
                        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        graphics.PixelOffsetMode = PixelOffsetMode.Half;
                        graphics.CompositingMode = CompositingMode.SourceCopy;
                        graphics.DrawImage(source, new DrawingRectangle(0, 0, smallWidth, smallHeight),
                            new DrawingRectangle(x, y, width, height), DrawingGraphicsUnit.Pixel);
                    }

                    using (var final = new System.Drawing.Bitmap(width, height, DrawingPixelFormat.Format32bppArgb))
                    {
                        using (DrawingGraphics graphics = DrawingGraphics.FromImage(final))
                        {
                            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                            graphics.PixelOffsetMode = PixelOffsetMode.Half;
                            graphics.CompositingMode = CompositingMode.SourceCopy;
                            graphics.DrawImage(small, new DrawingRectangle(0, 0, width, height));
                        }

                        _pixelated = ImageUtil.ToBitmapSource(final);
                    }
                }
            }
            catch (Exception ex)
            {
                FreePin.Services.Log.Error("生成马赛克失败", ex);
                _pixelated = null;
            }
        }

        private static BitmapSource CreateBlur(System.Drawing.Bitmap source, DrawingRectangle rect)
        {
            using (var crop = new System.Drawing.Bitmap(rect.Width, rect.Height, DrawingPixelFormat.Format32bppArgb))
            {
                using (DrawingGraphics graphics = DrawingGraphics.FromImage(crop))
                {
                    graphics.CompositingMode = CompositingMode.SourceCopy;
                    graphics.DrawImage(source, new DrawingRectangle(0, 0, rect.Width, rect.Height), rect,
                        DrawingGraphicsUnit.Pixel);
                }

                System.Drawing.Imaging.BitmapData data = crop.LockBits(
                    new DrawingRectangle(0, 0, crop.Width, crop.Height),
                    System.Drawing.Imaging.ImageLockMode.ReadWrite, DrawingPixelFormat.Format32bppArgb);
                try
                {
                    int stride = data.Stride;
                    byte[] bytes = new byte[stride * crop.Height];
                    System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                    int radius = Math.Max(2, Math.Min(14, Math.Min(crop.Width, crop.Height) / 24));
                    BoxBlur(bytes, crop.Width, crop.Height, stride, radius, true);
                    BoxBlur(bytes, crop.Width, crop.Height, stride, radius, false);
                    System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
                }
                finally
                {
                    crop.UnlockBits(data);
                }
                return ImageUtil.ToBitmapSource(crop);
            }
        }

        private static void BoxBlur(byte[] bytes, int width, int height, int stride, int radius, bool horizontal)
        {
            if (radius <= 0) return;
            byte[] source = (byte[])bytes.Clone();
            if (horizontal)
            {
                for (int y = 0; y < height; y++)
                {
                    int row = y * stride;
                    for (int x = 0; x < width; x++)
                    {
                        int r = 0, g = 0, b = 0, a = 0, count = 0;
                        int x0 = Math.Max(0, x - radius), x1 = Math.Min(width - 1, x + radius);
                        for (int sx = x0; sx <= x1; sx++)
                        {
                            int offset = row + sx * 4;
                            b += source[offset]; g += source[offset + 1]; r += source[offset + 2]; a += source[offset + 3];
                            count++;
                        }
                        int target = row + x * 4;
                        bytes[target] = (byte)(b / count);
                        bytes[target + 1] = (byte)(g / count);
                        bytes[target + 2] = (byte)(r / count);
                        bytes[target + 3] = (byte)(a / count);
                    }
                }
            }
            else
            {
                for (int x = 0; x < width; x++)
                {
                    int column = x * 4;
                    for (int y = 0; y < height; y++)
                    {
                        int r = 0, g = 0, b = 0, a = 0, count = 0;
                        int y0 = Math.Max(0, y - radius), y1 = Math.Min(height - 1, y + radius);
                        for (int sy = y0; sy <= y1; sy++)
                        {
                            int offset = sy * stride + column;
                            b += source[offset]; g += source[offset + 1]; r += source[offset + 2]; a += source[offset + 3];
                            count++;
                        }
                        int target = y * stride + column;
                        bytes[target] = (byte)(b / count);
                        bytes[target + 1] = (byte)(g / count);
                        bytes[target + 2] = (byte)(r / count);
                        bytes[target + 3] = (byte)(a / count);
                    }
                }
            }
        }

        public override void Move(double dx, double dy)
        {
            Area = new Rect(Area.X + dx, Area.Y + dy, Area.Width, Area.Height);
            _dirty = true;
        }

        public override Annotation Clone()
        {
            var clone = new MosaicAnnotation { Area = Area, _dirty = true, Mode = Mode };
            CopyStyleTo(clone);
            return clone;
        }
    }
}
