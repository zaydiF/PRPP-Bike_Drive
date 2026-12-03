using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace BikeDrive
{
    internal static partial class Smoke
    {
        [STAThread]
        public static int Main(string[] args)
        {
            try
            {
                Run(args[0], args[1]);
                RunViews(args[0], args[1], args.Length > 2 ? args[2] : null);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void Reject<T>(Action action) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                return;
            }
            throw new InvalidOperationException("Expected rejection: " + typeof(T).Name);
        }

        private static void Run(string release, string scratch)
        {
            string database = Path.Combine(scratch, "exercise.sqlite3");
            using (var store = new Store(database, release))
            {
                string password = Guid.NewGuid().ToString("N");
                byte[] salt = Guid.NewGuid().ToByteArray();
                using (var db = new Database(database))
                {
                    foreach (Role role in new[] { Role.Client, Role.Manager, Role.Admin })
                    {
                        db.Execute(
                            "INSERT INTO users VALUES(NULL, ?, ?, ?, ?, ?)",
                            (int)role, "Smoke " + role, "smoke-" + role,
                            Convert.ToBase64String(salt),
                            Convert.ToBase64String(Store.HashPassword(password, salt)));
                        Check(store.Login("smoke-" + role, password).Role == role, "Role login");
                    }
                }
                Check(store.Login("smoke-Admin", password + "!") == null, "Invalid password");
                Check(store.Login("unknown", password) == null, "Unknown login");
                Session admin = store.Login("smoke-Admin", password);
                Session manager = store.Login("smoke-Manager", password);
                Session client = store.Login("smoke-Client", password);
                Check(client.FilterAllowed == false && Session.Guest.FilterAllowed == false,
                    "Guest and client have no filter permission");
                Check(store.Products().Count == 10 && store.Orders(manager).Count == 10,
                    "Seed products and orders");
                Reject<UnauthorizedAccessException>(() => store.Orders(client));
                Reject<UnauthorizedAccessException>(() => store.Orders(Session.Guest));
                Reject<UnauthorizedAccessException>(() => store.DeleteOrder(manager, 1));
                Reject<UnauthorizedAccessException>(() => store.DeleteProduct(manager, 1));
                Reject<SqliteFailure>(() => store.DeleteProduct(admin, 1));

                var sample = new[] {
                    new Product { Id = 1, Name = "Велосипед", Supplier = "ВелоСтрана", Discount = 1199, Stock = 6, Price = 12 },
                    new Product { Id = 2, Name = "Велосипед", Supplier = "ВелоСтрана", Discount = 1200, Stock = 14, Price = 15 },
                    new Product { Id = 3, Name = "Велосипед", Supplier = "ВелоСтрана", Discount = 1899, Stock = 9, Price = 183 },
                    new Product { Id = 4, Name = "Велосипед", Description = "ВелоСтрана", Discount = 1900, Stock = 8, Price = 100 },
                    new Product { Id = 5, Name = "Самокат", Supplier = "ВелоСтрана", Discount = 3100, Stock = 0, Price = 20 }
                };
                Func<string, int, int, int[]> ids = (query, range, sort) =>
                    Catalog.Select(sample, query, range, sort).Select(p => p.Id).ToArray();
                Check(ids("ВЕЛОСИПЕД велострана", 0, 2).SequenceEqual(new[] { 2, 3, 4, 1 }),
                    "Cross-field Cyrillic AND search and stock descending");
                Check(ids("вело", 1, 3).SequenceEqual(new[] { 1 }), "Discount up to 11.99");
                Check(ids("вело", 2, 2).SequenceEqual(new[] { 2, 3 }), "12 to 18.99, same sort");
                Check(ids("вело", 3, 2).SequenceEqual(new[] { 4, 5 }), "19+ and stock descending");
                Check(ids("", 0, 1).SequenceEqual(new[] { 5, 1, 4, 3, 2 }), "Stock ascending");
                Check(ids("", 0, 3).SequenceEqual(new[] { 1, 2, 5, 4, 3 }), "Price ascending");
                Check(ids("", 0, 4).SequenceEqual(new[] { 3, 4, 5, 2, 1 }), "Price descending");
                Check(ids("", 0, 5).SequenceEqual(new[] { 1, 2, 3, 4, 5 }), "Discount ascending");
                Check(ids("", 0, 6).SequenceEqual(new[] { 5, 4, 3, 2, 1 }), "Discount descending");
                Check(Catalog.MinorUnits("0,01", "Price", 100) == 1, "Decimal comma accepted");
                Reject<ArgumentException>(() => Catalog.MinorUnits("0.001", "Price", 100));
                Reject<ArgumentException>(() => Catalog.MinorUnits("-1", "Price", 100));

                Product product = store.Products()[0];
                product.Id = 0;
                product.Article = "SMOKE-PRODUCT";
                product.Photo = null;
                Reject<UnauthorizedAccessException>(() => store.SaveProduct(manager, product));
                int productId = store.SaveProduct(admin, product);
                Check(productId == 11, "Product ID max+1");
                product.Id = productId;
                product.Stock = 0;
                store.SaveProduct(admin, product);
                Check(store.Products().Single(p => p.Id == productId).Stock == 0, "Product update");

                Order order = store.Orders(admin).First();
                order.Id = 0;
                order.Ordered = "2026-01-01";
                order.Delivery = "2026-01-02";
                order.Items = new List<OrderItem> { new OrderItem { ProductId = productId, Quantity = 2 } };
                Reject<UnauthorizedAccessException>(() => store.SaveOrder(manager, order));
                order.Id = store.SaveOrder(admin, order);
                Reject<SqliteFailure>(() => store.DeleteProduct(admin, productId));
                order.Items[0].Quantity = 3;
                store.SaveOrder(admin, order);
                order.Items[0].ProductId = 999999;
                Reject<SqliteFailure>(() => store.SaveOrder(admin, order));
                using (var reopened = new Store(database, release))
                {
                    OrderItem persisted = reopened.Orders(manager).Single(o => o.Id == order.Id).Items[0];
                    Check(persisted.Quantity == 3 && persisted.ProductId == productId,
                        "Order relation persists; failed update rolled back");
                    reopened.DeleteOrder(admin, order.Id);
                    reopened.DeleteProduct(admin, productId);
                    Check(reopened.Orders(admin).Count == 10 && reopened.Products().Count == 10,
                        "Delete order and then unreferenced product");
                }
                Console.WriteLine("BikeDrive domain smoke passed.");
            }
        }
    }
}
