using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Comfort.Calculator;

namespace Comfort
{
    internal sealed class ProductStore : IDisposable
    {
        private const long ComfortApplicationId = 1129270605;
        private const string CatalogQuery =
            "SELECT product_id, article, product_type_id, type_name, name, " +
            "partner_price_cents, material_type_id, material_name, total_minutes FROM product_catalog";
        private readonly SqliteDatabase database;

        public ProductStore(string path, string sqlDirectory)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            database = new SqliteDatabase(path);
            try
            {
                database.Execute("BEGIN IMMEDIATE;");
                long applicationId = database.Query("PRAGMA application_id;", row => row.Integer(0)).Single();
                long version = database.Query("PRAGMA user_version;", row => row.Integer(0)).Single();
                if (applicationId == 0 && version == 0 &&
                    database.Query("SELECT name FROM sqlite_master LIMIT 1;", row => row.Text(0)).Count == 0)
                {
                    database.Execute(File.ReadAllText(Path.Combine(sqlDirectory, "schema.sql"), Encoding.UTF8));
                    database.Execute(File.ReadAllText(Path.Combine(sqlDirectory, "seed.sql"), Encoding.UTF8));
                }
                else if (applicationId != ComfortApplicationId || version != 1)
                {
                    throw new InvalidDataException("Неподдерживаемая база данных «Комфорт».");
                }
                database.Execute("COMMIT;");
            }
            catch
            {
                // Closing an uncommitted SQLite transaction rolls it back.
                database.Dispose();
                throw;
            }
        }

        public List<Product> Products()
        {
            return database.Query(CatalogQuery + " ORDER BY product_id;", ReadProduct);
        }

        public Product Product(long id)
        {
            return database.Query(CatalogQuery + " WHERE product_id = ?;", ReadProduct, id).SingleOrDefault();
        }

        private static Product ReadProduct(SqliteDatabase.Row row)
        {
            return new Product
            {
                Id = row.Integer(0),
                Article = row.Text(1),
                TypeId = checked((int)row.Integer(2)),
                TypeName = row.Text(3),
                Name = row.Text(4),
                PriceCents = row.Integer(5),
                MaterialId = checked((int)row.Integer(6)),
                MaterialName = row.Text(7),
                TotalMinutes = row.Integer(8)
            };
        }

        public List<WorkshopStep> Route(long id)
        {
            return database.Query(
                "SELECT w.name, w.worker_count, pw.duration_minutes " +
                "FROM product_workshop AS pw JOIN workshop AS w ON w.workshop_id = pw.workshop_id " +
                "WHERE pw.product_id = ? ORDER BY w.workshop_id;",
                row => new WorkshopStep
                {
                    Name = row.Text(0),
                    Workers = row.Integer(1),
                    Minutes = row.Integer(2)
                },
                id);
        }

        public List<Lookup> ProductTypes()
        {
            return database.Query("SELECT product_type_id, name FROM product_type ORDER BY product_type_id;", ReadLookup);
        }

        public List<Lookup> Materials()
        {
            return database.Query("SELECT material_type_id, name FROM material_type ORDER BY material_type_id;", ReadLookup);
        }

        private static Lookup ReadLookup(SqliteDatabase.Row row)
        {
            return new Lookup { Id = checked((int)row.Integer(0)), Name = row.Text(1) };
        }

        public MaterialCalculator CreateCalculator()
        {
            return new MaterialCalculator(
                DecimalLookup("SELECT product_type_id, coefficient FROM product_type;"),
                DecimalLookup("SELECT material_type_id, loss_fraction FROM material_type;"));
        }

        private Dictionary<int, decimal> DecimalLookup(string sql)
        {
            return database.Query(sql, row =>
                new KeyValuePair<int, decimal>(checked((int)row.Integer(0)), row.Number(1)))
                .ToDictionary(pair => pair.Key, pair => pair.Value);
        }

        public long Save(long? id, string article, int typeId, string name, long priceCents, int materialId)
        {
            if (String.IsNullOrWhiteSpace(article) || article.IndexOf('\0') >= 0)
                throw new ArgumentException("Введите артикул.");
            if (String.IsNullOrWhiteSpace(name) || name.IndexOf('\0') >= 0)
                throw new ArgumentException("Введите наименование продукции.");
            if (priceCents < 0)
                throw new ArgumentException("Стоимость не может быть отрицательной.");
            if (typeId <= 0 || materialId <= 0)
                throw new ArgumentException("Выберите тип продукции и основной материал.");

            if (!id.HasValue)
            {
                database.Query<object>(
                    "INSERT INTO product (article, product_type_id, name, partner_price_cents, material_type_id) " +
                    "VALUES (?, ?, ?, ?, ?);", null, article.Trim(), typeId, name.Trim(), priceCents, materialId);
                return database.LastInsertedId;
            }

            database.Query<object>(
                "UPDATE product SET article = ?, product_type_id = ?, name = ?, " +
                "partner_price_cents = ?, material_type_id = ? WHERE product_id = ?;",
                null, article.Trim(), typeId, name.Trim(), priceCents, materialId, id.Value);
            if (database.Changes == 0)
                throw new InvalidOperationException("Продукт не найден. Вернитесь в каталог и проверьте список.");
            return id.Value;
        }

        public void Dispose()
        {
            database.Dispose();
        }
    }

    internal sealed class Product
    {
        public long Id { get; set; }
        public string Article { get; set; }
        public int TypeId { get; set; }
        public string TypeName { get; set; }
        public string Name { get; set; }
        public long PriceCents { get; set; }
        public int MaterialId { get; set; }
        public string MaterialName { get; set; }
        public long TotalMinutes { get; set; }
    }

    internal sealed class Lookup
    {
        public int Id { get; set; }
        public string Name { get; set; }
    }

    internal sealed class WorkshopStep
    {
        public string Name { get; set; }
        public long Workers { get; set; }
        public long Minutes { get; set; }
    }
}
