using System;
using System.Globalization;
using System.IO;
using System.Windows;

namespace Comfort
{
    internal static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            var app = new Application();
            var russian = CultureInfo.GetCultureInfo("ru-RU");
            CultureInfo.CurrentCulture = russian;
            CultureInfo.CurrentUICulture = russian;

            try
            {
                string baseDirectory = AppDomain.CurrentDomain.BaseDirectory;
                string databaseFile = DatabaseFile(args);
                using (var store = new ProductStore(databaseFile, Path.Combine(baseDirectory, "Database")))
                {
                    return app.Run(new ComfortWindow(store, Path.Combine(baseDirectory, "Assets")));
                }
            }
            catch (Exception error)
            {
                MessageBox.Show("Приложение не удалось запустить. Проверьте комплект файлов, путь к базе " +
                    "и права записи.\n\n" + error.Message, "Ошибка запуска — Комфорт",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return 1;
            }
        }

        private static string DatabaseFile(string[] args)
        {
            if (args.Length == 0)
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "ComfortFurnitureWpf", "comfort.sqlite3");
            if (args.Length == 2 && args[0] == "--database" && !String.IsNullOrWhiteSpace(args[1]))
                return Path.GetFullPath(args[1]);
            throw new ArgumentException("Допустимый параметр запуска: --database <путь к файлу>.");
        }
    }
}
