using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ScreenshotBasket
{
    internal static class Native
    {
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr window, int id);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr window);
        [DllImport("dwmapi.dll")] internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        internal static void ApplyRoundedCorners(IntPtr hwnd)
        {
            try
            {
                int preference = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref preference, sizeof(int));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
    }

    internal sealed class CaptureOverlay : Form
    {
        private readonly Bitmap screen;
        private readonly CaptureMode mode;
        private Point start;
        private Rectangle selection;
        private bool selecting;
        private readonly Timer timeout;
        public Bitmap Result;

        public CaptureOverlay(CaptureMode mode = CaptureMode.Multi)
        {
            this.mode = mode;
            Rectangle bounds = SystemInformation.VirtualScreen;
            if ((long)bounds.Width * bounds.Height > 100000000)
                throw new InvalidOperationException("当前显示器总分辨率太大，暂不支持截图。");
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = bounds;
            Text = "截图收集篮 · 框选";
            ShowInTaskbar = true;
            TopMost = true;
            DoubleBuffered = true;
            Cursor = Cursors.Cross;
            KeyPreview = true;
            screen = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics graphics = Graphics.FromImage(screen))
                    graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size, CopyPixelOperation.SourceCopy);
            }
            catch { screen.Dispose(); throw; }
            timeout = new Timer { Interval = 120000 };
            timeout.Tick += delegate { Close(); };
            timeout.Start();
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float diameter = Math.Min(radius * 2f, Math.Min(bounds.Width, bounds.Height));
            if (diameter <= 0.5f) { path.AddRectangle(bounds); return path; }
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Activate(); Focus(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            bool single = mode == CaptureMode.Single;
            e.Graphics.DrawImageUnscaled(screen, 0, 0);
            using (Brush dim = new SolidBrush(Color.FromArgb(95, 0, 0, 0)))
            using (Region shade = new Region(ClientRectangle))
            {
                if (selecting) shade.Exclude(selection);
                e.Graphics.FillRegion(dim, shade);
            }
            if (selecting && selection.Width > 0 && selection.Height > 0)
            {
                Color stroke = single ? Color.FromArgb(235, 255, 255, 255) : Color.FromArgb(10, 132, 255);
                using (Pen pen = new Pen(stroke, 2)) e.Graphics.DrawRectangle(pen, selection);
            }
            Rectangle monitor = Screen.FromPoint(Control.MousePosition).Bounds;
            Point origin = new Point(monitor.X - Left + 30, monitor.Y - Top + 24);
            string text = single
                ? (selecting ? "单图  " + selection.Width + " × " + selection.Height + "   松开即复制 · Esc 取消" : "单图 · 松开即复制   拖动框选 · Esc / 右键取消")
                : (selecting ? "多图  " + selection.Width + " × " + selection.Height + "   松开加入收集篮 · Esc 取消" : "多图 · 松开加入收集篮   拖动框选 · Esc / 右键取消");
            using (Font font = new Font("Microsoft YaHei UI", 11))
            {
                Size size = TextRenderer.MeasureText(text, font);
                RectangleF pillRect = new RectangleF(origin.X - 14, origin.Y - 8, size.Width + 44, size.Height + 16);
                SmoothingMode prev = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = RoundedRect(pillRect, pillRect.Height / 2f))
                using (Brush background = new SolidBrush(Color.FromArgb(228, 28, 28, 30)))
                using (Pen border = new Pen(Color.FromArgb(65, 255, 255, 255), 1.2f))
                {
                    e.Graphics.FillPath(background, path);
                    e.Graphics.DrawPath(border, path);
                }
                using (Brush dotBrush = new SolidBrush(single ? Color.FromArgb(245, 245, 247) : Color.FromArgb(10, 132, 255)))
                    e.Graphics.FillEllipse(dotBrush, origin.X, origin.Y + (size.Height - 9) / 2f, 9, 9);
                e.Graphics.SmoothingMode = prev;
                TextRenderer.DrawText(e.Graphics, text, font, new Point(origin.X + 18, origin.Y), Color.FromArgb(245, 245, 247));
            }
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { Close(); return; }
            if (e.Button != MouseButtons.Left) return;
            start = e.Location;
            selection = Rectangle.Empty;
            selecting = true;
            Capture = true;
            Invalidate();
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!selecting) return;
            selection = Basket.Normalize(start, e.Location, screen.Size);
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!selecting || e.Button != MouseButtons.Left) return;
            selection = Basket.Normalize(start, e.Location, screen.Size);
            Capture = false;
            selecting = false;
            if (selection.Width < 2 || selection.Height < 2) { Invalidate(); return; }
            Result = screen.Clone(selection, PixelFormat.Format32bppArgb);
            DialogResult = DialogResult.OK;
            Close();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { e.Handled = true; Close(); }
            base.OnKeyDown(e);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing) { if (timeout != null) timeout.Dispose(); screen.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
