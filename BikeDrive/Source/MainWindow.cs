using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace BikeDrive
{
    internal sealed class MainWindow : Window
    {
        private readonly Store store;
        private readonly PhotoStore photos;
        private readonly ImageSource logo;
        private Session session;
        private string query = "";
        private int range;
        private int sort;
        private bool editorOpen;

        public MainWindow(Store store, PhotoStore photos)
        {
            this.store = store;
            this.photos = photos;
            logo = photos.Logo;
            Ui.Setup(this, photos);
            Width = 1100;
            Height = 760;
            MinWidth = 770;
            MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            OpenLogin();
        }

        private DockPanel Frame(string title)
        {
            Title = title + " — ВелосипедДрайв";
            var frame = new DockPanel { Background = Brushes.White, LastChildFill = true };
            var heading = new DockPanel { LastChildFill = true };
            var icon = new Image
            {
                Source = logo,
                Width = 54,
                Height = 54,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 15, 0)
            };
            DockPanel.SetDock(icon, Dock.Left);
            heading.Children.Add(icon);
            if (session != null)
            {
                var identity = new StackPanel { VerticalAlignment = VerticalAlignment.Center, MaxWidth = 330 };
                var name = Ui.Text(session.Name, 15, Brushes.White, true);
                name.TextAlignment = TextAlignment.Right;
                identity.Children.Add(name);
                var role = Ui.Text(RoleName(session.Role), 13, Brushes.White);
                role.TextAlignment = TextAlignment.Right;
                identity.Children.Add(role);
                DockPanel.SetDock(identity, Dock.Right);
                heading.Children.Add(identity);
            }
            var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            titles.Children.Add(Ui.Text("ООО «ВелосипедДрайв»", 13, Brushes.White));
            titles.Children.Add(Ui.Text(title, 26, Brushes.White, true));
            heading.Children.Add(titles);
            var bar = Ui.Panel(heading, Ui.Secondary, new Thickness(22, 13, 22, 13));
            DockPanel.SetDock(bar, Dock.Top);
            frame.Children.Add(bar);
            return frame;
        }

        private static string RoleName(Role role)
        {
            switch (role)
            {
                case Role.Admin: return "Администратор";
                case Role.Manager: return "Менеджер";
                case Role.Client: return "Клиент";
                default: return "Гостевой режим";
            }
        }

        internal void OpenLogin()
        {
            session = null;
            query = "";
            range = 0;
            sort = 0;
            var frame = Frame("Вход в систему");
            var fields = new StackPanel { Width = 330 };
            fields.Children.Add(Ui.Text("ВелосипедДрайв", 29, Ui.Accent, true));
            var instruction = Ui.Text("Войдите в свою учётную запись или откройте каталог в гостевом режиме.");
            instruction.Margin = new Thickness(0, 8, 0, 15);
            fields.Children.Add(instruction);
            var login = Ui.Field();
            login.MaxLength = 256;
            var password = new PasswordBox
            {
                MinHeight = 31,
                Padding = new Thickness(7, 3, 7, 3),
                BorderBrush = Ui.Secondary,
                MaxLength = 256
            };
            fields.Children.Add(Ui.Labeled("Логин", login));
            fields.Children.Add(Ui.Labeled("Пароль", password));
            var errorText = Ui.Text("", 14, Brushes.DarkRed);
            errorText.MinHeight = 25;
            fields.Children.Add(errorText);
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var enter = Ui.Button("Войти", () =>
            {
                if (string.IsNullOrWhiteSpace(login.Text) || password.Password.Length == 0)
                {
                    errorText.Text = "Введите логин и пароль.";
                    return;
                }
                Run(() =>
                {
                    Session identity = store.Login(login.Text, password.Password);
                    password.Clear();
                    if (identity == null)
                    {
                        errorText.Text = "Неверный логин или пароль. Проверьте данные и повторите.";
                        password.Focus();
                    }
                    else
                        OpenCatalog(identity);
                }, "Не удалось проверить данные. Повторите попытку.");
            }, true);
            enter.IsDefault = true;
            actions.Children.Add(enter);
            actions.Children.Add(Ui.Button("Войти как гость", () => Run(() => OpenCatalog(Session.Guest))));
            fields.Children.Add(actions);
            var panel = Ui.Panel(fields, Ui.Pale, new Thickness(28));
            panel.BorderBrush = Ui.Line;
            panel.BorderThickness = new Thickness(1);
            panel.HorizontalAlignment = HorizontalAlignment.Center;
            panel.VerticalAlignment = VerticalAlignment.Center;
            frame.Children.Add(panel);
            Content = frame;
            Keyboard.Focus(login);
        }

        private void Run(Action action, string fallback = "Не удалось загрузить данные. Повторите действие.")
        {
            try
            {
                action();
            }
            catch (Exception error)
            {
                Ui.Error(this, error, fallback);
            }
        }

        internal void OpenCatalog(Session identity)
        {
            var products = store.Products();
            session = identity;
            var frame = Frame("Каталог товаров");
            var toolbar = new StackPanel { Orientation = Orientation.Horizontal };
            if (identity.CanEdit)
                toolbar.Children.Add(Ui.Button("Добавить товар", () => EditProduct(null), true));
            if (identity.FilterAllowed)
                toolbar.Children.Add(Ui.Button("Заказы", () => Run(OpenOrders)));
            toolbar.Children.Add(Ui.Button(identity.Role == Role.Guest ? "Назад" : "Выйти", OpenLogin));
            var controls = new StackPanel();
            controls.Children.Add(toolbar);
            var count = Ui.Text("", 14, Ui.Accent, true);
            count.Margin = new Thickness(0, 8, 0, 0);
            var cards = new StackPanel { Margin = new Thickness(20, 10, 20, 14) };
            var scroller = new ScrollViewer
            {
                Content = cards,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            Action refresh = () =>
            {
                var visible = identity.FilterAllowed
                    ? Catalog.Select(products, query, range, sort).ToList() : products;
                count.Text = "Товаров: " + visible.Count + " из " + products.Count;
                cards.Children.Clear();
                foreach (Product product in visible)
                    cards.Children.Add(ProductCard(product));
                if (visible.Count == 0)
                    cards.Children.Add(Ui.Text("Товары не найдены. Измените условия поиска или фильтрации."));
                scroller.ScrollToTop();
            };
            if (identity.FilterAllowed)
            {
                var search = Ui.Field(query);
                search.ToolTip = "Артикул, название, категория, описание, производитель, поставщик, единица измерения";
                var discounts = Ui.Combo(new[] { "Все диапазоны", "0–11,99%", "12–18,99%", "19% и более" }, range);
                var orderBy = Ui.Combo(new[] { "По умолчанию", "Остаток: по возрастанию", "Остаток: по убыванию",
                    "Цена: по возрастанию", "Цена: по убыванию", "Скидка: по возрастанию", "Скидка: по убыванию" }, sort);
                var filterGrid = new Grid { Margin = new Thickness(0, 8, 0, 0) };
                AddColumn(filterGrid, new GridLength(2, GridUnitType.Star));
                AddColumn(filterGrid, new GridLength(1, GridUnitType.Star));
                AddColumn(filterGrid, new GridLength(1.35, GridUnitType.Star));
                FilterField(filterGrid, 0, "Поиск по товарам", search);
                FilterField(filterGrid, 1, "Действующая скидка", discounts);
                FilterField(filterGrid, 2, "Сортировка", orderBy);
                controls.Children.Add(filterGrid);
                search.TextChanged += delegate
                {
                    query = search.Text;
                    refresh();
                };
                discounts.SelectionChanged += delegate
                {
                    range = discounts.SelectedIndex;
                    refresh();
                };
                orderBy.SelectionChanged += delegate
                {
                    sort = orderBy.SelectedIndex;
                    refresh();
                };
            }
            controls.Children.Add(count);
            var controlPanel = Ui.Panel(controls, Ui.Pale, new Thickness(22, 12, 22, 12));
            DockPanel.SetDock(controlPanel, Dock.Top);
            frame.Children.Add(controlPanel);
            frame.Children.Add(scroller);
            refresh();
            Content = frame;
        }

        private static void FilterField(Grid grid, int column, string caption, Control control)
        {
            FrameworkElement field = Ui.Labeled(caption, control);
            field.Margin = new Thickness(0, 0, column == 2 ? 0 : 12, 0);
            Place(grid, column, field);
        }

        private static void AddColumn(Grid grid, GridLength width)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        private static void Place(Grid grid, int column, UIElement content)
        {
            Grid.SetColumn(content, column);
            grid.Children.Add(content);
        }

        private FrameworkElement ProductCard(Product product)
        {
            bool largeDiscount = product.Discount > 1500 && product.Stock > 0;
            Brush background = product.Stock == 0 ? Brushes.LightGray : largeDiscount ? Ui.Discount : Brushes.White;
            Brush foreground = largeDiscount ? Brushes.White : Brushes.Black;
            var grid = new Grid { Background = background };
            AddColumn(grid, new GridLength(162));
            AddColumn(grid, new GridLength(1, GridUnitType.Star));
            AddColumn(grid, new GridLength(130));
            var image = new Image
            {
                Source = photos.Get(product.Photo),
                Height = 112,
                Width = 132,
                Stretch = Stretch.Uniform,
                VerticalAlignment = VerticalAlignment.Center
            };
            Place(grid, 0, Cell(image, Brushes.White));
            var details = new StackPanel();
            details.Children.Add(Ui.Text(product.Category + " | " + product.Name, 16, foreground, true));
            details.Children.Add(Ui.Text("Артикул: " + product.Article, 14, foreground));
            details.Children.Add(Ui.Text("Описание товара: " + product.Description, 14, foreground));
            details.Children.Add(Ui.Text("Производитель: " + product.Maker, 14, foreground));
            details.Children.Add(Ui.Text("Поставщик: " + product.Supplier, 14, foreground));
            var prices = new StackPanel { Orientation = Orientation.Horizontal };
            prices.Children.Add(Ui.Text("Цена: ", 14, foreground));
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            if (product.Discount > 0)
            {
                var original = Ui.Text(Catalog.Money(product.Price) + "  ", 14, Brushes.Red);
                original.TextDecorations = TextDecorations.Strikethrough;
                label.Children.Add(original);
            }
            decimal final = Math.Round(product.Price * (1m - product.Discount / 10000m), 0, MidpointRounding.AwayFromZero);
            label.Children.Add(Ui.Text(Catalog.Money(final), 14, Brushes.Black, true));
            prices.Children.Add(Ui.Panel(label, Brushes.White, new Thickness(4, 0, 4, 0)));
            details.Children.Add(prices);
            details.Children.Add(Ui.Text("Единица измерения: " + product.Unit, 14, foreground));
            details.Children.Add(Ui.Text("Количество на складе: " + product.Stock, 14, foreground));
            Place(grid, 1, Cell(details, background));
            var discount = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var caption = Ui.Text("Действующая скидка", 13, foreground);
            caption.TextAlignment = TextAlignment.Center;
            discount.Children.Add(caption);
            var number = Ui.Text((product.Discount / 100m).ToString("0.##", Catalog.Russian) + "%", 23, foreground, true);
            number.TextAlignment = TextAlignment.Center;
            discount.Children.Add(number);
            Place(grid, 2, Cell(discount, background));
            return Card(grid, session.CanEdit ? (Action)(() => EditProduct(product)) : null,
                () => DeleteProduct(product));
        }

        private static Border Cell(UIElement body, Brush background)
        {
            return new Border
            {
                Child = body,
                Background = background,
                Padding = new Thickness(9),
                BorderThickness = new Thickness(1),
                BorderBrush = Ui.Line
            };
        }

        private static FrameworkElement Card(FrameworkElement content, Action edit, Action delete)
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
            if (edit == null)
                box.Children.Add(content);
            else
            {
                var button = new Button
                {
                    Content = content,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(1),
                    BorderBrush = Ui.Line,
                    Background = Brushes.White,
                    ToolTip = "Нажмите для редактирования",
                    Cursor = Cursors.Hand
                };
                button.Click += delegate { edit(); };
                box.Children.Add(button);
                var action = Ui.Button("Удалить", delete);
                action.HorizontalAlignment = HorizontalAlignment.Right;
                action.Margin = new Thickness(0, 3, 0, 0);
                box.Children.Add(action);
            }
            return box;
        }

        private void EditProduct(Product product)
        {
            OpenEditor(() => new ProductEditor(store, photos, session, product),
                () => OpenCatalog(session));
        }

        private void OpenEditor(Func<Window> create, Action refresh)
        {
            if (!session.CanEdit || editorOpen)
                return;
            editorOpen = true;
            try
            {
                Run(() =>
                {
                    Window editor = create();
                    editor.Owner = this;
                    if (editor.ShowDialog() == true)
                        refresh();
                });
            }
            finally
            {
                editorOpen = false;
            }
        }

        private void DeleteProduct(Product product)
        {
            if (!session.CanEdit || !Ui.Confirm(this, "Удалить товар «" + product.Name + "»? Это действие нельзя отменить."))
                return;
            Run(() =>
            {
                try
                {
                    store.DeleteProduct(session, product.Id);
                }
                catch (SqliteFailure error)
                {
                    if (error.Code != 19)
                        throw;
                    Ui.Warn(this, "Товар нельзя удалить: он входит в один или несколько заказов.");
                    return;
                }
                ProductEditor.Cleanup(this, store, photos, product.Photo);
                OpenCatalog(session);
            }, "Не удалось удалить товар. Обновите каталог и повторите действие.");
        }

        internal void OpenOrders()
        {
            var orders = store.Orders(session);
            var frame = Frame("Заказы");
            var toolbar = new StackPanel { Orientation = Orientation.Horizontal };
            toolbar.Children.Add(Ui.Button("Назад", () => Run(() => OpenCatalog(session))));
            if (session.CanEdit)
                toolbar.Children.Add(Ui.Button("Добавить заказ", () => EditOrder(null), true));
            toolbar.Children.Add(Ui.Button("Выйти", OpenLogin));
            var count = Ui.Text("Заказов: " + orders.Count, 14, Ui.Accent, true);
            count.VerticalAlignment = VerticalAlignment.Center;
            count.Margin = new Thickness(12, 0, 0, 0);
            toolbar.Children.Add(count);
            var controlPanel = Ui.Panel(toolbar, Ui.Pale, new Thickness(22, 12, 22, 12));
            DockPanel.SetDock(controlPanel, Dock.Top);
            frame.Children.Add(controlPanel);
            var cards = new StackPanel { Margin = new Thickness(20, 10, 20, 14) };
            foreach (Order order in orders)
                cards.Children.Add(OrderCard(order));
            if (orders.Count == 0)
                cards.Children.Add(Ui.Text("Заказов пока нет."));
            frame.Children.Add(new ScrollViewer { Content = cards, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            Content = frame;
        }

        private FrameworkElement OrderCard(Order order)
        {
            var grid = new Grid();
            AddColumn(grid, new GridLength(1, GridUnitType.Star));
            AddColumn(grid, new GridLength(150));
            var detail = new StackPanel();
            detail.Children.Add(Ui.Text("Артикул заказа №" + order.Id + ": " + order.Articles, 16, Ui.Accent, true));
            detail.Children.Add(Ui.Text("Статус заказа: " + order.Status));
            detail.Children.Add(Ui.Text("Адрес пункта выдачи: " + order.Pickup));
            detail.Children.Add(Ui.Text("Дата заказа: " + DisplayDate(order.Ordered)));
            Place(grid, 0, Cell(detail, Brushes.White));
            var delivery = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var label = Ui.Text("Дата доставки", 14, Ui.Accent);
            label.TextAlignment = TextAlignment.Center;
            delivery.Children.Add(label);
            var date = Ui.Text(DisplayDate(order.Delivery), 17, Ui.Accent, true);
            date.TextAlignment = TextAlignment.Center;
            delivery.Children.Add(date);
            Place(grid, 1, Cell(delivery, Ui.Pale));
            return Card(grid, session.CanEdit ? (Action)(() => EditOrder(order)) : null, () =>
            {
                if (Ui.Confirm(this, "Удалить заказ №" + order.Id + "? Это действие нельзя отменить."))
                    Run(() =>
                    {
                        store.DeleteOrder(session, order.Id);
                        OpenOrders();
                    }, "Не удалось удалить заказ. Обновите список и повторите действие.");
            });
        }

        internal static string DisplayDate(string text)
        {
            DateTime date;
            return Store.ReadDate(text, out date) ? date.ToString("dd.MM.yyyy", Catalog.Russian) : "Не указана";
        }

        private void EditOrder(Order order)
        {
            OpenEditor(() => new OrderEditor(store, photos, session, order), OpenOrders);
        }
    }
}
