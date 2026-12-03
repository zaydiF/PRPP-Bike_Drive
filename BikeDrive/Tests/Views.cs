using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BikeDrive
{
    internal static partial class Smoke
    {
        private static IEnumerable<DependencyObject> Children(DependencyObject parent)
        {
            yield return parent;
            foreach (var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())
                foreach (var nested in Children(child))
                    yield return nested;
        }

        private static IEnumerable<T> Controls<T>(Window window) where T : DependencyObject
        {
            return Children((DependencyObject)window.Content).OfType<T>();
        }

        private static bool HasButton(Window window, string caption)
        {
            return Controls<Button>(window).Any(b => (b.Content as string) == caption);
        }

        private static void Click(Window window, string caption)
        {
            var button = Controls<Button>(window).First(b => (b.Content as string) == caption);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        private static void SignIn(MainWindow window, Role role, string password)
        {
            Controls<TextBox>(window).Single().Text = "view-" + role;
            Controls<PasswordBox>(window).Single().Password = password;
            Click(window, "Войти");
        }

        private static void Capture(Window window, string folder, string name, int width, int height)
        {
            if (folder == null)
                return;
            Directory.CreateDirectory(folder);
            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(width, height));
            content.Arrange(new Rect(0, 0, width, height));
            content.UpdateLayout();
            var bitmap = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(content);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using (var file = File.Create(Path.Combine(folder, name + ".png")))
                encoder.Save(file);
        }

        private static void RunViews(string release, string scratch, string captures)
        {
            var app = new Application();
            string file = Path.Combine(scratch, "views.sqlite3");
            var photos = new PhotoStore(release, Path.Combine(scratch, "Photos"));
            using (var store = new Store(file, release))
            {
                string password = Guid.NewGuid().ToString("N");
                byte[] salt = Guid.NewGuid().ToByteArray();
                using (var db = new Database(file))
                {
                    string digest = Convert.ToBase64String(Store.HashPassword(password, salt));
                    db.Execute("INSERT INTO users VALUES(NULL, 1, ?, ?, ?, ?)",
                        "Тестовый клиент", "view-Client", Convert.ToBase64String(salt), digest);
                    db.Execute("INSERT INTO users VALUES(NULL, 2, ?, ?, ?, ?)",
                        "Тестовый менеджер", "view-Manager", Convert.ToBase64String(salt), digest);
                    db.Execute("INSERT INTO users VALUES(NULL, 3, ?, ?, ?, ?)",
                        "Тестовый администратор", "view-Admin", Convert.ToBase64String(salt), digest);
                }

                var window = new MainWindow(store, photos);
                Check(window.Title.StartsWith("Вход"), "The first window is login");
                Capture(window, captures, "01-login", 1060, 680);
                SignIn(window, Role.Client, password + "!");
                Check(Controls<TextBlock>(window).Any(t => t.Text.StartsWith("Неверный логин")), "Bad credentials feedback");
                Capture(window, captures, "02-invalid-login", 1060, 680);
                Click(window, "Войти как гость");
                Check(Controls<ComboBox>(window).Count() == 0 && !HasButton(window, "Заказы"), "Guest catalog only");
                Capture(window, captures, "03-guest", 1060, 680);
                Click(window, "Назад");
                SignIn(window, Role.Client, password);
                Check(Controls<ComboBox>(window).Count() == 0 && HasButton(window, "Выйти") &&
                    !HasButton(window, "Заказы"), "Client catalog only");
                Click(window, "Выйти");
                SignIn(window, Role.Manager, password);
                Check(Controls<ComboBox>(window).Count() == 2 && !HasButton(window, "Добавить товар"), "Manager filters but cannot edit");
                var filters = Controls<ComboBox>(window).ToList();
                filters[1].SelectedIndex = 4;
                Controls<TextBox>(window).Single().Text = "slash велострана";
                filters[0].SelectedIndex = 3;
                Check(filters[1].SelectedIndex == 4 && Controls<TextBlock>(window).Any(
                    t => t.Text.StartsWith("Товаров: 2 из")), "WPF real-time combined search and range retain sort");
                Capture(window, captures, "04-manager-catalog", 1060, 680);
                Click(window, "Заказы");
                Check(!HasButton(window, "Добавить заказ") && !HasButton(window, "Удалить"), "Manager orders are read-only");
                Capture(window, captures, "05-manager-orders", 1060, 680);
                Click(window, "Назад");
                Check(Controls<ComboBox>(window).Last().SelectedIndex == 4, "Back retains sort");
                Click(window, "Выйти");
                SignIn(window, Role.Admin, password);
                Check(HasButton(window, "Добавить товар") && HasButton(window, "Удалить"), "Admin product edit actions");
                Capture(window, captures, "06-admin-catalog", 1060, 680);
                Session admin = store.Login("view-Admin", password);
                var rows = store.Products();
                var product = new ProductEditor(store, photos, admin, rows[0]);
                Check(Controls<TextBox>(product).Any(t => t.IsReadOnly && t.Text == "1"), "Read-only product ID");
                Capture(product, captures, "07-product-editor", 860, 885);
                var newProduct = new ProductEditor(store, photos, admin, null);
                Check(!Controls<TextBox>(newProduct).Any(t => t.IsReadOnly), "No ID on create");
                Click(window, "Заказы");
                Check(HasButton(window, "Добавить заказ") && HasButton(window, "Удалить"), "Admin order edit actions");
                var order = new OrderEditor(store, photos, admin, store.Orders(admin)[0]);
                Check(Controls<ListBox>(order).Single().Items.Count == 2, "Editor loaded order relations");
                Capture(order, captures, "08-order-editor", 775, 800);

                BitmapSource scaled = photos.Prepare(Path.Combine(release, "Assets", "1.JPG"));
                Check(scaled.PixelWidth <= 300 && scaled.PixelHeight <= 200, "Photo dimensions are bounded");
                string oldPath = photos.Save(scaled);
                string newPath = photos.Save(scaled);
                var updated = rows[0];
                updated.Photo = oldPath;
                store.SaveProduct(admin, updated);
                ProductEditor.Cleanup(window, store, photos, oldPath);
                Check(File.Exists(Path.Combine(scratch, oldPath)), "Photo still in use is not removed");
                updated.Photo = newPath;
                store.SaveProduct(admin, updated);
                ProductEditor.Cleanup(window, store, photos, oldPath);
                Check(!File.Exists(Path.Combine(scratch, oldPath)) && photos.Get(newPath).PixelWidth <= 300,
                    "Replacement saved and obsolete photo removed after persistence");
                order.Close();
                newProduct.Close();
                product.Close();
                window.Close();
            }
            app.Shutdown();
            Console.WriteLine("BikeDrive WPF, role navigation and photo checks passed.");
        }
    }
}
