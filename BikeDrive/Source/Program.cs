using System;
using System.IO;
using System.Windows;
using System.Windows.Markup;

namespace BikeDrive
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            var application = new Application();
            try
            {
                string release = AppDomain.CurrentDomain.BaseDirectory;
                string local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "BikeDrive.Exam2026.Independent");
                string photos = Path.Combine(release, "Photos");
                if (args.Length == 2 && args[0] == "--data-dir" && Path.IsPathRooted(args[1]))
                {
                    local = Path.GetFullPath(args[1]);
                    photos = Path.Combine(local, "Photos");
                }
                else if (args.Length != 0)
                    throw new ArgumentException("Используйте --data-dir и абсолютный путь к отдельной папке.");
                using (var store = new Store(Path.Combine(local, "catalog.sqlite3"), release))
                    return application.Run(new MainWindow(store, new PhotoStore(release, photos)));
            }
            catch (Exception error)
            {
                MessageBox.Show("Не удалось запустить BikeDrive. Проверьте файлы приложения и доступ к папке данных.\n\n" +
                    error.Message, "Ошибка запуска", MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }
    }
}
