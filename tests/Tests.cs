using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ScreenshotBasket
{
    internal static class Tests
    {
        private static int passed;
        private static void Check(bool condition, string name)
        {
            if (!condition) throw new Exception("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            passed++;
        }
        private static void Throws(Action action, string name)
        {
            try { action(); } catch (InvalidOperationException) { Check(true, name); return; }
            throw new Exception("FAIL: " + name + " did not reject");
        }
        [STAThread]
        public static int Main(string[] args)
        {
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch (EntryPointNotFoundException) { }
            Application.EnableVisualStyles();
            if (args.Length == 2 && args[0] == "--render") return RenderUi(args[1]);
            string root = Path.Combine(Path.GetTempPath(), "ScreenshotBasketTests-" + Guid.NewGuid().ToString("N"));
            try
            {
                Rectangle rect = Basket.Normalize(new Point(250, 200), new Point(50, 20), new Size(800, 600));
                Check(rect == new Rectangle(50, 20, 200, 180), "reverse-drag coordinates");
                Check(Basket.Normalize(new Point(-20, -30), new Point(1000, 900), new Size(800, 600)) == new Rectangle(0, 0, 800, 600), "screen-edge clamping");
                using (Basket basket = new Basket())
                {
                    basket.Add(Program.Sample(Color.Red, 1));
                    basket.Add(Program.Sample(Color.Green, 2));
                    basket.Add(Program.Sample(Color.Blue, 3));
                    Guid first = basket.Shots[0].Id;
                    basket.Move(first, 1);
                    Check(basket.Shots[1].Id == first, "reorder preserves independent images");
                    basket.Move(first, -1);
                    using (Bitmap collage = basket.CreateCollage())
                    {
                        Check(collage.Width == 480 && collage.Height == 692, "collage dimensions without downscaling");
                        Check(collage.GetPixel(0, 0).ToArgb() == Color.Red.ToArgb() && collage.GetPixel(0, 236).ToArgb() == Color.Green.ToArgb() && collage.GetPixel(0, 472).ToArgb() == Color.Blue.ToArgb(), "collage pixel order");
                        Check(collage.GetPixel(0, 224).ToArgb() == Color.White.ToArgb(), "collage separation");
                        DataObject data = TransferService.ImageData(collage, "test-token");
                        Check(data.ContainsImage() && data.GetDataPresent("PNG", false) && !data.ContainsFileDropList(), "memory-only image clipboard representation");
                        Check(((MemoryStream)data.GetData("CanIncludeInClipboardHistory", false)).ToArray().SequenceEqual(new byte[4]), "clipboard history exclusion flag");
                        ((MemoryStream)data.GetData("PNG", false)).Dispose();
                    }
                    using (TempStore store = new TempStore(root))
                    {
                        TempBatch batch = store.Prepare(basket.Shots);
                        Check(batch.Files.Length == 3 && batch.Files.All(File.Exists), "three independently readable temporary PNGs");
                        using (Bitmap loaded = new Bitmap(batch.Files[1])) Check(loaded.GetPixel(0, 0).ToArgb() == Color.Green.ToArgb(), "export preserves source pixels and order");
                        DataObject data = TransferService.FileData(batch);
                        Check(data.GetFileDropList().Cast<string>().SequenceEqual(batch.Files), "native CF_HDROP keeps all paths in order");
                        Check((string)data.GetData(TransferService.OwnerFormat, false) == batch.Token, "clipboard ownership marker");
                        using (TempStore concurrent = new TempStore(root)) Check(batch.Files.All(File.Exists), "startup cleanup preserves another live session");
                        string sentinel = Path.Combine(root, "user-file.png");
                        File.WriteAllText(sentinel, "keep");
                        TempBatch invalid = new TempBatch { DirectoryPath = root, Files = new[] { sentinel } };
                        Check(!store.DeleteBatch(invalid) && File.Exists(sentinel), "cleanup refuses paths outside owned batch directory");
                        Check(store.DeleteBatch(batch) && batch.Files.All(file => !File.Exists(file)), "explicit cleanup removes only this batch");
                        File.Delete(sentinel);
                    }
                    string orphanFile;
                    using (TempStore crashed = new TempStore(root)) orphanFile = crashed.Prepare(basket.Shots).Files[0];
                    Check(File.Exists(orphanFile), "simulate interrupted session");
                    using (TempStore restart = new TempStore(root)) Check(!File.Exists(orphanFile), "next launch recovers orphaned files");
                    basket.Remove(basket.Shots[1].Id);
                    Check(basket.Shots.Count == 2, "single deletion");
                    basket.Clear();
                    Check(basket.Bytes == 0 && basket.Shots.Count == 0, "clear releases basket contents");
                    Throws(() => basket.CreateCollage(), "empty-copy rejection");
                    for (int i = 0; i < 20; i++) basket.Add(new Bitmap(2, 2));
                    using (Bitmap extra = new Bitmap(2, 2)) Throws(() => basket.Add(extra), "20-image cap preserves existing shots");
                    Check(basket.Shots.Count == 20, "rejected capture does not alter basket");
                }
                TestSession();
                TestShortcuts(root);
                TestModeSettings(root);
                TestShelf();
                TestSingleModeShelf(root);
                if (args.Contains("--clipboard")) TestClipboard(root);
                Console.WriteLine("RESULT: " + passed + " checks passed.");
                return 0;
            }
            catch (Exception error) { Console.Error.WriteLine(error); return 1; }
            finally
            {
                // Delete the test root only if our own cleanup has left it empty.
                if (Directory.Exists(root) && Directory.GetFileSystemEntries(root).Length == 0) Directory.Delete(root, false);
            }
        }

        // Render our own controls, without capturing another application's pixels.
        private static int RenderUi(string destination)
        {
            Directory.CreateDirectory(destination);
            using (ShelfWindow shelf = new ShelfWindow(true))
            {
                shelf.Show();
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(shelf.Width, shelf.Height))
                {
                    shelf.DrawToBitmap(bitmap, shelf.ClientRectangle);
                    bitmap.Save(Path.Combine(destination, "compact.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                Button preview = shelf.Controls.OfType<Button>().First(button => button.AccessibleName == "预览 3 张");
                preview.PerformClick();
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(shelf.Width, shelf.Height))
                {
                    shelf.DrawToBitmap(bitmap, shelf.ClientRectangle);
                    bitmap.Save(Path.Combine(destination, "expanded.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                Console.WriteLine("Rendered real WinForms controls at " + shelf.Width + " physical pixels.");
                shelf.Close();
            }
            using (ShelfWindow singleShelf = new ShelfWindow(true, null, null, null, CaptureMode.Single, Path.Combine(destination, "unused-mode.txt")))
            {
                singleShelf.Show();
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(singleShelf.Width, singleShelf.Height))
                {
                    singleShelf.DrawToBitmap(bitmap, singleShelf.ClientRectangle);
                    bitmap.Save(Path.Combine(destination, "compact-single.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                singleShelf.Close();
            }
            using (ShortcutDialog dialog = new ShortcutDialog(Keys.None, key => null))
            {
                dialog.Show();
                Application.DoEvents();
                using (Bitmap bitmap = new Bitmap(dialog.Width, dialog.Height))
                {
                    dialog.DrawToBitmap(bitmap, new Rectangle(Point.Empty, dialog.Size));
                    bitmap.Save(Path.Combine(destination, "shortcut.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                dialog.Close();
            }
            return 0;
        }

        private static void TestShortcuts(string root)
        {
            Check(ShortcutSettings.IsValid(Keys.F1) && ShortcutSettings.IsValid(Keys.PrintScreen) &&
                ShortcutSettings.IsValid(Keys.Control | Keys.K), "single function keys and modified letters are accepted");
            Check(!ShortcutSettings.IsValid(Keys.A) && !ShortcutSettings.IsValid(Keys.D1) &&
                !ShortcutSettings.IsValid(Keys.Shift | Keys.A) && !ShortcutSettings.IsValid(Keys.Space) &&
                !ShortcutSettings.IsValid(Keys.LWin), "typing keys and unsupported system keys are rejected");
            Check(ShortcutSettings.Display(Keys.Control | Keys.Alt | Keys.D2) == "Ctrl+Alt+2" &&
                ShortcutSettings.Display(Keys.PrintScreen) == "PrtSc", "shortcut labels match actual chords");
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "shortcut.txt");
            Check(ShortcutSettings.Load(path) == Keys.None, "new installs default to mouse-only capture");
            ShortcutSettings.Save(path, Keys.F8);
            Check(ShortcutSettings.Load(path) == Keys.F8, "shortcut persists across reload");
            ShortcutSettings.Save(path, Keys.Control | Keys.K);
            Check(ShortcutSettings.Load(path) == (Keys.Control | Keys.K), "existing shortcut file is replaced");
            File.WriteAllText(path, "invalid");
            Check(ShortcutSettings.Load(path) == Keys.None, "invalid settings fall back to mouse capture");
            File.Delete(path);
            Check(Directory.GetFiles(root, "*.tmp").Length == 0, "settings writes leave no temporary files");

            Dictionary<int, Keys> registered = new Dictionary<int, Keys>();
            Func<int, Keys, bool> register = (id, key) => {
                if (key == Keys.F2 || registered.Values.Contains(key)) return false;
                registered.Add(id, key);
                return true;
            };
            using (CaptureShortcut shortcut = new CaptureShortcut(Keys.F1, register, id => registered.Remove(id)))
            {
                string error;
                Keys saved = Keys.None;
                Check(!shortcut.TryApply(Keys.F2, key => saved = key, out error) &&
                    shortcut.Binding == Keys.F1 && registered.Values.SequenceEqual(new[] { Keys.F1 }) && saved == Keys.None,
                    "hotkey conflict preserves active binding and settings");
                Check(!shortcut.TryApply(Keys.F3, key => { throw new IOException("read-only"); }, out error) &&
                    shortcut.Binding == Keys.F1 && registered.Values.SequenceEqual(new[] { Keys.F1 }),
                    "failed save releases replacement and preserves old hotkey");
                Check(!shortcut.TryApply(Keys.Alt | Keys.Shift | Keys.B, key => saved = key, out error) &&
                    shortcut.Binding == Keys.F1, "capture cannot take the shelf recovery shortcut");
                Check(shortcut.TryApply(Keys.F3, key => saved = key, out error) &&
                    shortcut.Binding == Keys.F3 && registered.Values.SequenceEqual(new[] { Keys.F3 }) && saved == Keys.F3,
                    "successful shortcut replacement releases previous registration");
                Check(shortcut.TryApply(Keys.F3, key => saved = key, out error) && registered.Count == 1,
                    "saving unchanged shortcut does not conflict with itself");
                Check(shortcut.TryApply(Keys.None, key => saved = key, out error) &&
                    registered.Count == 0 && shortcut.Available && shortcut.Binding == Keys.None,
                    "mouse-only choice releases screenshot hotkey");
            }
            Check(registered.Count == 0, "shortcut disposal releases only owned registrations");
            Keys received = Keys.None;
            using (ShortcutInput input = new ShortcutInput { KeyChosen = key => received = key })
            {
                System.Reflection.MethodInfo method = typeof(ShortcutInput).GetMethod("ProcessCmdKey",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                object[] arguments = { new Message(), Keys.Control | Keys.C };
                bool handled = (bool)method.Invoke(input, arguments);
                Check(handled && received == (Keys.Control | Keys.C),
                    "shortcut recorder intercepts textbox editing chords without touching clipboard");
            }
        }

        private static IEnumerable<Button> AllButtons(Control root)
        {
            foreach (Control child in root.Controls)
            {
                Button button = child as Button;
                if (button != null) yield return button;
                foreach (Button nested in AllButtons(child)) yield return nested;
            }
        }

        private static Button FindButton(ShelfWindow shelf, string name)
        { return AllButtons(shelf).Single(button => button.AccessibleName == name); }

        private static void PumpCapture(ShelfWindow shelf, Button capture)
        {
            capture.PerformClick();
            Stopwatch wait = Stopwatch.StartNew();
            while (!shelf.Visible && wait.ElapsedMilliseconds < 2000)
            { Application.DoEvents(); System.Threading.Thread.Sleep(10); }
            if (!shelf.Visible) throw new Exception("Capture did not restore the shelf.");
        }

        private static void TestModeSettings(string root)
        {
            Directory.CreateDirectory(root);
            string path = Path.Combine(root, "capture-mode.txt");
            Check(ModeSettings.Load(path) == CaptureMode.Multi, "missing mode file defaults to multi mode");
            ModeSettings.Save(path, CaptureMode.Single);
            Check(ModeSettings.Load(path) == CaptureMode.Single, "single mode persists across reload");
            ModeSettings.Save(path, CaptureMode.Multi);
            Check(ModeSettings.Load(path) == CaptureMode.Multi, "multi mode replaces previous mode setting");
            File.WriteAllText(path, "garbage");
            Check(ModeSettings.Load(path) == CaptureMode.Multi, "corrupt mode file falls back safely to multi");
            File.Delete(path);
            Check(Directory.GetFiles(root, "*.tmp").Length == 0, "mode writes leave no temporary files");
        }

        private static void TestSingleModeShelf(string root)
        {
            Directory.CreateDirectory(root);
            string modePath = Path.Combine(root, "shelf-mode.txt");
            int captured = 0;
            int singlePublished = 0;
            int lastPublishedWidth = 0;
            int multiPublished = 0;
            bool cancel = false;
            bool failCopy = false;
            ShelfWindow shelf = null;
            shelf = new ShelfWindow(false, () => {
                if (cancel) return null;
                return new Bitmap(30 + ++captured * 10, 20);
            }, basket => { multiPublished = basket.Shots.Count; },
            image => {
                if (failCopy) throw new InvalidOperationException("clipboard busy");
                singlePublished++;
                lastPublishedWidth = image.Width;
            }, CaptureMode.Single, modePath);

            using (shelf)
            {
                shelf.Show();
                Application.DoEvents();
                Button capture = FindButton(shelf, "开始截图");
                Check(capture.Text == "＋ 截单图", "single mode displays distinct capture label");
                PumpCapture(shelf, capture);
                Check(singlePublished == 1 && lastPublishedWidth == 40 && FindButton(shelf, "预览 1 张").Enabled &&
                    FindButton(shelf, "再复制").Enabled, "single mode auto-copies immediately after capture");
                PumpCapture(shelf, capture);
                Check(singlePublished == 2 && lastPublishedWidth == 50 && FindButton(shelf, "预览 1 张").Enabled,
                    "second single capture replaces first shot instead of accumulating");
                cancel = true;
                PumpCapture(shelf, capture);
                Check(singlePublished == 2 && FindButton(shelf, "预览 1 张").Enabled,
                    "cancelling next single capture preserves previous shot");
                cancel = false;
                failCopy = true;
                PumpCapture(shelf, capture);
                Check(singlePublished == 2 && FindButton(shelf, "预览 1 张").Enabled && FindButton(shelf, "重试复制").Enabled,
                    "clipboard busy during single auto-copy preserves shot for retry");
                failCopy = false;
                FindButton(shelf, "重试复制").PerformClick();
                Check(singlePublished == 3 && lastPublishedWidth == 60 && FindButton(shelf, "再复制").Enabled,
                    "retry copy succeeds and publishes preserved shot");

                // Single -> Multi regret recovery keeps the just-captured shot as #1.
                FindButton(shelf, "多图模式").PerformClick();
                Check(ModeSettings.Load(modePath) == CaptureMode.Multi && FindButton(shelf, "开始截图").Text == "＋ 截图" &&
                    FindButton(shelf, "预览 1 张").Enabled && FindButton(shelf, "复制全部").Enabled,
                    "switching single to multi retains current shot as first item in open group");
                PumpCapture(shelf, capture);
                Check(FindButton(shelf, "预览 2 张").Enabled, "capturing after switch to multi appends second shot");

                // Multi -> Single keeps unsent shots instead of silently dropping them.
                FindButton(shelf, "单图模式").PerformClick();
                Check(ModeSettings.Load(modePath) == CaptureMode.Single && FindButton(shelf, "预览 2 张").Enabled &&
                    FindButton(shelf, "复制全部").Enabled,
                    "switching multi to single preserves unsent shots until next capture");
                FindButton(shelf, "复制全部").PerformClick();
                Check(multiPublished == 2, "preserved multi shots can still be copied after switching to single");
                PumpCapture(shelf, capture);
                Check(singlePublished == 4 && lastPublishedWidth == 80 && FindButton(shelf, "预览 1 张").Enabled,
                    "next capture in single mode replaces old shots with one auto-copied image");
                shelf.Close();
            }
            if (File.Exists(modePath)) File.Delete(modePath);
        }

        private static void TestShelf()
        {
            ShelfWindow shelf = null;
            int captured = 0;
            int delivered = 0;
            bool hiddenDuringCapture = true;
            bool cancel = false;
            bool fail = false;
            shelf = new ShelfWindow(false, () => {
                hiddenDuringCapture &= !shelf.Visible;
                if (fail) throw new InvalidOperationException("fixture failure");
                if (cancel) return null;
                return new Bitmap(20 + ++captured, 20);
            }, basket => { delivered = basket.Shots.Count; });
            using (shelf)
            {
                shelf.Show();
                Application.DoEvents();
                Button capture = FindButton(shelf, "开始截图");
                Rectangle bounds = capture.Bounds;
                Button preview = FindButton(shelf, "预览 0 张");
                Check(capture.Enabled && !preview.Enabled, "empty shelf has a direct capture button and separate preview");
                for (int i = 0; i < 5; i++) PumpCapture(shelf, capture);
                Check(FindButton(shelf, "预览 5 张").Enabled && captured == 5 &&
                    capture.Bounds == bounds && capture.Text == "＋ 截图",
                    "five button-triggered captures keep the same visible capture entry");
                Check(hiddenDuringCapture, "shelf is hidden before every capture callback");
                int bottom = shelf.Bottom;
                FindButton(shelf, "预览 5 张").PerformClick();
                Check(shelf.Height > 160 && capture.Bounds == bounds && shelf.Bottom == bottom,
                    "preview expansion retains capture position and shelf bottom");
                FindButton(shelf, "预览 5 张").PerformClick();
                cancel = true;
                PumpCapture(shelf, capture);
                Check(FindButton(shelf, "预览 5 张").Enabled, "cancelled capture retains current group");
                cancel = false;
                fail = true;
                PumpCapture(shelf, capture);
                Check(FindButton(shelf, "预览 5 张").Enabled, "failed capture retains current group and restores shelf");
                fail = false;
                FindButton(shelf, "复制全部").PerformClick();
                Check(delivered == 5 && FindButton(shelf, "再复制一次").Enabled, "copy button publishes all five collected fixtures");
                cancel = true;
                PumpCapture(shelf, capture);
                Check(FindButton(shelf, "预览 5 张").Enabled, "cancel after copy retains the completed group");
                cancel = false;
                PumpCapture(shelf, capture);
                Check(FindButton(shelf, "预览 1 张").Enabled && capture.Bounds == bounds,
                    "capture button starts a fresh group after copy");
                shelf.Close();
            }
        }

        private static void TestSession()
        {
            DateTime start = DateTime.UtcNow;
            using (BasketSession session = new BasketSession())
            {
                session.Add(Program.Sample(Color.Red, 1));
                session.Add(Program.Sample(Color.Blue, 2));
                session.Copy(basket => Check(basket.Shots.Count == 2, "publish receives complete group"), start);
                Check(session.IsCopied && session.LastCopy.Count == 2, "successful copy seals group");
                RecoveryGroup first = session.LastCopy;
                session.Add(Program.Sample(Color.Green, 3));
                Check(!session.IsCopied && session.Current.Shots.Count == 1, "first capture after copy starts separate group");
                using (Basket restored = first.Restore())
                    Check(restored.Shots.Count == 2 && restored.Shots[0].Image.GetPixel(0, 0).ToArgb() == Color.Red.ToArgb() &&
                        restored.Shots[1].Image.GetPixel(0, 0).ToArgb() == Color.Blue.ToArgb(), "previous group survives source disposal with pixel order intact");
                Throws(() => session.Copy(basket => { throw new InvalidOperationException("clipboard busy"); }, start), "failed publish reported");
                Check(!session.IsCopied && session.Current.Shots.Count == 1 && session.LastCopy == first, "failed copy preserves unsent group and recovery");
                Throws(() => session.ContinueLast(start), "resume refuses to overwrite unsent pictures");
                session.CopyLast(basket => Check(basket.Shots.Count == 2, "retry publishes previous complete group"), start.AddMinutes(1));
                Check(!session.IsCopied && session.Current.Shots.Count == 1, "retry does not seal or replace current unsent group");
                session.Expire(start.AddMinutes(22));
                Check(session.LastCopy == null && session.Current.Shots.Count == 1, "expiry clears recovery while retaining unsent pictures");
                session.Copy(basket => { }, start.AddMinutes(22));
                Check(!session.Expire(start.AddMinutes(41)) && session.Current.Shots.Count == 1, "copied group available throughout retry window");
                Check(session.Expire(start.AddMinutes(43)) && session.Current.Shots.Count == 0 && session.LastCopy == null, "expiry releases copied originals and recovery");
            }
            using (BasketSession session = new BasketSession())
            {
                session.Add(Program.Sample(Color.Red, 1));
                session.Add(Program.Sample(Color.Blue, 2));
                session.Copy(basket => { }, start);
                session.ContinueLast(start);
                session.Add(Program.Sample(Color.Green, 3));
                Check(!session.IsCopied && session.Current.Shots.Count == 3, "explicit resume appends to copied group");
                session.Copy(basket => { }, start);
                session.Move(session.Current.Shots[2].Id, -1);
                Check(!session.IsCopied && session.Current.Shots[1].Image.GetPixel(0, 0).ToArgb() == Color.Green.ToArgb(), "editing after copy keeps group open");
                using (Basket restored = session.LastCopy.Restore())
                    Check(restored.Shots[1].Image.GetPixel(0, 0).ToArgb() == Color.Blue.ToArgb(), "edits cannot mutate retry snapshot");
                session.Copy(basket => { }, start);
                session.Remove(Guid.NewGuid());
                Check(session.IsCopied, "no-op deletion does not reopen group");
                session.Remove(session.Current.Shots[0].Id);
                Check(!session.IsCopied && session.Current.Shots.Count == 2, "deletion reopens remaining group");
                session.Clear();
                for (int i = 0; i < Basket.MaximumCount; i++) session.Add(new Bitmap(2, 2));
                session.Copy(basket => { }, start);
                session.Add(new Bitmap(2, 2));
                Check(session.Current.Shots.Count == 1 && session.LastCopy.Count == 20, "full copied group does not prevent starting next group");
                session.Clear();
                Check(session.Current.Shots.Count == 0 && session.LastCopy == null, "clear includes retry state");
                session.ReplaceSingle(Program.Sample(Color.Red, 1));
                session.ReplaceSingle(Program.Sample(Color.Green, 2));
                Check(session.Current.Shots.Count == 1 && !session.IsCopied &&
                    session.Current.Shots[0].Image.GetPixel(0, 0).ToArgb() == Color.Green.ToArgb(),
                    "replace single atomically swaps previous shot");
                session.Copy(basket => { }, start);
                session.ReopenForMulti();
                Check(!session.IsCopied && session.Current.Shots.Count == 1,
                    "reopen for multi unlocks copied single shot for appending");
            }
        }

        private static void TestClipboard(string root)
        {
            IDataObject initial = Clipboard.GetDataObject();
            if (initial != null && initial.GetFormats().Length > 0)
                throw new Exception("Clipboard tests require an empty clipboard; existing user data was left unchanged.");
            using (Basket basket = new Basket())
            using (TransferService service = new TransferService(root))
            {
                basket.Add(Program.Sample(Color.Red, 1));
                basket.Add(Program.Sample(Color.Blue, 2));
                service.CopyFiles(basket);
                string[] files = Clipboard.GetFileDropList().Cast<string>().ToArray();
                Check(files.Length == 2 && files.All(File.Exists), "OS clipboard advertises two existing files");
                Check(Clipboard.GetDataObject().GetDataPresent(TransferService.OwnerFormat, false), "OS clipboard retains ownership marker");
                service.Sweep(DateTime.UtcNow.AddMinutes(21), false);
                Check(files.All(file => !File.Exists(file)) && service.PendingBatches == 0, "expiry reclaims temporary files");
                Check(!Clipboard.ContainsFileDropList(), "expiry invalidates owned clipboard paths");
                Check(basket.Shots.Count == 2, "expiry preserves in-memory originals for recopy");
                service.CopyFiles(basket);
                files = Clipboard.GetFileDropList().Cast<string>().ToArray();
                Clipboard.SetText("ScreenshotBasket-local-test-unrelated");
                service.Sweep(DateTime.UtcNow, true);
                Check(Clipboard.GetText() == "ScreenshotBasket-local-test-unrelated", "cleanup preserves newer unrelated clipboard data");
                Check(files.All(file => !File.Exists(file)), "cleanup deletes superseded batch files");
                Clipboard.Clear();
                service.CopyCollage(basket);
                using (Image image = Clipboard.GetImage()) Check(image != null && image.Width == 480 && image.Height == 456, "OS clipboard accepts memory-only PNG and bitmap");
                Check(Directory.GetFiles(root, "*.png", SearchOption.AllDirectories).Length == 0, "collage copy creates no PNG files");
                service.Sweep(DateTime.UtcNow.AddMinutes(21), false);
                Check(!Clipboard.ContainsImage(), "expiry removes owned collage clipboard image");
                service.CopyCollage(basket);
                service.Sweep(DateTime.UtcNow, true);
                Check(!Clipboard.ContainsImage(), "explicit clear removes owned clipboard image");
                service.CopySingleImage(basket.Shots[0].Image);
                using (Image single = Clipboard.GetImage())
                    Check(single != null && single.Width == 480 && single.Height == 220, "single image copy writes memory bitmap to OS clipboard");
                Check(Directory.GetFiles(root, "*.png", SearchOption.AllDirectories).Length == 0, "single image copy creates no PNG files");
                service.Sweep(DateTime.UtcNow, true);
                Check(!Clipboard.ContainsImage(), "explicit clear removes owned single clipboard image");
            }
        }
    }
}
