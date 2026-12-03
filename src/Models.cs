using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;

namespace ScreenshotBasket
{
    internal enum CaptureMode
    {
        Multi = 0,
        Single = 1
    }

    internal sealed class Shot : IDisposable
    {
        public readonly Guid Id = Guid.NewGuid();
        public readonly Bitmap Image;
        public Shot(Bitmap image) { Image = image; }
        public void Dispose() { Image.Dispose(); }
    }

    internal sealed class Basket : IDisposable
    {
        public const int MaximumCount = 20;
        public const long MaximumBytes = 128L * 1024 * 1024;
        public readonly List<Shot> Shots = new List<Shot>();
        public long Bytes { get { return Shots.Sum(shot => (long)shot.Image.Width * shot.Image.Height * 4); } }

        // The caller retains ownership if this fails; successful Add transfers it.
        public void Add(Bitmap image)
        {
            if (Shots.Count >= MaximumCount) throw new InvalidOperationException("这一组最多 20 张，复制后可继续截下一组。");
            if (Bytes + (long)image.Width * image.Height * 4 > MaximumBytes)
                throw new InvalidOperationException("这一组内存已满，请先复制。这张没有加入。");
            Shots.Add(new Shot(image));
        }

        public void Remove(Guid id)
        {
            Shot shot = Shots.Find(item => item.Id == id);
            if (shot == null) return;
            Shots.Remove(shot);
            shot.Dispose();
        }

        public void Move(Guid id, int direction)
        {
            int index = Shots.FindIndex(item => item.Id == id);
            int target = index + direction;
            if (Math.Abs(direction) != 1 || index < 0 || target < 0 || target >= Shots.Count) return;
            Shot shot = Shots[index];
            Shots[index] = Shots[target];
            Shots[target] = shot;
        }

        public void Clear() { foreach (Shot shot in Shots) shot.Dispose(); Shots.Clear(); }
        public void Dispose() { Clear(); }

        public static Rectangle Normalize(Point first, Point last, Size bounds)
        {
            int left = Math.Max(0, Math.Min(bounds.Width, Math.Min(first.X, last.X)));
            int top = Math.Max(0, Math.Min(bounds.Height, Math.Min(first.Y, last.Y)));
            int right = Math.Max(0, Math.Min(bounds.Width, Math.Max(first.X, last.X)));
            int bottom = Math.Max(0, Math.Min(bounds.Height, Math.Max(first.Y, last.Y)));
            return Rectangle.FromLTRB(left, top, right, bottom);
        }

        public Bitmap CreateCollage()
        {
            if (Shots.Count == 0) throw new InvalidOperationException("先截几张图。");
            int width = Shots.Max(shot => shot.Image.Width);
            long height = Shots.Sum(shot => (long)shot.Image.Height) + 16L * (Shots.Count - 1);
            if (width > 16384 || height > 16384 || width * height > 32000000)
                throw new InvalidOperationException("拼图太大，请减少图片，或使用多张图片复制。");
            Bitmap result = new Bitmap(width, (int)height, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(result))
            {
                graphics.Clear(Color.White);
                int y = 0;
                foreach (Shot shot in Shots)
                {
                    graphics.DrawImageUnscaled(shot.Image, (width - shot.Image.Width) / 2, y);
                    y += shot.Image.Height + 16;
                }
            }
            return result;
        }
    }
}
