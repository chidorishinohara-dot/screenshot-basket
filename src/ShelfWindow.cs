using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ScreenshotBasket
{
    internal static class UiShape
    {
        public static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Max(0f, Math.Min(radius, Math.Min(bounds.Width, bounds.Height) / 2f));
            if (r <= 0.5f) { path.AddRectangle(bounds); return path; }
            float d = r * 2f;
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class PillButton : Button
    {
        private bool hovered;
        private bool pressed;

        public float CornerRadius = 7f;
        public float UiScale = 1f;
        public Color FillColor = Color.White;
        public Color HoverColor = Color.WhiteSmoke;
        public Color PressedColor = Color.Gainsboro;
        public Color DisabledFillColor = Color.FromArgb(245, 245, 247);
        public Color DisabledForeColor = Color.FromArgb(174, 174, 178);
        public Color BorderColor = Color.Empty;
        public Color DisabledBorderColor = Color.Empty;
        public Color HoverForeColor = Color.Empty;
        public bool SoftShadow = false;

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            TabStop = false;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (pressed) { pressed = false; Invalidate(); }
            base.OnMouseUp(e);
        }
        protected override void OnEnabledChanged(EventArgs e)
        {
            if (!Enabled) { hovered = false; pressed = false; }
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            RoundedPanel parentPanel = Parent as RoundedPanel;
            Color outerBg = parentPanel != null ? parentPanel.FillColor : (Parent != null ? Parent.BackColor : BackColor);
            using (Brush parentBrush = new SolidBrush(outerBg))
                g.FillRectangle(parentBrush, ClientRectangle);

            Color fill = !Enabled ? DisabledFillColor : (pressed ? PressedColor : (hovered ? HoverColor : FillColor));
            Color border = !Enabled ? DisabledBorderColor : BorderColor;
            Color text = !Enabled ? DisabledForeColor : (hovered && !HoverForeColor.IsEmpty ? HoverForeColor : ForeColor);

            RectangleF rect = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - (SoftShadow ? 2f : 1f));
            float radius = CornerRadius * UiScale;
            SmoothingMode previous = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (SoftShadow && Enabled)
            {
                RectangleF shadowRect = new RectangleF(0.5f, 1.5f, ClientSize.Width - 1f, ClientSize.Height - 2f);
                using (GraphicsPath shadowPath = UiShape.RoundedRect(shadowRect, radius))
                using (Brush shadowBrush = new SolidBrush(Color.FromArgb(24, 0, 0, 0)))
                    g.FillPath(shadowBrush, shadowPath);
            }
            using (GraphicsPath path = UiShape.RoundedRect(rect, radius))
            using (Brush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (!border.IsEmpty)
                {
                    using (Pen pen = new Pen(border, Math.Max(1f, UiScale * 0.6f)))
                        g.DrawPath(pen, path);
                }
            }
            g.SmoothingMode = previous;

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }

    internal sealed class RoundedPanel : Panel
    {
        public float CornerRadius = 9f;
        public float UiScale = 1f;
        public Color FillColor = Color.White;
        public Color BorderColor = Color.Empty;

        public RoundedPanel()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            RoundedPanel parentPanel = Parent as RoundedPanel;
            Color outerBg = parentPanel != null ? parentPanel.FillColor : (Parent != null ? Parent.BackColor : BackColor);
            using (Brush parentBrush = new SolidBrush(outerBg))
                g.FillRectangle(parentBrush, ClientRectangle);

            RectangleF rect = new RectangleF(0.5f, 0.5f, ClientSize.Width - 1f, ClientSize.Height - 1f);
            SmoothingMode previous = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath path = UiShape.RoundedRect(rect, CornerRadius * UiScale))
            using (Brush brush = new SolidBrush(FillColor))
            {
                g.FillPath(brush, path);
                if (!BorderColor.IsEmpty)
                {
                    using (Pen pen = new Pen(BorderColor, Math.Max(1f, UiScale * 0.8f)))
                        g.DrawPath(pen, path);
                }
            }
            g.SmoothingMode = previous;
        }
    }

    internal sealed class ShelfWindow : Form
    {
        private readonly BasketSession session = new BasketSession();
        private readonly TransferService transfer;
        private readonly Label grip;
        private readonly RoundedPanel modeTrack;
        private readonly PillButton modeSingle;
        private readonly PillButton modeMulti;
        private readonly PillButton capture;
        private readonly PillButton count;
        private readonly PillButton copy;
        private readonly PillButton more;
        private readonly Panel statusDot;
        private readonly Label status;
        private readonly FlowLayoutPanel cards;
        private readonly ContextMenuStrip menu;
        private readonly NotifyIcon tray;
        private readonly Timer cleanup;
        private readonly ToolTip tips = new ToolTip();
        private readonly Font boldFont;
        private readonly Font regularFont;
        private readonly Font captionFont;
        private readonly Icon appIcon;
        private readonly float uiScale;
        private Timer captureDelay;
        private CaptureOverlay activeOverlay;
        private CaptureMode mode;
        private bool captureBusy;
        private bool operationBusy;
        private bool expanded;
        private bool statusIsError;
        private string customStatus;
        private CaptureShortcut shortcut;
        private Keys captureKeys;
        private readonly string shortcutPath;
        private readonly string modePath;
        private readonly Func<Bitmap> captureSource;
        private readonly Action<Basket> publishFiles;
        private readonly Action<Bitmap> publishSingle;
        private Point dragOrigin;
        private Point windowOrigin;

        public ShelfWindow(bool demo) : this(demo, null, null, null, null, null) { }

        internal ShelfWindow(bool demo, Func<Bitmap> captureSource, Action<Basket> publishFiles)
            : this(demo, captureSource, publishFiles, null, null, null) { }

        // Local UI tests supply generated images and non-clipboard receivers.
        internal ShelfWindow(bool demo, Func<Bitmap> captureSource, Action<Basket> publishFiles,
            Action<Bitmap> publishSingle, CaptureMode? initialMode, string modeFilePath)
        {
            this.captureSource = captureSource;
            this.publishFiles = publishFiles;
            this.publishSingle = publishSingle;
            shortcutPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "capture-shortcut.txt");
            modePath = modeFilePath ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "capture-mode.txt");
            captureKeys = captureSource == null ? ShortcutSettings.Load(shortcutPath) : Keys.None;
            mode = initialMode ?? (captureSource == null ? ModeSettings.Load(modePath) : CaptureMode.Multi);

            AutoScaleMode = AutoScaleMode.None;
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero)) uiScale = graphics.DpiX / 96f;
            Text = "截图收集篮 · 浮条";
            regularFont = new Font("Microsoft YaHei UI", 9f);
            boldFont = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            captionFont = new Font("Microsoft YaHei UI", 7.5f);
            Font = regularFont;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            try { appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { appIcon = null; }
            Icon = appIcon ?? SystemIcons.Application;
            transfer = new TransferService(Path.Combine(Path.GetTempPath(), "ScreenshotBasket"));

            grip = new Label { Text = "⠿", TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.SizeAll };
            grip.SetBounds(6, 12, 18, 30);
            grip.MouseDown += delegate(object sender, MouseEventArgs e) {
                if (e.Button != MouseButtons.Left) return;
                dragOrigin = Cursor.Position; windowOrigin = Location; grip.Capture = true;
            };
            grip.MouseMove += delegate(object sender, MouseEventArgs e) {
                if (!grip.Capture) return;
                Location = new Point(windowOrigin.X + Cursor.Position.X - dragOrigin.X, windowOrigin.Y + Cursor.Position.Y - dragOrigin.Y);
            };
            grip.MouseUp += delegate { grip.Capture = false; ClampToScreen(); };
            tips.SetToolTip(grip, "拖动浮条");

            modeTrack = new RoundedPanel { CornerRadius = 8f, UiScale = uiScale };
            modeTrack.SetBounds(25, 12, 92, 30);

            modeSingle = new PillButton { Text = "单图", AccessibleName = "单图模式", CornerRadius = 6f, UiScale = uiScale };
            modeSingle.SetBounds(3, 3, 42, 24);
            modeSingle.Click += delegate { SwitchMode(CaptureMode.Single); };
            tips.SetToolTip(modeSingle, "单图模式：截完自动复制，再截自动清除上一张");

            modeMulti = new PillButton { Text = "多图", AccessibleName = "多图模式", CornerRadius = 6f, UiScale = uiScale };
            modeMulti.SetBounds(47, 3, 42, 24);
            modeMulti.Click += delegate { SwitchMode(CaptureMode.Multi); };
            tips.SetToolTip(modeMulti, "多图模式：连续收集多张后一次复制全部");
            modeTrack.Controls.AddRange(new Control[] { modeSingle, modeMulti });

            capture = new PillButton { Text = "＋ 截图", AccessibleName = "开始截图", CornerRadius = 7f, UiScale = uiScale, Font = boldFont };
            capture.SetBounds(125, 12, 86, 30);
            capture.Click += delegate { BeginCapture(); };

            count = new PillButton { Text = "0 张 ▾", AccessibleName = "预览 0 张", CornerRadius = 7f, UiScale = uiScale };
            count.SetBounds(218, 12, 64, 30);
            count.Click += delegate {
                if (session.Current.Shots.Count > 0) { expanded = !expanded; Render(); }
            };
            tips.SetToolTip(count, "展开预览，可查看大图、排序或删除");

            copy = new PillButton { Text = "复制全部", AccessibleName = "复制全部", CornerRadius = 7f, UiScale = uiScale };
            copy.SetBounds(289, 12, 80, 30);
            copy.Click += delegate { Safe(HandleCopyAction); };

            more = new PillButton { Text = "···", AccessibleName = "更多操作", CornerRadius = 7f, UiScale = uiScale };
            more.SetBounds(376, 12, 28, 30);
            more.Click += delegate { ShowMenu(); };
            tips.SetToolTip(more, "切换模式、快捷键、重试或清理");

            statusDot = new Panel();
            statusDot.SetBounds(14, 57, 6, 6);
            statusDot.Paint += delegate(object sender, PaintEventArgs e) {
                SmoothingMode prev = e.Graphics.SmoothingMode;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (Brush b = new SolidBrush(statusIsError ? Color.FromArgb(215, 0, 21) : AccentColor()))
                    e.Graphics.FillEllipse(b, 0, 0, statusDot.Width - 1, statusDot.Height - 1);
                e.Graphics.SmoothingMode = prev;
            };

            status = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            status.SetBounds(25, 49, 376, 22);

            cards = new FlowLayoutPanel {
                AutoScroll = true, WrapContents = true,
                FlowDirection = FlowDirection.LeftToRight, Visible = false
            };
            cards.SetBounds(13, 78, 386, 256);

            Controls.AddRange(new Control[] { grip, modeTrack, capture, count, copy, more, statusDot, status, cards });
            Scale(new SizeF(uiScale, uiScale));

            menu = new ContextMenuStrip();
            tray = new NotifyIcon {
                Icon = Icon, Visible = true, Text = "截图收集篮",
                ContextMenuStrip = menu
            };
            menu.Opening += delegate { BuildMenu(); };
            tray.DoubleClick += delegate { ShowShelf(); };
            cleanup = new Timer { Interval = 15000 };
            cleanup.Tick += delegate {
                if (captureBusy || operationBusy) return;
                transfer.Sweep(DateTime.UtcNow, false);
                if (session.Expire(DateTime.UtcNow)) { customStatus = null; Render(); }
            };
            cleanup.Start();

            if (demo)
            {
                if (mode == CaptureMode.Single)
                {
                    session.ReplaceSingle(Program.Sample(Color.FromArgb(44, 44, 46), 1));
                    session.Copy(delegate { }, DateTime.UtcNow);
                }
                else
                {
                    session.Add(Program.Sample(Color.FromArgb(0, 113, 227), 1));
                    session.Add(Program.Sample(Color.FromArgb(88, 86, 214), 2));
                    session.Add(Program.Sample(Color.FromArgb(99, 99, 102), 3));
                }
            }
            Render();
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - Px(18), area.Bottom - Height - Px(18));
        }

        private Color BgColor() { return Color.FromArgb(250, 250, 252); }
        private Color WindowBorderColor() { return Color.FromArgb(226, 226, 231); }
        private Color AccentColor() { return mode == CaptureMode.Single ? Color.FromArgb(29, 29, 31) : Color.FromArgb(0, 113, 227); }
        private Color AccentHoverColor() { return mode == CaptureMode.Single ? Color.FromArgb(51, 51, 54) : Color.FromArgb(0, 98, 196); }
        private Color AccentPressedColor() { return mode == CaptureMode.Single ? Color.FromArgb(0, 0, 0) : Color.FromArgb(0, 81, 163); }
        private Color InkColor() { return Color.FromArgb(29, 29, 31); }
        private Color MutedColor() { return Color.FromArgb(134, 134, 139); }
        private Color SecondaryFill() { return Color.FromArgb(242, 242, 245); }
        private Color SecondaryHover() { return Color.FromArgb(230, 230, 235); }
        private Color SecondaryPressed() { return Color.FromArgb(220, 220, 226); }
        private Color SecondaryBorder() { return Color.Empty; }
        private Color CardBorderColor() { return Color.FromArgb(229, 229, 234); }
        private Color TrackBg() { return Color.FromArgb(236, 236, 240); }

        private int Px(int value) { return (int)Math.Round(value * uiScale); }

        private void StyleSecondaryButton(PillButton button)
        {
            button.FillColor = SecondaryFill();
            button.HoverColor = SecondaryHover();
            button.PressedColor = SecondaryPressed();
            button.BorderColor = SecondaryBorder();
            button.ForeColor = InkColor();
            button.DisabledFillColor = Color.FromArgb(245, 245, 247);
            button.DisabledForeColor = Color.FromArgb(174, 174, 178);
            button.DisabledBorderColor = Color.Empty;
            button.SoftShadow = false;
        }

        // Mouse clicks still reach controls, while the current document keeps focus.
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000080; return p; }
        }
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0021) { message.Result = new IntPtr(3); return; }
            if (message.Msg == 0x0312)
            {
                if (shortcut != null && shortcut.Matches(message.WParam.ToInt32())) BeginCapture();
                else if (message.WParam.ToInt32() == 9002) ShowShelf();
            }
            base.WndProc(ref message);
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.ApplyRoundedCorners(Handle);
            shortcut = new CaptureShortcut(captureKeys,
                (id, binding) => Native.RegisterHotKey(Handle, id, ShortcutSettings.Modifiers(binding), (uint)(binding & Keys.KeyCode)),
                id => Native.UnregisterHotKey(Handle, id));
            Native.RegisterHotKey(Handle, 9002, 0x4005, (uint)Keys.B);
        }
        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (shortcut != null) { shortcut.Dispose(); shortcut = null; }
            Native.UnregisterHotKey(Handle, 9002);
            base.OnHandleDestroyed(e);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (shortcut != null && !shortcut.Available) Status("快捷键被占用，可直接点截图按钮。", true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen border = new Pen(WindowBorderColor()))
                e.Graphics.DrawRectangle(border, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }
        private void ClampToScreen()
        {
            Rectangle area = Screen.FromRectangle(Bounds).WorkingArea;
            Location = new Point(Math.Max(area.Left, Math.Min(Left, area.Right - Width)),
                Math.Max(area.Top, Math.Min(Top, area.Bottom - Height)));
        }
        private void ShowShelf()
        {
            if (captureBusy) return;
            Show();
            ClampToScreen();
        }
        private void Status(string text, bool error = false)
        {
            customStatus = text;
            statusIsError = error;
            ApplyStatusText();
        }
        private void ApplyStatusText()
        {
            string text = customStatus ?? DefaultStatus();
            status.Text = text;
            status.ForeColor = statusIsError ? Color.FromArgb(215, 0, 21) : MutedColor();
            tips.SetToolTip(status, text);
            statusDot.Invalidate();
        }
        private string DefaultStatus()
        {
            int size = session.Current.Shots.Count;
            if (mode == CaptureMode.Single)
            {
                if (size == 0) return "单图模式 · 截完自动复制，再截自动清除上一张";
                if (size > 1) return "原 " + size + " 张仍可复制 · 再截将替换为新单图";
                return session.IsCopied ? "单图已复制 · 直接 Ctrl+V，再截自动替换" : "单图已暂存 · 点「重试复制」复制到剪贴板";
            }
            if (size == 0) return "多图模式 · 点「＋ 截图」连续收集";
            return session.IsCopied ? "已复制 · 再截图自动开新组" : "点「＋ 截图」继续，截完复制全部";
        }
        private void Safe(Action action)
        {
            if (captureBusy || operationBusy) return;
            operationBusy = true;
            try { action(); }
            catch (Exception error) { Status(error.Message, true); }
            finally { operationBusy = false; }
        }

        private void SwitchMode(CaptureMode next)
        {
            if (captureBusy || operationBusy || mode == next) return;
            try { ModeSettings.Save(modePath, next); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }

            mode = next;
            if (next == CaptureMode.Multi)
            {
                bool hadSingle = session.Current.Shots.Count > 0 && session.IsCopied;
                session.ReopenForMulti();
                customStatus = hadSingle ? "已切多图 · 已保留当前图作为第 1 张，可继续补截" : null;
                statusIsError = false;
            }
            else
            {
                bool hadUnsentMulti = !session.IsCopied && session.Current.Shots.Count > 0;
                customStatus = hadUnsentMulti
                    ? "已切单图 · 原 " + session.Current.Shots.Count + " 张仍可复制，截新图时将替换"
                    : null;
                statusIsError = false;
            }
            Render();
        }

        private void BuildMenu()
        {
            while (menu.Items.Count > 0) menu.Items[0].Dispose();
            menu.Items.Add(mode == CaptureMode.Single ? "切换到：多图模式（连续收集）" : "切换到：单图模式（即截即贴）",
                null, delegate { SwitchMode(mode == CaptureMode.Single ? CaptureMode.Multi : CaptureMode.Single); });
            menu.Items.Add("框选截图", null, delegate { BeginCapture(); });
            menu.Items.Add("截图快捷键…", null, delegate { Safe(ChangeShortcut); });
            menu.Items.Add(new ToolStripSeparator());
            bool recovery = session.LastCopy != null && session.LastCopy.Expires > DateTime.UtcNow;
            ToolStripItem retry = menu.Items.Add("重新复制最近一组", null, delegate {
                Safe(delegate {
                    session.CopyLast(b => {
                        if (b.Shots.Count == 1 && mode == CaptureMode.Single)
                            (publishSingle ?? transfer.CopySingleImage)(b.Shots[0].Image);
                        else
                            (publishFiles ?? transfer.CopyFiles)(b);
                    }, DateTime.UtcNow);
                    Status("最近一组已复制，去输入框按 Ctrl+V。");
                });
            });
            retry.Enabled = recovery;
            ToolStripItem resume = menu.Items.Add("继续补充最近一组", null, delegate {
                Safe(delegate {
                    mode = CaptureMode.Multi;
                    try { ModeSettings.Save(modePath, mode); } catch { }
                    session.ContinueLast(DateTime.UtcNow);
                    expanded = false;
                    customStatus = "已恢复上一组（多图模式），继续截图即可补充。";
                    statusIsError = false;
                    Render();
                });
            });
            resume.Enabled = recovery && (session.IsCopied || session.Current.Shots.Count == 0);
            ToolStripItem collage = menu.Items.Add("拼成一张复制", null, delegate { Safe(delegate { CopyCurrent(true); }); });
            collage.Enabled = session.Current.Shots.Count > 0;
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("清空所有暂存图片", null, delegate {
                Safe(delegate {
                    transfer.Sweep(DateTime.UtcNow, true);
                    session.Clear(); expanded = false;
                    customStatus = transfer.CleanupPending ? "已清空收集篮，被占用的剪贴板或文件稍后清理。" : "已清空。";
                    statusIsError = false;
                    Render();
                });
            });
            menu.Items.Add(Visible ? "隐藏浮条" : "显示浮条", null, delegate { if (Visible) Hide(); else ShowShelf(); });
            menu.Items.Add("使用说明", null, delegate { Help(); });
            menu.Items.Add("退出并清理", null, delegate { Close(); });
        }
        private void ShowMenu() { menu.Show(more, new Point(0, more.Height)); }

        private void HandleCopyAction()
        {
            if (session.Current.Shots.Count == 0) return;
            if (mode == CaptureMode.Single && session.Current.Shots.Count == 1)
            {
                CopySingleCurrent();
                return;
            }
            CopyCurrent(false);
        }

        private void CopySingleCurrent()
        {
            session.Copy(b => (publishSingle ?? transfer.CopySingleImage)(b.Shots[0].Image), DateTime.UtcNow);
            expanded = false;
            customStatus = "已复制到剪贴板 · 直接 Ctrl+V";
            statusIsError = false;
            Render();
        }

        private void CopyCurrent(bool collage)
        {
            session.Copy(collage ? (Action<Basket>)transfer.CopyCollage : (publishFiles ?? transfer.CopyFiles), DateTime.UtcNow);
            expanded = false;
            customStatus = collage ? "已复制拼图 · 下一次截图自动开新组" : "已复制 " + session.Current.Shots.Count + " 张 · Ctrl+V 粘贴";
            statusIsError = false;
            Render();
        }

        private void BeginCapture()
        {
            if (operationBusy) return;
            if (captureBusy) { if (activeOverlay != null) activeOverlay.Close(); return; }
            if (mode == CaptureMode.Multi && !session.IsCopied && session.Current.Shots.Count >= Basket.MaximumCount)
            { ShowShelf(); Status("这一组已满，先复制后再截图。", true); return; }
            captureBusy = true;
            IntPtr previous = Native.GetForegroundWindow();
            bool wasExpanded = expanded;
            Hide();
            menu.Close();
            captureDelay = new Timer { Interval = 200 };
            captureDelay.Tick += delegate {
                captureDelay.Stop(); captureDelay.Dispose(); captureDelay = null;
                bool added = false;
                string errorText = null;
                try
                {
                    Bitmap image = CaptureImage();
                    if (image != null)
                    {
                        if (mode == CaptureMode.Single)
                        {
                            try { session.ReplaceSingle(image); added = true; }
                            catch { image.Dispose(); throw; }
                            try
                            {
                                session.Copy(b => (publishSingle ?? transfer.CopySingleImage)(b.Shots[0].Image), DateTime.UtcNow);
                            }
                            catch (Exception copyError)
                            {
                                errorText = copyError.Message;
                            }
                        }
                        else
                        {
                            try { session.Add(image); added = true; }
                            catch { image.Dispose(); throw; }
                        }
                    }
                }
                catch (Exception error) { errorText = "截图失败：" + error.Message; }
                finally
                {
                    activeOverlay = null;
                    captureBusy = false;
                    if (!IsDisposed && !Disposing)
                    {
                        expanded = added ? false : wasExpanded;
                        if (errorText != null)
                        {
                            customStatus = errorText;
                            statusIsError = true;
                        }
                        else if (!added)
                        {
                            customStatus = session.Current.Shots.Count > 0
                                ? (mode == CaptureMode.Single ? "已取消，上一张仍在剪贴板。" : "已取消，原来的图片还在。")
                                : "已取消。";
                            statusIsError = false;
                        }
                        else
                        {
                            customStatus = null;
                            statusIsError = false;
                        }
                        Render();
                        ShowShelf();
                        if (captureSource == null && Native.IsWindow(previous)) Native.SetForegroundWindow(previous);
                    }
                }
            };
            captureDelay.Start();
        }

        private Bitmap CaptureImage()
        {
            if (captureSource != null) return captureSource();
            using (CaptureOverlay overlay = new CaptureOverlay(mode))
            {
                activeOverlay = overlay;
                return overlay.ShowDialog() == DialogResult.OK ? overlay.Result : null;
            }
        }

        private void ChangeShortcut()
        {
            using (ShortcutDialog dialog = new ShortcutDialog(captureKeys, binding => {
                string error = null;
                if (shortcut == null || !shortcut.TryApply(binding, key => ShortcutSettings.Save(shortcutPath, key), out error))
                    return shortcut == null ? "窗口尚未准备好，请关闭设置后重试。" : error;
                captureKeys = binding;
                return null;
            }))
            {
                if (dialog.ShowDialog() == DialogResult.OK)
                {
                    customStatus = captureKeys == Keys.None
                        ? "已设为只用鼠标，点击截图按钮即可。"
                        : "截图快捷键：" + ShortcutSettings.Display(captureKeys);
                    statusIsError = false;
                    Render();
                }
            }
        }

        private void ApplyTheme()
        {
            BackColor = BgColor();
            ForeColor = InkColor();
            grip.ForeColor = Color.FromArgb(174, 174, 178);
            grip.BackColor = BgColor();
            statusDot.BackColor = BgColor();
            status.BackColor = BgColor();
            cards.BackColor = BgColor();

            modeTrack.BackColor = BgColor();
            modeTrack.FillColor = TrackBg();
            modeTrack.BorderColor = Color.Empty;

            bool single = mode == CaptureMode.Single;
            StyleSegment(modeSingle, single);
            StyleSegment(modeMulti, !single);

            capture.FillColor = AccentColor();
            capture.HoverColor = AccentHoverColor();
            capture.PressedColor = AccentPressedColor();
            capture.ForeColor = Color.White;
            capture.BorderColor = Color.Empty;
            capture.SoftShadow = false;

            StyleSecondaryButton(count);
            StyleSecondaryButton(copy);
            StyleSecondaryButton(more);
        }

        private void StyleSegment(PillButton button, bool active)
        {
            if (active)
            {
                button.FillColor = Color.White;
                button.HoverColor = Color.White;
                button.PressedColor = Color.FromArgb(245, 245, 247);
                button.BorderColor = Color.FromArgb(216, 216, 223);
                button.ForeColor = InkColor();
                button.Font = boldFont;
                button.SoftShadow = true;
            }
            else
            {
                button.FillColor = TrackBg();
                button.HoverColor = Color.FromArgb(226, 226, 231);
                button.PressedColor = Color.FromArgb(218, 218, 224);
                button.BorderColor = Color.Empty;
                button.ForeColor = Color.FromArgb(110, 110, 115);
                button.Font = regularFont;
                button.SoftShadow = false;
            }
        }

        private void Render()
        {
            SuspendLayout();
            ApplyTheme();
            foreach (Control old in cards.Controls.Cast<Control>().ToArray()) { cards.Controls.Remove(old); old.Dispose(); }
            int size = session.Current.Shots.Count;
            bool single = mode == CaptureMode.Single;

            capture.Text = single ? "＋ 截单图" : "＋ 截图";
            tips.SetToolTip(capture, single
                ? "单图模式：框选松开后自动复制，下一次截图自动替换"
                : "多图模式：框选松开加入收集篮，可连续截图");

            count.Text = single && size == 0
                ? "无图"
                : (single && size == 1 ? "预览 " + (expanded ? "▴" : "▾") : size + " 张 " + (expanded ? "▴" : "▾"));
            count.AccessibleName = "预览 " + size + " 张";
            count.Enabled = size > 0;

            if (single)
            {
                if (size == 0) copy.Text = "自动复制";
                else if (size > 1) copy.Text = session.IsCopied ? "再复制一次" : "复制全部";
                else copy.Text = session.IsCopied ? "再复制" : "重试复制";
            }
            else
            {
                copy.Text = session.IsCopied ? "再复制一次" : "复制全部";
            }
            copy.AccessibleName = copy.Text;
            copy.Enabled = size > 0;

            cards.Visible = expanded && size > 0;
            int rows = Math.Min(2, (size + 2) / 3);
            int previewHeight = rows * 124 + 8;
            cards.Height = Px(previewHeight);
            int previousBottom = Bottom;
            ClientSize = new Size(Px(408), Px(cards.Visible ? 84 + previewHeight : 78));
            if (IsHandleCreated) Top = previousBottom - Height;

            if (cards.Visible)
            {
                int number = 0;
                foreach (Shot shot in session.Current.Shots)
                {
                    int position = ++number;
                    RoundedPanel card = new RoundedPanel {
                        Size = new Size(120, 118),
                        Margin = new Padding(0, 0, 5, 6),
                        BackColor = BgColor(),
                        FillColor = Color.White,
                        BorderColor = CardBorderColor(),
                        CornerRadius = 8f,
                        UiScale = uiScale
                    };
                    PictureBox picture = new PictureBox {
                        Bounds = new Rectangle(5, 5, 110, 70),
                        Image = shot.Image,
                        SizeMode = PictureBoxSizeMode.Zoom,
                        Cursor = Cursors.Hand,
                        BackColor = Color.FromArgb(245, 245, 247),
                        AccessibleName = "截图 " + position
                    };
                    picture.Click += delegate { Preview(shot); };
                    Label title = new Label {
                        Bounds = new Rectangle(5, 76, 110, 15),
                        Text = position + " · " + shot.Image.Width + "×" + shot.Image.Height,
                        Font = captionFont,
                        ForeColor = Color.FromArgb(110, 110, 115),
                        BackColor = Color.White
                    };

                    PillButton left = new PillButton { Text = "←", CornerRadius = 5f, UiScale = uiScale, AccessibleName = "前移截图 " + position };
                    left.SetBounds(5, 93, 31, 20);
                    StyleSecondaryButton(left);
                    left.FillColor = Color.FromArgb(245, 245, 247);
                    left.HoverColor = Color.FromArgb(232, 232, 237);
                    left.Enabled = position > 1;
                    left.Click += delegate { session.Move(shot.Id, -1); customStatus = null; statusIsError = false; Render(); };

                    PillButton right = new PillButton { Text = "→", CornerRadius = 5f, UiScale = uiScale, AccessibleName = "后移截图 " + position };
                    right.SetBounds(39, 93, 31, 20);
                    StyleSecondaryButton(right);
                    right.FillColor = Color.FromArgb(245, 245, 247);
                    right.HoverColor = Color.FromArgb(232, 232, 237);
                    right.Enabled = position < size;
                    right.Click += delegate { session.Move(shot.Id, 1); customStatus = null; statusIsError = false; Render(); };

                    PillButton remove = new PillButton { Text = "×", CornerRadius = 5f, UiScale = uiScale, AccessibleName = "删除截图 " + position };
                    remove.SetBounds(84, 93, 31, 20);
                    StyleSecondaryButton(remove);
                    remove.FillColor = Color.FromArgb(245, 245, 247);
                    remove.HoverColor = Color.FromArgb(255, 229, 231);
                    remove.HoverForeColor = Color.FromArgb(215, 0, 21);
                    remove.PressedColor = Color.FromArgb(255, 209, 213);
                    remove.Click += delegate { session.Remove(shot.Id); customStatus = null; statusIsError = false; Render(); };

                    card.Controls.AddRange(new Control[] { picture, title, left, right, remove });
                    card.Scale(new SizeF(uiScale, uiScale));
                    cards.Controls.Add(card);
                }
            }

            ApplyStatusText();
            tray.Text = "截图收集篮（" + (single ? "单图" : "多图") + "）· " + size + " 张";
            ClampToScreen();
            ResumeLayout();
            Invalidate();
        }

        private void Preview(Shot shot)
        {
            // The cleanup timer must not dispose this image while a modal is viewing it.
            using (Bitmap snapshot = new Bitmap(shot.Image))
            using (Form preview = new Form { Text = "截图预览 · Esc 关闭", Size = new Size(850, 600), StartPosition = FormStartPosition.CenterScreen, KeyPreview = true, BackColor = BgColor() })
            {
                preview.Controls.Add(new PictureBox { Dock = DockStyle.Fill, Image = snapshot, SizeMode = PictureBoxSizeMode.Zoom });
                preview.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) preview.Close(); };
                preview.ShowDialog();
            }
        }
        private void Help()
        {
            MessageBox.Show(
                "支持「单图」和「多图」两种模式，可在浮条左侧随时切换：\n\n" +
                "• 单图模式（蓝色）：框选松开后立即自动复制到剪贴板，切到目标软件直接 Ctrl+V。下一次截到新图时自动替换上一张，无需手动清理；按 Esc 或右键取消不会误清上一张。\n" +
                "• 多图模式（绿色）：连续跨页面框选多张，完成后点「复制全部」一次粘贴多个独立附件。复制后下一次截图自动开新组。\n\n" +
                "小技巧：在单图模式刚截完一张想继续补截时，直接切回「多图」即可把刚才那张当作第 1 张继续收集。\n\n" +
                "「··· → 截图快捷键」可设置顺手的快捷键（两种模式通用）。浮条隐藏后按 Alt+Shift+B 或双击托盘图标找回。",
                "截图收集篮", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (captureDelay != null) captureDelay.Dispose();
                if (activeOverlay != null) activeOverlay.Close();
                if (cleanup != null) cleanup.Dispose();
                if (tray != null) { tray.Visible = false; tray.Dispose(); }
                if (menu != null) menu.Dispose();
                tips.Dispose();
                boldFont.Dispose();
                regularFont.Dispose();
                captionFont.Dispose();
                if (appIcon != null) appIcon.Dispose();
                if (transfer != null) transfer.Dispose();
                session.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
