using System;
using System.IO;
using System.Linq;
using Comfort.Calculator;

namespace Comfort
{
    internal static class Smoke
    {
        private static void Check(bool condition, string description)
        {
            if (!condition)
                throw new Exception("FAIL: " + description);
            Console.WriteLine("PASS: " + description);
        }

        private static void Reject<T>(Action action, string description) where T : Exception
        {
            try
            {
                action();
            }
            catch (T)
            {
                Check(true, description);
                return;
            }
            Check(false, description);
        }

        public static int Main(string[] args)
        {
            string directory = args[0];
            string database = Path.Combine(directory, "smoke.sqlite3");
            string scripts = args[1];
            try
            {
                Run(database, scripts);
                return 0;
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                return 1;
            }
        }

        private static void Run(string database, string scripts)
        {
            long cents;
            Check(PriceInput.TryRead("12,34", out cents) && cents == 1234 &&
                PriceInput.TryRead("0.01", out cents) && cents == 1 &&
                PriceInput.TryRead("0", out cents) && cents == 0, "price accepts rubles with two decimal digits");
            Check(!PriceInput.TryRead("12,345", out cents) && !PriceInput.TryRead("-1", out cents) &&
                !PriceInput.TryRead("1000000000000000000", out cents) &&
                !PriceInput.TryRead("1e2", out cents), "price rejects precision, sign, and range errors");
            const string article = "1549922";
            long addedId;
            using (var store = new ProductStore(database, scripts))
            {
                var catalog = store.Products();
                Check(catalog.Count == 20, "20 imported products");
                Check(store.ProductTypes().Count == 6 && store.Materials().Count == 4,
                    "6 product types and 4 materials");
                Check(catalog.Sum(product => store.Route(product.Id).Count) == 130,
                    "130 linked product-workshop assignments");
                var first = catalog.Single(product => product.Article == article);
                var route = store.Route(first.Id);
                Check(first.TotalMinutes == 420 && route.Count == 8 && route.Sum(step => step.Minutes) == 420,
                    "article 1549922: eight workshops, 420 minutes");
                Check(route.Any(step => step.Name == "Раскроя" && step.Workers == 5 && step.Minutes == 60),
                    "route joins actual workshop name and workers");
                Check(first.PriceCents == 16050700 && first.TypeId == 1 && first.MaterialId == 1,
                    "starting catalog includes actual price and lookup IDs");
                var calculator = store.CreateCalculator();
                Check(calculator.Calculate(1, 1, 2, 2m, 3m) == 43, "calculator applies loss and rounds up");
                Check(calculator.Calculate(1, 4, 1, 0.0000000000000000000000000001m, 1m) == 1,
                    "positive tiny quantity rounds up to one");
                Check(calculator.Calculate(1, 1, 1, decimal.MaxValue, 1m) == -1, "calculator rejects overflow");
                Check(calculator.Calculate(1, 1, 2, -1m, 3m) == -1 &&
                    calculator.Calculate(1, 1, 0, 1m, 1m) == -1 &&
                    calculator.Calculate(99, 1, 1, 1m, 1m) == -1 &&
                    calculator.Calculate(1, 99, 1, 1m, 1m) == -1, "calculator rejects invalid inputs and IDs");
                Reject<ArgumentException>(() => store.Save(null, "", 1, "Test", 100, 1), "blank article rejected");
                Reject<ArgumentException>(() => store.Save(null, article, 1, "Test", -1, 1), "negative price rejected");
                Reject<SqliteException>(() => store.Save(null, article, 99, "Test", 100, 1), "foreign key enforced");
                addedId = store.Save(null, article, 1, "Created 'Лонг'", 1234, 1);
                Check(store.Products().Count(product => product.Article == article) == 2,
                    "duplicate articles allowed");
                Check(store.Product(addedId).TotalMinutes == 0 && store.Route(addedId).Count == 0,
                    "new product has empty route and zero minutes");
            }

            using (var store = new ProductStore(database, scripts))
            {
                var created = store.Product(addedId);
                Check(created.Name == "Created 'Лонг'" && created.PriceCents == 1234, "insert persists on reopen");
                store.Save(addedId, article, 6, "Edited name", 0, 4);
                Check(store.Product(addedId).Name == "Edited name", "edit available immediately");
            }

            using (var store = new ProductStore(database, scripts))
            {
                var edited = store.Product(addedId);
                Check(edited.Name == "Edited name" && edited.PriceCents == 0 &&
                    edited.TypeId == 6 && edited.MaterialId == 4, "edit persists with new lookup IDs");
                Check(store.Products().Count == 21, "repeat launch does not reseed");
            }

            using (var databaseCheck = new SqliteDatabase(database))
            {
                Check(databaseCheck.Query("SELECT COUNT(*) FROM workshop", row => row.Integer(0)).Single() == 12,
                    "12 workshops imported");
                Check(databaseCheck.Query("PRAGMA foreign_key_check", row => row.Text(0)).Count == 0,
                    "no foreign key violations");
                Check(databaseCheck.Query("PRAGMA integrity_check", row => row.Text(0)).Single() == "ok",
                    "database integrity");
                Reject<SqliteException>(() => databaseCheck.Execute(
                    "UPDATE product SET partner_price_cents = 1.5 WHERE product_id = 1;"),
                    "fractional cents rejected by schema");
                Reject<SqliteException>(() => databaseCheck.Execute(
                    "UPDATE product_workshop SET duration_minutes = -1 WHERE product_id = 1;"),
                    "negative duration rejected by schema");
            }

            string imported = Path.Combine(Path.GetDirectoryName(database), "manual.sqlite3");
            using (var connection = new SqliteDatabase(imported))
            {
                connection.Execute(File.ReadAllText(Path.Combine(scripts, "schema.sql")));
                connection.Execute(File.ReadAllText(Path.Combine(scripts, "seed.sql")));
            }
            using (var importedStore = new ProductStore(imported, scripts))
            {
                Check(importedStore.Products().Count == 20, "standalone SQL import opens in application");
            }
        }
    }
}
