using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace BikeDrive
{
    internal abstract class Editor : Window
    {
        protected readonly StackPanel Fields = new StackPanel();
        protected readonly DockPanel Layout = new DockPanel { Background = Brushes.White };

        protected Editor(PhotoStore photos, string title, double width, double height)
        {
            Ui.Setup(this, photos);
            Title = title + " — ВелосипедДрайв";
            Width = width;
            Height = height;
            MinWidth = 530;
            MinHeight = 470;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            var header = Ui.Panel(Ui.Text(title, 24, Brushes.White, true), Ui.Secondary, new Thickness(20, 14, 20, 14));
            DockPanel.SetDock(header, Dock.Top);
            Layout.Children.Add(header);
            Content = Layout;
        }

        protected void Finish(Action save, UIElement content)
        {
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var confirm = Ui.Button("Сохранить", save, true);
            buttons.Children.Add(confirm);
            var cancel = Ui.Button("Отмена", Close);
            cancel.IsCancel = true;
            buttons.Children.Add(cancel);
            var footer = Ui.Panel(buttons, Ui.Pale, new Thickness(16, 10, 8, 10));
            DockPanel.SetDock(footer, Dock.Bottom);
            Layout.Children.Add(footer);
            Layout.Children.Add(new ScrollViewer
            {
                Content = Ui.Panel(content, Brushes.White, new Thickness(20, 12, 20, 12)),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            });
        }

        protected void Add(string caption, Control control)
        {
            Fields.Children.Add(Ui.Labeled(caption, control));
        }

        protected static int Choice(ComboBox field)
        {
            var selected = field.SelectedItem as Lookup;
            return selected == null ? 0 : selected.Id;
        }
    }

    internal sealed class ProductEditor : Editor
    {
        private readonly Store store;
        private readonly PhotoStore photos;
        private readonly Session session;
        private readonly Product original;
        private readonly Image preview;
        private BitmapSource replacement;
        private bool removed;
        private readonly TextBox article, name, description, maker, unit, price, stock, discount;
        private readonly ComboBox category, supplier;

        public ProductEditor(Store store, PhotoStore photos, Session session, Product product)
            : base(photos, product == null ? "Добавление товара" : "Редактирование товара", 860, 790)
        {
            this.store = store;
            this.photos = photos;
            this.session = session;
            original = product;
            Product data = product ?? new Product();
            if (data.Id != 0)
            {
                var id = Ui.Field(data.Id.ToString(CultureInfo.InvariantCulture));
                id.IsReadOnly = true;
                Add("ID товара", id);
            }

            article = Ui.Field(data.Article);
            name = Ui.Field(data.Name);
            var categories = store.Categories();
            var suppliers = store.Suppliers();
            category = Ui.Combo(categories, categories.FindIndex(c => c.Id == data.CategoryId));
            supplier = Ui.Combo(suppliers, suppliers.FindIndex(s => s.Id == data.SupplierId));
            description = Ui.Field(data.Description);
            description.AcceptsReturn = true;
            description.TextWrapping = TextWrapping.Wrap;
            description.Height = 72;
            description.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
            maker = Ui.Field(data.Maker);
            unit = Ui.Field(data.Unit);
            price = Ui.Field((data.Price / 100m).ToString("0.00", Catalog.Russian));
            stock = Ui.Field(data.Stock.ToString(Catalog.Russian));
            discount = Ui.Field((data.Discount / 100m).ToString("0.##", Catalog.Russian));
            Add("Артикул", article);
            Add("Наименование", name);
            Add("Категория", category);
            Add("Описание товара", description);
            Add("Производитель", maker);
            Add("Поставщик", supplier);
            Add("Цена, ₽", price);
            Add("Единица измерения", unit);
            Add("Количество на складе", stock);
            Add("Действующая скидка, %", discount);

            var media = new StackPanel { Margin = new Thickness(22, 0, 0, 0) };
            media.Children.Add(Ui.Text("Фото товара", 17, Ui.Accent, true));
            preview = new Image
            {
                Source = photos.Get(data.Photo),
                Width = 260,
                Height = 174,
                Stretch = Stretch.Uniform
            };
            var slot = Ui.Panel(preview, Ui.Pale, new Thickness(7));
            slot.Margin = new Thickness(0, 8, 0, 8);
            media.Children.Add(slot);
            var choose = Ui.Button("Выбрать фото…", Choose);
            choose.Margin = new Thickness(0, 0, 0, 7);
            media.Children.Add(choose);
            var clear = Ui.Button("Убрать фото", () =>
            {
                removed = true;
                replacement = null;
                preview.Source = photos.Get(null);
            });
            clear.Margin = new Thickness(0, 0, 0, 7);
            media.Children.Add(clear);
            media.Children.Add(Ui.Text("Фото сохраняется пропорционально, не более 300 × 200 пикселей.", 13, Ui.Accent));
            var body = new DockPanel();
            DockPanel.SetDock(media, Dock.Right);
            body.Children.Add(media);
            body.Children.Add(Fields);
            Finish(Save, body);
        }

        private void Choose()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Выберите фото товара",
                Filter = "Изображения (*.jpg; *.jpeg; *.png; *.bmp)|*.jpg;*.jpeg;*.png;*.bmp",
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) != true)
                return;
            try
            {
                replacement = photos.Prepare(dialog.FileName);
                preview.Source = replacement;
                removed = false;
            }
            catch (Exception error)
            {
                Ui.Error(this, error, "Не удалось открыть фото. Выберите доступный файл JPEG, PNG или BMP.");
            }
        }

        private void Save()
        {
            string uploaded = null;
            string previous = original == null ? null : original.Photo;
            try
            {
                var product = new Product
                {
                    Id = original == null ? 0 : original.Id,
                    Article = article.Text,
                    Name = name.Text,
                    CategoryId = Choice(category),
                    Description = description.Text.Trim(),
                    Maker = maker.Text,
                    SupplierId = Choice(supplier),
                    Unit = unit.Text,
                    Price = Catalog.MinorUnits(price.Text, "Цена", Catalog.MaxPrice),
                    Stock = Catalog.Whole(stock.Text, "Количество на складе", 0),
                    Discount = (int)Catalog.MinorUnits(discount.Text, "Скидка (0–100%)", 10000),
                    Photo = removed ? null : previous
                };
                if (replacement != null)
                {
                    uploaded = photos.Save(replacement);
                    product.Photo = uploaded;
                }
                store.SaveProduct(session, product);
            }
            catch (Exception error)
            {
                Cleanup(this, store, photos, uploaded);
                var sqlite = error as SqliteFailure;
                string message = sqlite != null && sqlite.Code == 19
                    ? "Проверьте, не занят ли артикул, и выберите существующих поставщика и категорию."
                    : "Не удалось сохранить товар. Проверьте данные и доступ к папке приложения.";
                Ui.Error(this, error, message);
                return;
            }
            if (removed || uploaded != null)
                Cleanup(this, store, photos, previous);
            DialogResult = true;
        }

        internal static void Cleanup(Window owner, Store store, PhotoStore photos, string path)
        {
            if (path == null || !path.StartsWith("Photos/", StringComparison.Ordinal))
                return;
            try
            {
                if (!store.PhotoInUse(path))
                    photos.RemoveOwned(path);
            }
            catch (Exception)
            {
                Ui.Warn(owner, "Не удалось удалить старый файл фото из папки приложения.");
            }
        }
    }

    internal sealed class OrderEditor : Editor
    {
        private readonly Store store;
        private readonly Session session;
        private readonly int id;
        private readonly ComboBox status, pickup, customer, product;
        private readonly TextBox ordered, delivery, code, quantity;
        private readonly ListBox lines = new ListBox { MinHeight = 72, MaxHeight = 110 };

        public OrderEditor(Store store, PhotoStore photos, Session session, Order order)
            : base(photos, order == null ? "Добавление заказа" : "Редактирование заказа", 775, 755)
        {
            this.store = store;
            this.session = session;
            Order data = order ?? new Order();
            id = data.Id;
            if (id != 0)
            {
                var orderNumber = Ui.Field(id.ToString(Catalog.Russian));
                orderNumber.IsReadOnly = true;
                Add("Номер заказа", orderNumber);
            }
            var statuses = store.Statuses();
            var points = store.PickupPoints();
            var customers = store.Customers();
            status = Ui.Combo(statuses, statuses.FindIndex(s => s.Id == data.StatusId));
            pickup = Ui.Combo(points, points.FindIndex(p => p.Id == data.PickupId));
            customer = Ui.Combo(customers, customers.FindIndex(c => c.Id == data.CustomerId));
            ordered = DateField(data.Ordered);
            delivery = DateField(data.Delivery);
            code = Ui.Field(data.Code);
            Add("Статус заказа", status);
            Add("Адрес пункта выдачи", pickup);
            Add("Клиент", customer);
            Add("Код получения", code);
            var dates = new Grid();
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            dates.ColumnDefinitions.Add(new ColumnDefinition());
            var orderDate = Ui.Labeled("Дата заказа (дд.мм.гггг)", ordered);
            orderDate.Margin = new Thickness(0, 0, 12, 8);
            dates.Children.Add(orderDate);
            var pickupDate = Ui.Labeled("Дата выдачи (дд.мм.гггг)", delivery);
            Grid.SetColumn(pickupDate, 1);
            dates.Children.Add(pickupDate);
            Fields.Children.Add(dates);
            if (id != 0 && data.Ordered == null)
                Fields.Children.Add(Ui.Text("Дата заказа не указана в исходных данных. Введите подтверждённую дату.", 14, Ui.Accent));

            var products = store.Products().Select(p => new Lookup { Id = p.Id, Name = p.Article + " — " + p.Name }).ToList();
            product = Ui.Combo(products, -1);
            quantity = Ui.Field("1");
            Add("Артикул товара", product);
            var itemRow = new StackPanel { Orientation = Orientation.Horizontal };
            itemRow.Children.Add(Ui.Text("Количество: "));
            quantity.Width = 70;
            quantity.Margin = new Thickness(5, 0, 12, 0);
            itemRow.Children.Add(quantity);
            itemRow.Children.Add(Ui.Button("Добавить / обновить", PutItem));
            itemRow.Children.Add(Ui.Button("Убрать позицию", () =>
            {
                if (lines.SelectedItem != null)
                    lines.Items.Remove(lines.SelectedItem);
            }));
            Fields.Children.Add(itemRow);
            lines.Margin = new Thickness(0, 8, 0, 0);
            lines.DisplayMemberPath = "Caption";
            foreach (OrderItem item in data.Items)
                lines.Items.Add(new Line(item, products.First(p => p.Id == item.ProductId).Name));
            lines.SelectionChanged += delegate
            {
                var selected = lines.SelectedItem as Line;
                if (selected != null)
                {
                    product.SelectedIndex = products.FindIndex(p => p.Id == selected.Item.ProductId);
                    quantity.Text = selected.Item.Quantity.ToString(Catalog.Russian);
                }
            };
            Fields.Children.Add(lines);
            Finish(Save, Fields);
        }

        private static TextBox DateField(string date)
        {
            return Ui.Field(date == null ? "" : MainWindow.DisplayDate(date));
        }

        private static string NormalizeDate(string text, string field)
        {
            DateTime value;
            if (!DateTime.TryParseExact(text.Trim(), "dd.MM.yyyy", Catalog.Russian, DateTimeStyles.None, out value))
                throw new ArgumentException(field + ": введите действительную дату в формате дд.мм.гггг.");
            return value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        private void PutItem()
        {
            try
            {
                var p = product.SelectedItem as Lookup;
                if (p == null)
                    throw new ArgumentException("Выберите товар по артикулу.");
                int count = Catalog.Whole(quantity.Text, "Количество", 1);
                var line = new Line(new OrderItem { ProductId = p.Id, Quantity = count }, p.Name);
                var existing = lines.Items.Cast<Line>().FirstOrDefault(l => l.Item.ProductId == p.Id);
                if (existing == null)
                    lines.Items.Add(line);
                else
                    lines.Items[lines.Items.IndexOf(existing)] = line;
                lines.SelectedItem = line;
            }
            catch (Exception error)
            {
                Ui.Error(this, error, "Не удалось изменить позицию заказа.");
            }
        }

        private void Save()
        {
            try
            {
                store.SaveOrder(session, new Order
                {
                    Id = id,
                    StatusId = Choice(status),
                    PickupId = Choice(pickup),
                    CustomerId = Choice(customer),
                    Code = code.Text,
                    Ordered = NormalizeDate(ordered.Text, "Дата заказа"),
                    Delivery = NormalizeDate(delivery.Text, "Дата выдачи"),
                    Items = lines.Items.Cast<Line>().Select(l => l.Item).ToList()
                });
            }
            catch (Exception error)
            {
                Ui.Error(this, error, "Не удалось сохранить заказ. Проверьте, что выбранные записи ещё существуют.");
                return;
            }
            DialogResult = true;
        }

        private sealed class Line
        {
            public readonly OrderItem Item;
            public string Caption { get; private set; }

            public Line(OrderItem item, string label)
            {
                Item = item;
                Caption = label + " × " + item.Quantity;
            }
        }
    }
}
