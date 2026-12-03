using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace ScreenshotBasket
{
    internal static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Contains("--receiver")) { Application.Run(new TestReceiver()); return; }
            bool acquired;
            using (Mutex mutex = new Mutex(true, "Local\\ScreenshotBasket-v1", out acquired))
            {
                if (!acquired) { MessageBox.Show("收集篮已经在运行。按 Alt+Shift+B，或双击任务栏右下角的收集篮图标。", "截图收集篮"); return; }
                try { Application.Run(new ShelfWindow(args.Contains("--demo"))); }
                catch (Exception error) { MessageBox.Show("无法启动截图收集篮：" + error.Message, "截图收集篮", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }

        public static Bitmap Sample(Color color, int number)
        {
            Bitmap image = new Bitmap(480, 220, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(image))
            using (Font font = new Font("Segoe UI", 24))
            using (Font small = new Font("Segoe UI", 12))
            {
                graphics.Clear(color);
                graphics.DrawString("SCREENSHOT " + number, font, Brushes.White, 28, 40);
                graphics.DrawString("Local test image / no private content", small, Brushes.White, 30, 110);
                graphics.FillRectangle(Brushes.White, 30, 165, number * 85, 8);
            }
            return image;
        }
    }

    // An offline receiver for integration checks; it never uploads or sends.
    internal sealed class TestReceiver : Form
    {
        private readonly Label result;
        private readonly FlowLayoutPanel previews;
        public TestReceiver()
        {
            Text = "截图收集篮 · 本地粘贴验收";
            Size = new Size(740, 520);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Font = new Font("Microsoft YaHei UI", 10);
            result = new Label { Text = "在此窗口按 Ctrl+V。只读取本地剪贴板，不联网。", Dock = DockStyle.Top, Height = 85, Padding = new Padding(15) };
            previews = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(15) };
            Controls.Add(previews);
            Controls.Add(result);
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.V))
            {
                foreach (PictureBox preview in previews.Controls.OfType<PictureBox>()) if (preview.Image != null) preview.Image.Dispose();
                previews.Controls.Clear();
                try
                {
                    if (Clipboard.ContainsFileDropList())
                    {
                        string[] files = Clipboard.GetFileDropList().Cast<string>().ToArray();
                        foreach (string file in files)
                        {
                            using (Image loaded = Image.FromFile(file))
                                previews.Controls.Add(new PictureBox { Width = 210, Height = 120, Image = new Bitmap(loaded), SizeMode = PictureBoxSizeMode.Zoom });
                        }
                        result.Text = "已接收 " + files.Length + " 张独立图片，全部可读取。\n顺序：" + string.Join(" → ", files.Select(Path.GetFileName).ToArray());
                    }
                    else if (Clipboard.ContainsImage())
                    {
                        Image image = Clipboard.GetImage();
                        previews.Controls.Add(new PictureBox { Width = 650, Height = 320, Image = image, SizeMode = PictureBoxSizeMode.Zoom });
                        result.Text = "已接收 1 张图片：" + image.Width + " × " + image.Height;
                    }
                    else result.Text = "剪贴板没有可读取的图片。";
                }
                catch (Exception error) { result.Text = "读取失败：" + error.Message; }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
