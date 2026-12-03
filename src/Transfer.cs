using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace ScreenshotBasket
{
    internal sealed class TempBatch
    {
        public string DirectoryPath;
        public string[] Files;
        public string Token;
        public DateTime Expires;
    }

    // Own one leased session directory; never recurse through user-selected paths.
    internal sealed class TempStore : IDisposable
    {
        public const string OwnerText = "ScreenshotBasket/v1";
        public readonly string Root;
        public readonly string SessionPath;
        private FileStream lease;

        public TempStore(string root)
        {
            Root = Path.GetFullPath(root);
            Directory.CreateDirectory(Root);
            RejectReparse(Root);
            CleanOrphans();
            SessionPath = Path.Combine(Root, "session-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(SessionPath);
            File.WriteAllText(Path.Combine(SessionPath, "owner.txt"), OwnerText);
            lease = new FileStream(Path.Combine(SessionPath, "session.lock"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        }

        private static void RejectReparse(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("临时目录是链接，已停止文件操作。");
        }

        public TempBatch Prepare(IEnumerable<Shot> shots)
        {
            RejectReparse(Root);
            RejectReparse(SessionPath);
            TempBatch batch = new TempBatch {
                DirectoryPath = Path.Combine(SessionPath, "batch-" + Guid.NewGuid().ToString("N")),
                Token = Guid.NewGuid().ToString("N"),
                Expires = DateTime.UtcNow.AddMinutes(20)
            };
            Directory.CreateDirectory(batch.DirectoryPath);
            List<string> files = new List<string>();
            try
            {
                foreach (Shot shot in shots)
                {
                    string file = Path.Combine(batch.DirectoryPath, "shot-" + (files.Count + 1).ToString("00") + ".png");
                    files.Add(file);
                    shot.Image.Save(file, ImageFormat.Png);
                }
                if (files.Count == 0) throw new InvalidOperationException("收集篮是空的。");
                batch.Files = files.ToArray();
                return batch;
            }
            catch
            {
                batch.Files = files.ToArray();
                DeleteBatch(batch);
                throw;
            }
        }

        public bool DeleteBatch(TempBatch batch)
        {
            string path = Path.GetFullPath(batch.DirectoryPath);
            if (!string.Equals(Path.GetDirectoryName(path), SessionPath, StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(Path.GetFileName(path), @"^batch-[a-f0-9]{32}$")) return false;
            return DeleteOwnedBatch(path);
        }

        private static bool DeleteOwnedBatch(string path)
        {
            if (!Directory.Exists(path)) return true;
            try
            {
                RejectReparse(Path.GetDirectoryName(path));
                RejectReparse(path);
                // Restrict both enumeration and deletion to our exact generated names.
                string[] files = Directory.GetFiles(path);
                if (Directory.GetDirectories(path).Length != 0 || files.Any(file => !Regex.IsMatch(Path.GetFileName(file), @"^shot-[0-9]{2}\.png$"))) return false;
                foreach (string file in files) { RejectReparse(file); File.Delete(file); }
                Directory.Delete(path, false);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        private void CleanOrphans()
        {
            foreach (string session in Directory.GetDirectories(Root, "session-*"))
            {
                if (!Regex.IsMatch(Path.GetFileName(session), @"^session-[a-f0-9]{32}$")) continue;
                try
                {
                    RejectReparse(session);
                    string owner = Path.Combine(session, "owner.txt");
                    string lockPath = Path.Combine(session, "session.lock");
                    if (!File.Exists(owner) || File.ReadAllText(owner) != OwnerText) continue;
                    RejectReparse(owner);
                    if (File.Exists(lockPath)) RejectReparse(lockPath);
                    // An active process keeps the lease exclusively locked.
                    using (new FileStream(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
                    {
                        foreach (string batch in Directory.GetDirectories(session, "batch-*"))
                            if (Regex.IsMatch(Path.GetFileName(batch), @"^batch-[a-f0-9]{32}$")) DeleteOwnedBatch(batch);
                    }
                    RemoveEmptySession(session);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        private static void RemoveEmptySession(string path)
        {
            if (!Directory.Exists(path)) return;
            RejectReparse(path);
            if (Directory.GetDirectories(path).Length != 0) return;
            string[] files = Directory.GetFiles(path);
            if (files.Any(file => Path.GetFileName(file) != "owner.txt" && Path.GetFileName(file) != "session.lock")) return;
            foreach (string file in files) { RejectReparse(file); File.Delete(file); }
            Directory.Delete(path, false);
        }

        public void Dispose()
        {
            if (lease != null) { lease.Dispose(); lease = null; }
            try { RemoveEmptySession(SessionPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    internal sealed class TransferService : IDisposable
    {
        public const string OwnerFormat = "ScreenshotBasket.Owner.v1";
        private TempStore store;
        private readonly string root;
        private readonly List<TempBatch> batches = new List<TempBatch>();
        private readonly HashSet<string> owned = new HashSet<string>();
        private readonly Dictionary<string, DateTime> imageExpiries = new Dictionary<string, DateTime>();
        public int PendingBatches { get { return batches.Count; } }
        public bool CleanupPending { get { return batches.Count > 0 || imageExpiries.Count > 0; } }
        public TransferService(string rootPath) { root = rootPath; store = new TempStore(root); }

        private static DataObject BaseData(string token)
        {
            DataObject data = new DataObject();
            data.SetData(OwnerFormat, false, token);
            // Request that Windows clipboard history/cloud sync not retain captures.
            data.SetData("CanIncludeInClipboardHistory", false, new MemoryStream(new byte[4]));
            data.SetData("CanUploadToCloudClipboard", false, new MemoryStream(new byte[4]));
            return data;
        }

        public static DataObject FileData(TempBatch batch)
        {
            DataObject data = BaseData(batch.Token);
            StringCollection files = new StringCollection();
            files.AddRange(batch.Files);
            data.SetFileDropList(files);
            data.SetData("Preferred DropEffect", false, new MemoryStream(new byte[] { 1, 0, 0, 0 }));
            return data;
        }

        public static DataObject ImageData(Bitmap image, string token)
        {
            DataObject data = BaseData(token);
            data.SetImage(image);
            MemoryStream png = new MemoryStream();
            image.Save(png, ImageFormat.Png);
            png.Position = 0;
            data.SetData("PNG", false, png);
            return data;
        }

        public void CopyFiles(Basket basket)
        {
            if (basket.Shots.Count == 0) throw new InvalidOperationException("先截几张图。");
            if (store == null) store = new TempStore(root);
            TempBatch batch = store.Prepare(basket.Shots);
            try
            {
                Clipboard.SetDataObject(FileData(batch), true, 5, 100);
                batches.Add(batch);
                owned.Add(batch.Token);
            }
            catch
            {
                if (!store.DeleteBatch(batch)) batches.Add(batch);
                throw new InvalidOperationException("剪贴板正在被其他软件使用，请再试一次。截图仍在收集篮。");
            }
        }

        public void CopySingleImage(Bitmap image)
        {
            if (image == null) throw new InvalidOperationException("先截一张图。");
            string token = Guid.NewGuid().ToString("N");
            DataObject data = ImageData(image, token);
            try
            {
                Clipboard.SetDataObject(data, true, 5, 100);
                owned.Add(token);
                imageExpiries[token] = DateTime.UtcNow.AddMinutes(20);
            }
            catch
            {
                throw new InvalidOperationException("剪贴板正在被其他软件使用，点「重试复制」再试。截图已暂存。");
            }
            finally { ((MemoryStream)data.GetData("PNG", false)).Dispose(); }
        }

        public void CopyCollage(Basket basket)
        {
            using (Bitmap image = basket.CreateCollage())
            {
                string token = Guid.NewGuid().ToString("N");
                DataObject data = ImageData(image, token);
                try
                {
                    Clipboard.SetDataObject(data, true, 5, 100);
                    owned.Add(token);
                    imageExpiries[token] = DateTime.UtcNow.AddMinutes(20);
                }
                catch
                {
                    throw new InvalidOperationException("剪贴板正在被其他软件使用，点「再复制一次」再试。截图仍在收集篮。");
                }
                finally { ((MemoryStream)data.GetData("PNG", false)).Dispose(); }
            }
        }

        private static string CurrentToken()
        {
            IDataObject current = Clipboard.GetDataObject();
            return current == null ? null : current.GetData(OwnerFormat, false) as string;
        }

        public int Sweep(DateTime now, bool all)
        {
            int removed = 0;
            foreach (TempBatch batch in batches.ToArray())
            {
                if (!all && now < batch.Expires) continue;
                if (all) batch.Expires = DateTime.MinValue;
                try { if (CurrentToken() == batch.Token) Clipboard.Clear(); }
                catch { continue; } // Keep usable files if the clipboard is locked.
                if (store.DeleteBatch(batch)) { batches.Remove(batch); owned.Remove(batch.Token); removed++; }
            }
            foreach (string token in imageExpiries.Keys.ToArray())
            {
                if (!all && now < imageExpiries[token]) continue;
                if (all) imageExpiries[token] = DateTime.MinValue;
                try { if (CurrentToken() == token) Clipboard.Clear(); }
                catch { continue; }
                imageExpiries.Remove(token);
                owned.Remove(token);
                removed++;
            }
            if (all)
            {
                try { string token = CurrentToken(); if (token != null && owned.Contains(token)) Clipboard.Clear(); }
                catch { }
            }
            return removed;
        }

        public void Dispose()
        {
            Sweep(DateTime.UtcNow, true);
            if (store != null) store.Dispose();
        }
    }
}
