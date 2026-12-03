using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace ScreenshotBasket
{
    internal static class ShortcutSettings
    {
        public static bool IsValid(Keys binding)
        {
            if (binding == Keys.None) return true;
            Keys key = binding & Keys.KeyCode;
            Keys modifiers = binding & Keys.Modifiers;
            if ((binding & ~(Keys.KeyCode | Keys.Control | Keys.Alt | Keys.Shift)) != 0) return false;
            // Letter/number-only shortcuts would intercept typing in other applications.
            bool function = key >= Keys.F1 && key <= Keys.F24;
            bool special = key == Keys.PrintScreen || key == Keys.Pause || key == Keys.Scroll;
            bool character = (key >= Keys.A && key <= Keys.Z) || (key >= Keys.D0 && key <= Keys.D9);
            if (function || special) return true;
            return character && (modifiers & (Keys.Control | Keys.Alt)) != 0;
        }

        public static uint Modifiers(Keys binding)
        {
            uint modifiers = 0x4000; // MOD_NOREPEAT
            if ((binding & Keys.Alt) != 0) modifiers |= 1;
            if ((binding & Keys.Control) != 0) modifiers |= 2;
            if ((binding & Keys.Shift) != 0) modifiers |= 4;
            return modifiers;
        }

        public static string Display(Keys binding)
        {
            if (binding == Keys.None) return "未设置（只用鼠标）";
            string prefix = "";
            if ((binding & Keys.Control) != 0) prefix += "Ctrl+";
            if ((binding & Keys.Alt) != 0) prefix += "Alt+";
            if ((binding & Keys.Shift) != 0) prefix += "Shift+";
            Keys key = binding & Keys.KeyCode;
            string name = key == Keys.PrintScreen ? "PrtSc" : key.ToString();
            if (key >= Keys.D0 && key <= Keys.D9) name = ((int)key - (int)Keys.D0).ToString();
            return prefix + name;
        }

        public static Keys Load(string path)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 32) return Keys.None;
                int value;
                if (int.TryParse(File.ReadAllText(path).Trim(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out value) && IsValid((Keys)value)) return (Keys)value;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return Keys.None;
        }

        public static void Save(string path, Keys binding)
        {
            if (!IsValid(binding)) throw new InvalidOperationException("这个按键不能设为全局截图快捷键。");
            string fullPath = Path.GetFullPath(path);
            string pending = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(pending, ((int)binding).ToString(CultureInfo.InvariantCulture));
                if (File.Exists(fullPath)) File.Replace(pending, fullPath, null);
                else File.Move(pending, fullPath);
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }
    }

    internal static class ModeSettings
    {
        public static CaptureMode Load(string path)
        {
            try
            {
                if (!File.Exists(path) || new FileInfo(path).Length > 32) return CaptureMode.Multi;
                string value = File.ReadAllText(path).Trim().ToLowerInvariant();
                if (value == "single") return CaptureMode.Single;
                if (value == "multi") return CaptureMode.Multi;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return CaptureMode.Multi;
        }

        public static void Save(string path, CaptureMode mode)
        {
            string fullPath = Path.GetFullPath(path);
            string pending = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(pending, mode == CaptureMode.Single ? "single" : "multi");
                if (File.Exists(fullPath)) File.Replace(pending, fullPath, null);
                else File.Move(pending, fullPath);
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }
    }

    // Acquire the replacement before releasing the active key; failures are reversible.
    internal sealed class CaptureShortcut : IDisposable
    {
        private readonly Func<int, Keys, bool> register;
        private readonly Action<int> unregister;
        private int activeId;
        public Keys Binding { get; private set; }
        public bool Available { get { return Binding == Keys.None || activeId != 0; } }
        public bool Matches(int id) { return activeId != 0 && activeId == id; }

        public CaptureShortcut(Keys initial, Func<int, Keys, bool> register, Action<int> unregister)
        {
            this.register = register;
            this.unregister = unregister;
            Binding = ShortcutSettings.IsValid(initial) ? initial : Keys.None;
            if (Binding != Keys.None && register(9001, Binding)) activeId = 9001;
        }

        public bool TryApply(Keys proposed, Action<Keys> save, out string error)
        {
            error = null;
            if (!ShortcutSettings.IsValid(proposed))
            { error = "请使用 F1 等功能键，或 Ctrl / Alt 配合字母、数字。"; return false; }
            if (proposed == (Keys.Alt | Keys.Shift | Keys.B))
            { error = "Alt+Shift+B 用于找回浮条，请选其他按键。"; return false; }
            bool changed = proposed != Binding || !Available;
            int replacement = changed && proposed != Keys.None ? (activeId == 9001 ? 9003 : 9001) : 0;
            if (replacement != 0 && !register(replacement, proposed))
            { error = "这个快捷键已被占用，原设置已保留。请换一个，或只用鼠标。"; return false; }
            try { save(proposed); }
            catch (Exception)
            {
                if (replacement != 0) unregister(replacement);
                error = "设置未能保存，原设置已保留。请确认程序所在文件夹可写。";
                return false;
            }
            if (changed)
            {
                if (activeId != 0) unregister(activeId);
                activeId = replacement;
                Binding = proposed;
            }
            return true;
        }

        public void Dispose()
        {
            if (activeId != 0) unregister(activeId);
            activeId = 0;
        }
    }

    internal sealed class ShortcutInput : TextBox
    {
        public Action<Keys> KeyChosen;

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Escape || key == Keys.Tab || key == Keys.Enter)
                return base.ProcessCmdKey(ref message, keyData);
            if (KeyChosen != null) KeyChosen(keyData);
            return true; // Record Ctrl+C etc. before TextBox's own editing shortcuts.
        }
    }

    internal sealed class ShortcutDialog : Form
    {
        private readonly TextBox input;
        private readonly Label message;
        private Keys proposed;

        public ShortcutDialog(Keys current, Func<Keys, string> apply)
        {
            proposed = current;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(400, 220);
            Font = new Font("Microsoft YaHei UI", 9);
            Text = "截图快捷键";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            MaximizeBox = false;
            MinimizeBox = false;
            Label hint = new Label {
                Bounds = new Rectangle(18, 16, 364, 42),
                Text = "点下方输入框，按你想用的快捷键。\n可以用 F1、PrtSc 等单键，也可以用组合键。"
            };
            ShortcutInput recorder = new ShortcutInput {
                Bounds = new Rectangle(18, 64, 364, 30),
                ReadOnly = true, Text = ShortcutSettings.Display(proposed),
                AccessibleName = "按下截图快捷键"
            };
            input = recorder;
            recorder.KeyChosen = RecordKey;
            message = new Label { Bounds = new Rectangle(18, 105, 364, 48), ForeColor = Color.FromArgb(135, 65, 42) };
            Button mouse = new Button { Text = "只用鼠标", Bounds = new Rectangle(18, 172, 95, 30) };
            mouse.Click += delegate { proposed = Keys.None; input.Text = ShortcutSettings.Display(proposed); message.Text = ""; };
            Button save = new Button { Text = "保存", Bounds = new Rectangle(202, 172, 85, 30) };
            save.Click += delegate {
                string error = apply(proposed);
                if (error != null) { message.Text = error; return; }
                DialogResult = DialogResult.OK;
                Close();
            };
            Button cancel = new Button { Text = "取消", Bounds = new Rectangle(297, 172, 85, 30), DialogResult = DialogResult.Cancel };
            Controls.AddRange(new Control[] { hint, input, message, mouse, save, cancel });
            using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
                Scale(new SizeF(graphics.DpiX / 96f, graphics.DpiY / 96f));
            AcceptButton = save;
            CancelButton = cancel;
            Shown += delegate { input.Focus(); };
        }

        private void RecordKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu) return;
            if (ShortcutSettings.IsValid(keyData) && keyData != Keys.None)
            {
                proposed = keyData;
                input.Text = ShortcutSettings.Display(proposed);
                message.Text = "";
            }
            else message.Text = "单独字母、数字和空格会影响打字，请选择功能键或组合键。";
        }
    }
}
