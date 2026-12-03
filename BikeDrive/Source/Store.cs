using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace BikeDrive
{
    internal sealed class Store : IDisposable
    {
        private readonly Database db;
        public const int HashIterations = 210000;

        public Store(string file, string release)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            db = new Database(file);
            try
            {
                db.Transaction(() =>
                {
                    int version = Number(db.Query("PRAGMA user_version;").Single()[0]);
                    if (version == 0)
                    {
                        db.Script(File.ReadAllText(Path.Combine(release, "Data", "schema.sql")));
                        db.Script(File.ReadAllText(Path.Combine(release, "Data", "seed.sql")));
                        db.Script("PRAGMA user_version = 1;");
                    }
                    else if (version != 1)
                        throw new InvalidDataException("Версия базы данных не поддерживается.");
                    return version;
                });
            }
            catch
            {
                db.Dispose();
                throw;
            }
        }

        private static int Number(string value)
        {
            return int.Parse(value, CultureInfo.InvariantCulture);
        }

        public static byte[] HashPassword(string password, byte[] salt)
        {
            using (var derive = new Rfc2898DeriveBytes(password, salt, HashIterations, HashAlgorithmName.SHA256))
                return derive.GetBytes(32);
        }

        public Session Login(string login, string password)
        {
            var row = db.Query("SELECT role_id, display_name, salt, password_hash FROM users WHERE login = ?",
                login.Trim()).SingleOrDefault();
            byte[] salt = row == null ? new byte[16] : Convert.FromBase64String(row[2]);
            byte[] actual = HashPassword(password, salt);
            if (row == null)
                return null;
            byte[] expected = Convert.FromBase64String(row[3]);
            if (expected.Length != actual.Length)
                return null;
            int difference = 0;
            for (int i = 0; i < actual.Length; i++)
                difference |= actual[i] ^ expected[i];
            return difference == 0 ? new Session((Role)Number(row[0]), row[1]) : null;
        }

        public List<Lookup> Categories()
        {
            return Lookups("SELECT id, name FROM categories ORDER BY id");
        }

        public List<Lookup> Suppliers()
        {
            return Lookups("SELECT id, name FROM suppliers ORDER BY id");
        }

        public List<Lookup> Statuses()
        {
            return Lookups("SELECT id, name FROM order_statuses ORDER BY id");
        }

        public List<Lookup> PickupPoints()
        {
            return Lookups("SELECT id, address FROM pickup_points ORDER BY id");
        }

        public List<Lookup> Customers()
        {
            return Lookups("SELECT id, display_name FROM users WHERE role_id = 1 ORDER BY display_name");
        }

        private List<Lookup> Lookups(string trustedQuery)
        {
            return db.Query(trustedQuery).Select(r => new Lookup { Id = Number(r[0]), Name = r[1] }).ToList();
        }

        public List<Product> Products()
        {
            return db.Query(@"SELECT p.id, p.article, p.name, p.category_id, c.name,
                     p.description, m.name, p.supplier_id, s.name, p.price_cents,
                     u.name, p.stock, p.discount_bp, p.photo_path
                FROM products p
                JOIN categories c ON c.id = p.category_id
                JOIN manufacturers m ON m.id = p.manufacturer_id
                JOIN suppliers s ON s.id = p.supplier_id
                JOIN units u ON u.id = p.unit_id
                ORDER BY p.id").Select(r => new Product
                {
                    Id = Number(r[0]),
                    Article = r[1],
                    Name = r[2],
                    CategoryId = Number(r[3]),
                    Category = r[4],
                    Description = r[5],
                    Maker = r[6],
                    SupplierId = Number(r[7]),
                    Supplier = r[8],
                    Price = long.Parse(r[9], CultureInfo.InvariantCulture),
                    Unit = r[10],
                    Stock = Number(r[11]),
                    Discount = Number(r[12]),
                    Photo = r[13]
                }).ToList();
        }

        private static void RequireAdmin(Session session)
        {
            if (session == null || !session.CanEdit)
                throw new UnauthorizedAccessException("Изменять записи может только администратор.");
        }

        private int FindOrAdd(bool manufacturer, string value)
        {
            string table = manufacturer ? "manufacturers" : "units";
            db.Execute("INSERT OR IGNORE INTO " + table + "(name) VALUES (?)", value);
            return Number(db.Query("SELECT id FROM " + table + " WHERE name = ?", value).Single()[0]);
        }

        private static void RequireChanged(int changed)
        {
            if (changed == 0)
                throw new InvalidOperationException("Запись больше не существует. Обновите список.");
        }

        public int SaveProduct(Session session, Product p)
        {
            RequireAdmin(session);
            string article = Catalog.Required(p.Article, "Артикул");
            string name = Catalog.Required(p.Name, "Наименование");
            string maker = Catalog.Required(p.Maker, "Производитель");
            string unit = Catalog.Required(p.Unit, "Единица измерения");
            if (p.CategoryId <= 0 || p.SupplierId <= 0)
                throw new ArgumentException("Выберите категорию и поставщика.");
            if (p.Price < 0 || p.Price > Catalog.MaxPrice || p.Stock < 0 || p.Discount < 0 || p.Discount > 10000)
                throw new ArgumentException("Проверьте цену, остаток и скидку (от 0 до 100%).");
            return db.Transaction(() =>
            {
                int id = p.Id == 0 ? NextId(false) : p.Id;
                object[] values = { article, name, p.CategoryId, p.Description ?? "", FindOrAdd(true, maker),
                    p.SupplierId, p.Price, FindOrAdd(false, unit), p.Stock, p.Discount, p.Photo, id };
                if (p.Id == 0)
                    db.Execute(@"INSERT INTO products
                        (article, name, category_id, description, manufacturer_id, supplier_id,
                         price_cents, unit_id, stock, discount_bp, photo_path, id)
                        VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)", values);
                else
                    RequireChanged(db.Execute(@"UPDATE products SET article = ?, name = ?, category_id = ?,
                        description = ?, manufacturer_id = ?, supplier_id = ?, price_cents = ?, unit_id = ?,
                        stock = ?, discount_bp = ?, photo_path = ? WHERE id = ?", values));
                return id;
            });
        }

        private int NextId(bool order)
        {
            return Number(db.Query(order
                ? "SELECT COALESCE(MAX(id), 0) + 1 FROM orders"
                : "SELECT COALESCE(MAX(id), 0) + 1 FROM products").Single()[0]);
        }

        public void DeleteProduct(Session session, int id)
        {
            RequireAdmin(session);
            RequireChanged(db.Execute("DELETE FROM products WHERE id = ?", id));
        }

        public bool PhotoInUse(string photo)
        {
            return db.Query("SELECT id FROM products WHERE photo_path = ? LIMIT 1", photo).Count != 0;
        }

        public List<Order> Orders(Session session)
        {
            if (session == null || !session.FilterAllowed)
                throw new UnauthorizedAccessException("Просмотр заказов недоступен.");
            var items = db.Query(@"SELECT i.order_id, i.product_id, p.article, i.quantity
                    FROM order_items i JOIN products p ON p.id = i.product_id ORDER BY i.product_id")
                .ToLookup(r => Number(r[0]), r => new OrderItem
                {
                    ProductId = Number(r[1]),
                    Article = r[2],
                    Quantity = Number(r[3])
                });
            return db.Query(@"SELECT o.id, o.status_id, s.name, o.pickup_point_id, p.address,
                        o.customer_id, o.pickup_code, o.ordered_on, o.delivery_on
                    FROM orders o JOIN order_statuses s ON s.id = o.status_id
                    JOIN pickup_points p ON p.id = o.pickup_point_id ORDER BY o.id").Select(r => new Order
                    {
                        Id = Number(r[0]),
                        StatusId = Number(r[1]),
                        Status = r[2],
                        PickupId = Number(r[3]),
                        Pickup = r[4],
                        CustomerId = Number(r[5]),
                        Code = r[6],
                        Ordered = r[7],
                        Delivery = r[8],
                        Items = items[Number(r[0])].ToList()
                    }).ToList();
        }

        public int SaveOrder(Session session, Order order)
        {
            RequireAdmin(session);
            DateTime ordered;
            DateTime delivered;
            if (!ReadDate(order.Ordered, out ordered) || !ReadDate(order.Delivery, out delivered) ||
                delivered < ordered)
                throw new ArgumentException("Укажите корректные даты: дата выдачи не раньше даты заказа.");
            if (order.StatusId <= 0 || order.PickupId <= 0 || order.CustomerId <= 0)
                throw new ArgumentException("Выберите статус, пункт выдачи и клиента.");
            string code = Catalog.Required(order.Code, "Код получения");
            if (order.Items.Count == 0 || order.Items.Any(i => i.ProductId <= 0 || i.Quantity <= 0) ||
                order.Items.Select(i => i.ProductId).Distinct().Count() != order.Items.Count)
                throw new ArgumentException("Добавьте хотя бы один товар, без повторов и с положительным количеством.");
            return db.Transaction(() =>
            {
                if (db.Query("SELECT id FROM users WHERE id = ? AND role_id = 1", order.CustomerId).Count == 0)
                    throw new ArgumentException("Выберите клиента из списка.");
                int id = order.Id == 0 ? NextId(true) : order.Id;
                object[] values = { order.StatusId, order.PickupId, order.CustomerId, code,
                    order.Ordered, order.Delivery, id };
                if (order.Id == 0)
                    db.Execute(@"INSERT INTO orders
                        (status_id, pickup_point_id, customer_id, pickup_code, ordered_on, delivery_on, id)
                        VALUES (?, ?, ?, ?, ?, ?, ?)", values);
                else
                {
                    RequireChanged(db.Execute(@"UPDATE orders SET status_id = ?, pickup_point_id = ?,
                        customer_id = ?, pickup_code = ?, ordered_on = ?, delivery_on = ? WHERE id = ?", values));
                    db.Execute("DELETE FROM order_items WHERE order_id = ?", id);
                }
                foreach (OrderItem item in order.Items)
                    db.Execute("INSERT INTO order_items VALUES (?, ?, ?)", id, item.ProductId, item.Quantity);
                return id;
            });
        }

        public static bool ReadDate(string text, out DateTime date)
        {
            return DateTime.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        public void DeleteOrder(Session session, int id)
        {
            RequireAdmin(session);
            RequireChanged(db.Execute("DELETE FROM orders WHERE id = ?", id));
        }

        public void Dispose()
        {
            db.Dispose();
        }
    }
}
