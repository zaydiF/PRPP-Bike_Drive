using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BikeDrive
{
    internal sealed class PhotoStore
    {
        private readonly string release;
        private readonly string folder;

        public PhotoStore(string release, string folder)
        {
            this.release = release;
            this.folder = folder;
        }

        public BitmapSource Logo { get { return Load(Path.Combine(release, "Assets", "icon.png")); } }
        public BitmapSource Icon { get { return Load(Path.Combine(release, "Assets", "icon.ico")); } }

        private static BitmapSource Load(string file)
        {
            using (var stream = File.OpenRead(file))
            {
                var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                bitmap.Freeze();
                return bitmap;
            }
        }

        private static bool Owned(string path)
        {
            if (path == null || !path.StartsWith("Photos/", StringComparison.Ordinal) ||
                !path.EndsWith(".jpg", StringComparison.Ordinal))
                return false;
            Guid id;
            return Guid.TryParseExact(path.Substring(7, path.Length - 11), "N", out id);
        }

        public BitmapSource Get(string path)
        {
            if (path != null)
            {
                try
                {
                    if (Owned(path))
                        return Load(Path.Combine(folder, path.Substring(7)));
                    if (path.StartsWith("Assets/", StringComparison.Ordinal) &&
                        Path.GetFileName(path) == path.Substring(7))
                        return Load(Path.Combine(release, path));
                }
                catch (IOException)
                {
                    // A missing product file must not prevent access to its catalog record.
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (FileFormatException)
                {
                }
                catch (NotSupportedException)
                {
                }
            }
            return Load(Path.Combine(release, "Assets", "picture.png"));
        }

        public BitmapSource Prepare(string file)
        {
            var image = Load(file);
            double scale = Math.Min(1.0, Math.Min(300.0 / image.PixelWidth, 200.0 / image.PixelHeight));
            return scale < 1 ? new TransformedBitmap(image, new ScaleTransform(scale, scale)) : image;
        }

        public string Save(BitmapSource image)
        {
            Directory.CreateDirectory(folder);
            string path = "Photos/" + Guid.NewGuid().ToString("N") + ".jpg";
            string file = Path.Combine(folder, path.Substring(7));
            try
            {
                var encoder = new JpegBitmapEncoder { QualityLevel = 90 };
                encoder.Frames.Add(BitmapFrame.Create(image));
                using (var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write))
                    encoder.Save(output);
                return path;
            }
            catch
            {
                File.Delete(file);
                throw;
            }
        }

        public void RemoveOwned(string path)
        {
            if (Owned(path))
                File.Delete(Path.Combine(folder, path.Substring(7)));
        }
    }
}
