using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace ScreenshotBasket
{
    // A compressed, immutable retry copy. No disk writes or clipboard reads.
    internal sealed class RecoveryGroup
    {
        private readonly byte[][] images;
        public DateTime Expires;
        public int Count { get { return images.Length; } }

        public RecoveryGroup(Basket source, DateTime now)
        {
            List<byte[]> buffers = new List<byte[]>();
            long total = 0;
            foreach (Shot shot in source.Shots)
                using (MemoryStream stream = new MemoryStream())
                {
                    shot.Image.Save(stream, ImageFormat.Png);
                    total += stream.Length;
                    if (total > Basket.MaximumBytes)
                        throw new InvalidOperationException("这组图片太大，请减少几张再复制。");
                    buffers.Add(stream.ToArray());
                }
            images = buffers.ToArray();
            Expires = now.AddMinutes(20);
        }

        public Basket Restore()
        {
            Basket basket = new Basket();
            try
            {
                foreach (byte[] buffer in images)
                    using (MemoryStream stream = new MemoryStream(buffer, false))
                    using (Bitmap decoded = new Bitmap(stream))
                    {
                        Bitmap detached = new Bitmap(decoded);
                        try { basket.Add(detached); }
                        catch { detached.Dispose(); throw; }
                    }
                return basket;
            }
            catch { basket.Dispose(); throw; }
        }
    }

    internal sealed class BasketSession : IDisposable
    {
        public Basket Current { get; private set; }
        public bool IsCopied { get; private set; }
        public RecoveryGroup LastCopy { get; private set; }
        private DateTime copiedUntil;

        public BasketSession() { Current = new Basket(); }

        public void Add(Bitmap image)
        {
            if (!IsCopied) { Current.Add(image); return; }
            // Validate before retiring the old basket. Cancelled captures never reach Add.
            Basket next = new Basket();
            try { next.Add(image); }
            catch { next.Dispose(); throw; }
            Current.Dispose();
            Current = next;
            IsCopied = false;
        }

        public void ReplaceSingle(Bitmap image)
        {
            Basket next = new Basket();
            try { next.Add(image); }
            catch { next.Dispose(); throw; }
            Current.Dispose();
            Current = next;
            IsCopied = false;
        }

        public void ReopenForMulti()
        {
            if (Current.Shots.Count > 0 && IsCopied) IsCopied = false;
        }

        public void Copy(Action<Basket> publish, DateTime now)
        {
            if (Current.Shots.Count == 0) throw new InvalidOperationException("先截几张图。");
            RecoveryGroup recovery = new RecoveryGroup(Current, now);
            publish(Current); // Failure must leave the active group and recovery untouched.
            LastCopy = recovery;
            copiedUntil = recovery.Expires;
            IsCopied = true;
        }

        public void CopyLast(Action<Basket> publish, DateTime now)
        {
            RequireRecovery(now);
            using (Basket restored = LastCopy.Restore()) publish(restored);
            LastCopy.Expires = now.AddMinutes(20);
            if (IsCopied) copiedUntil = LastCopy.Expires;
        }

        public void ContinueLast(DateTime now)
        {
            RequireRecovery(now);
            if (!IsCopied && Current.Shots.Count > 0)
                throw new InvalidOperationException("当前还有未复制的图片。先复制这一组，再补充上一组。");
            Basket restored = LastCopy.Restore();
            Current.Dispose();
            Current = restored;
            IsCopied = false;
        }

        private void RequireRecovery(DateTime now)
        {
            if (LastCopy == null || now >= LastCopy.Expires)
                throw new InvalidOperationException("上一组已自动清理。");
        }

        public void Remove(Guid id)
        {
            if (!Current.Shots.Any(shot => shot.Id == id)) return;
            Current.Remove(id);
            IsCopied = false;
        }

        public void Move(Guid id, int direction)
        {
            int index = Current.Shots.FindIndex(shot => shot.Id == id);
            if (Math.Abs(direction) != 1 || index < 0 || index + direction < 0 || index + direction >= Current.Shots.Count) return;
            Current.Move(id, direction);
            IsCopied = false;
        }

        public bool Expire(DateTime now)
        {
            bool changed = false;
            if (IsCopied && now >= copiedUntil)
            {
                Current.Clear();
                IsCopied = false;
                changed = true;
            }
            if (LastCopy != null && now >= LastCopy.Expires) { LastCopy = null; changed = true; }
            return changed;
        }

        public void Clear() { Current.Clear(); LastCopy = null; IsCopied = false; }
        public void Dispose() { Current.Dispose(); LastCopy = null; }
    }
}
