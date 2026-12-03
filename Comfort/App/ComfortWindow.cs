using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Comfort
{
    internal sealed class ComfortWindow : Window
    {
        private static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(0x35, 0x5C, 0xBD));
        private static readonly Brush PaleBlue = new SolidColorBrush(Color.FromRgb(0xD2, 0xDF, 0xFF));
        private static readonly Brush Ink = new SolidColorBrush(Color.FromRgb(0x1B, 0x2A, 0x49));
        private static readonly Brush Muted = new SolidColorBrush(Color.FromRgb(0x49, 0x5A, 0x74));
        private readonly ProductStore store;
        private readonly BitmapImage logo;

        public ComfortWindow(ProductStore store, string assetsDirectory)
        {
            this.store = store;
            logo = BitmapOf(Path.Combine(assetsDirectory, "comfort.png"));
            Icon = BitmapOf(Path.Combine(assetsDirectory, "comfort.ico"));
            FontFamily = new FontFamily("Candara");
            FontSize = 16;
            Foreground = Ink;
            Background = Brushes.White;
            Width = 1020;
            Height = 740;
            MinWidth = 760;
            MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowCatalog(null, null);
        }

        private void ShowCatalog(long? selectedId, string status)
        {
            var catalog = store.Products();
            StackPanel body = Page("Каталог продукции", "01 / ПРОДУКЦИЯ", null);
            var tools = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 14) };
            var add = ActionButton("Добавить продукцию", () => Navigate(() => ShowEditor(null)), true);
            DockPanel.SetDock(add, Dock.Right);
            tools.Children.Add(add);
            var material = ActionButton("Расчёт сырья", () => Navigate(ShowCalculator));
            material.Margin = new Thickness(0, 0, 8, 0);
            DockPanel.SetDock(material, Dock.Right);
            tools.Children.Add(material);
            var count = Text("Позиций в каталоге: " + catalog.Count, 17, false, Muted);
            count.VerticalAlignment = VerticalAlignment.Center;
            tools.Children.Add(count);
            body.Children.Add(tools);

            if (status != null)
            {
                var info = Text(status, 16, true, Blue);
                info.Margin = new Thickness(0, 0, 0, 12);
                body.Children.Add(info);
            }
            foreach (Product product in catalog)
            {
                Button edit;
                body.Children.Add(ProductCard(product, product.Id == selectedId, out edit));
                if (product.Id == selectedId)
                    edit.Loaded += (sender, args) => edit.BringIntoView();
            }
        }

        private Border ProductCard(Product product, bool selected, out Button edit)
        {
            var card = Columns();
            card.Margin = new Thickness(0);
            var details = new StackPanel();
            details.Children.Add(Text(product.TypeName + " | " + product.Name, 21, true));
            details.Children.Add(Text("Артикул: " + product.Article, 16, false, Muted));
            details.Children.Add(Text("Минимальная стоимость для партнёра: " +
                (product.PriceCents / 100m).ToString("N2") + " ₽", 16));
            details.Children.Add(Text("Основной материал: " + product.MaterialName, 16, false, Muted));
            edit = ActionButton(details, () => Navigate(() => ShowEditor(product.Id)));
            edit.Background = selected ? PaleBlue : Brushes.White;
            edit.BorderThickness = new Thickness(0);
            edit.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            edit.Padding = new Thickness(18, 14, 10, 14);
            edit.ToolTip = "Редактировать продукцию";
            AutomationProperties.SetName(edit, "Редактировать: " + product.Name);
            card.Children.Add(edit);

            var time = new StackPanel { Margin = new Thickness(10, 12, 16, 12), MinWidth = 174 };
            time.Children.Add(Text("Время изготовления", 15, false, Muted));
            time.Children.Add(Text(product.TotalMinutes + " мин", 23, true, Blue));
            var route = ActionButton("Цехи", () => Navigate(() => ShowWorkshops(product.Id)));
            route.Margin = new Thickness(0, 6, 0, 0);
            route.HorizontalAlignment = HorizontalAlignment.Left;
            AutomationProperties.SetName(route, "Цехи: " + product.Name);
            time.Children.Add(route);
            Grid.SetColumn(time, 1);
            card.Children.Add(time);
            return Panel(card, selected ? PaleBlue : Brushes.White);
        }

        private void ShowWorkshops(long id)
        {
            Product product = SelectedProduct(id);
            var route = store.Route(id);
            StackPanel body = Page("Цехи производства", "02 / ПРОИЗВОДСТВО", () => ShowCatalog(id, null));
            body.Children.Add(Introduction(product.Name));
            if (route.Count == 0)
            {
                body.Children.Add(Text("Для этого продукта цехи ещё не назначены.", 17));
                return;
            }

            body.Children.Add(WorkshopLine("Название цеха", "Сотрудников", "Время, мин", true));
            foreach (WorkshopStep step in route)
                body.Children.Add(WorkshopLine(step.Name, step.Workers.ToString(), step.Minutes.ToString(), false));
            body.Children.Add(Introduction("Общее время изготовления: " + product.TotalMinutes + " мин"));
        }

        private static Border WorkshopLine(string name, string workers, string minutes, bool heading)
        {
            Grid line = Columns(new GridLength(122), new GridLength(114));
            line.Margin = new Thickness(14, 9, 14, 9);
            line.Children.Add(Text(name, 17, heading));
            var count = Text(workers, 17, heading);
            count.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(count, 1);
            line.Children.Add(count);
            var time = Text(minutes, 17, heading);
            time.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(time, 2);
            line.Children.Add(time);
            return Panel(line, heading ? PaleBlue : Brushes.White);
        }

        private void ShowEditor(long? id)
        {
            Product product = id.HasValue ? SelectedProduct(id.Value) : null;
            List<Lookup> types = store.ProductTypes();
            List<Lookup> materials = store.Materials();
            StackPanel body = Page(product == null ? "Добавление продукции" : "Редактирование продукции",
                "03 / КАРТОЧКА ПРОДУКЦИИ", () => ShowCatalog(id, null));
            body.Children.Add(Introduction("Заполните все поля. Стоимость указывается в рублях."));
            StackPanel fields = Form(body);
            var article = Field(fields, "Артикул", new TextBox { Text = product == null ? "" : product.Article });
            var type = Field(fields, "Тип продукции", LookupBox(types, product == null ? (int?)null : product.TypeId));
            var name = Field(fields, "Наименование продукции", new TextBox { Text = product == null ? "" : product.Name });
            var price = Field(fields, "Минимальная стоимость для партнёра",
                new TextBox { Text = product == null ? "" : (product.PriceCents / 100m).ToString("F2") });
            var material = Field(fields, "Основной материал",
                LookupBox(materials, product == null ? (int?)null : product.MaterialId));
            var save = ActionButton("Сохранить", null, true);
            save.HorizontalAlignment = HorizontalAlignment.Left;
            save.IsDefault = true;
            save.Click += (sender, args) =>
            {
                long cents;
                if (String.IsNullOrWhiteSpace(article.Text))
                    InvalidField(article, "Введите артикул.");
                else if (type.SelectedItem == null)
                    InvalidField(type, "Выберите тип продукции из списка.");
                else if (String.IsNullOrWhiteSpace(name.Text))
                    InvalidField(name, "Введите наименование продукции.");
                else if (!PriceInput.TryRead(price.Text, out cents))
                    InvalidField(price, "Введите неотрицательную стоимость с не более чем двумя знаками после запятой, например 1250,50.");
                else if (material.SelectedItem == null)
                    InvalidField(material, "Выберите основной материал из списка.");
                else
                    SaveProduct(id, article.Text, (int)type.SelectedValue, name.Text, cents,
                        (int)material.SelectedValue, save);
            };
            fields.Children.Add(save);
        }

        private void SaveProduct(long? id, string article, int typeId, string name, long cents, int materialId, Button save)
        {
            long key;
            try
            {
                key = store.Save(id, article, typeId, name, cents, materialId);
            }
            catch (SqliteException error)
            {
                ReportDatabaseError(error, "Не удалось сохранить продукцию. Данные формы не удалены.");
                return;
            }
            catch (ArgumentException error)
            {
                ValidationError(error.Message);
                return;
            }
            catch (InvalidOperationException error)
            {
                ValidationError(error.Message);
                return;
            }

            save.IsEnabled = false;
            Navigate(() => ShowCatalog(key, "Изменения сохранены."),
                "Продукция сохранена, но каталог не обновился. Нажмите «Назад», чтобы повторить загрузку.");
        }

        private void ShowCalculator()
        {
            var calculator = store.CreateCalculator();
            List<Lookup> types = store.ProductTypes();
            List<Lookup> materials = store.Materials();
            StackPanel body = Page("Расчёт сырья", "04 / МАТЕРИАЛЫ", () => ShowCatalog(null, null));
            body.Children.Add(Introduction("Введите количество изделий и два положительных размера в согласованных единицах."));
            StackPanel fields = Form(body);
            var type = Field(fields, "Тип продукции", LookupBox(types, null));
            var material = Field(fields, "Тип материала", LookupBox(materials, null));
            var quantity = Field(fields, "Количество изделий", new TextBox());
            var length = Field(fields, "Длина", new TextBox());
            var width = Field(fields, "Ширина", new TextBox());
            var result = Introduction("");
            var calculate = ActionButton("Рассчитать", () =>
            {
                result.Text = "";
                int units;
                decimal first;
                decimal second;
                if (type.SelectedItem == null || material.SelectedItem == null)
                    ValidationError("Выберите тип продукции и тип материала.");
                else if (!int.TryParse(quantity.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out units) || units <= 0)
                    InvalidField(quantity, "Введите целое положительное количество изделий.");
                else if (!TryDimension(length.Text, out first))
                    InvalidField(length, "Введите положительную длину.");
                else if (!TryDimension(width.Text, out second))
                    InvalidField(width, "Введите положительную ширину.");
                else
                {
                    int amount = calculator.Calculate((int)type.SelectedValue, (int)material.SelectedValue, units, first, second);
                    if (amount < 0)
                        ValidationError("Не удалось рассчитать количество сырья. Проверьте значения и уменьшите размеры или количество.");
                    else
                        result.Text = "Необходимое количество сырья: " + amount;
                }
            }, true);
            calculate.HorizontalAlignment = HorizontalAlignment.Left;
            calculate.IsDefault = true;
            fields.Children.Add(calculate);
            fields.Children.Add(result);
        }

        private static bool TryDimension(string text, out decimal number)
        {
            return decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out number) && number > 0;
        }

        private Product SelectedProduct(long id)
        {
            Product product = store.Product(id);
            if (product == null)
                throw new InvalidOperationException("Продукт не найден. Обновите список продукции.");
            return product;
        }

        private void Navigate(Action show, string errorMessage = "Не удалось загрузить данные.")
        {
            try
            {
                show();
            }
            catch (SqliteException error)
            {
                ReportDatabaseError(error, errorMessage);
            }
            catch (InvalidOperationException error)
            {
                ValidationError(error.Message);
            }
        }

        private void ReportDatabaseError(SqliteException error, string context)
        {
            string advice = (error.ResultCode & 0xFF) == 5
                ? "База занята. Закройте другое окно или программу, которая использует файл, и повторите действие."
                : "Проверьте доступ к файлу базы данных или обратитесь к администратору.";
            MessageBox.Show(this, context + "\n\n" + advice + " (SQLite: " + error.ResultCode + ")",
                "Ошибка базы данных", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        private void InvalidField(Control field, string message)
        {
            ValidationError(message);
            field.Focus();
        }

        private void ValidationError(string message)
        {
            MessageBox.Show(this, message, "Проверьте данные", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private StackPanel Page(string title, string section, Action back)
        {
            Title = title + " — Комфорт";
            var layout = new DockPanel();
            var header = Columns();
            header.Background = PaleBlue;
            var heading = new StackPanel { Margin = new Thickness(28, 17, 12, 17) };
            heading.Children.Add(Text(section, 14, true, Blue));
            heading.Children.Add(Text(title, 34, true));
            header.Children.Add(heading);
            var mark = new Image
            {
                Source = logo,
                Width = 132,
                Height = 68,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 12, 28, 12)
            };
            AutomationProperties.SetName(mark, "Логотип компании Комфорт");
            Grid.SetColumn(mark, 1);
            header.Children.Add(mark);
            DockPanel.SetDock(header, Dock.Top);
            layout.Children.Add(header);

            if (back != null)
            {
                var footer = new Border { Background = PaleBlue, Padding = new Thickness(28, 10, 28, 10) };
                var button = ActionButton("← Назад", () => Navigate(back));
                button.HorizontalAlignment = HorizontalAlignment.Left;
                footer.Child = button;
                DockPanel.SetDock(footer, Dock.Bottom);
                layout.Children.Add(footer);
            }

            var body = new StackPanel { Margin = new Thickness(28, 18, 28, 20) };
            layout.Children.Add(new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = body
            });
            Content = layout;
            return body;
        }

        private static BitmapImage BitmapOf(string path)
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(path, UriKind.Absolute);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.EndInit();
            image.Freeze();
            return image;
        }

        private static Grid Columns(params GridLength[] extraWidths)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            if (extraWidths.Length == 0)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foreach (GridLength width in extraWidths)
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            return grid;
        }

        private static Border Panel(UIElement child, Brush background)
        {
            return new Border
            {
                Child = child,
                Background = background,
                BorderBrush = PaleBlue,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, 0, 0, 8)
            };
        }

        private static TextBlock Introduction(string label)
        {
            var text = Text(label, 19, true);
            text.Margin = new Thickness(0, 0, 0, 14);
            return text;
        }

        private static TextBlock Text(string label, double size, bool bold = false, Brush color = null)
        {
            return new TextBlock
            {
                Text = label,
                FontSize = size,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                Foreground = color ?? Ink,
                TextWrapping = TextWrapping.Wrap
            };
        }

        private static Button ActionButton(object label, Action action, bool primary = false)
        {
            var button = new Button
            {
                Content = label,
                Background = primary ? Blue : Brushes.White,
                Foreground = primary ? Brushes.White : Blue,
                BorderBrush = primary ? Blue : PaleBlue,
                Padding = new Thickness(12, 5, 12, 5),
                MinHeight = 34
            };
            if (action != null)
                button.Click += (sender, args) => action();
            return button;
        }

        private static StackPanel Form(Panel parent)
        {
            var fields = new StackPanel { MaxWidth = 520, HorizontalAlignment = HorizontalAlignment.Stretch };
            parent.Children.Add(fields);
            return fields;
        }

        private static T Field<T>(Panel parent, string caption, T control) where T : Control
        {
            var label = new Label
            {
                Content = caption,
                Target = control,
                Foreground = Ink,
                Padding = new Thickness(0, 0, 0, 3)
            };
            AutomationProperties.SetLabeledBy(control, label);
            control.MinHeight = 34;
            control.Padding = new Thickness(7, 4, 7, 4);
            control.Margin = new Thickness(0, 0, 0, 10);
            parent.Children.Add(label);
            parent.Children.Add(control);
            return control;
        }

        private static ComboBox LookupBox(IEnumerable<Lookup> lookups, int? id)
        {
            return new ComboBox
            {
                ItemsSource = lookups,
                DisplayMemberPath = "Name",
                SelectedValuePath = "Id",
                SelectedValue = id
            };
        }
    }
}
