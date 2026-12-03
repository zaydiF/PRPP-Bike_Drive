using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BikeDrive
{
    internal enum Role { Guest, Client, Manager, Admin }

    internal sealed class Session
    {
        public static readonly Session Guest = new Session(Role.Guest, "Гость");
        public readonly Role Role;
        public readonly string Name;

        public Session(Role role, string name)
        {
            Role = role;
            Name = name;
        }

        public bool FilterAllowed { get { return Role == Role.Manager || Role == Role.Admin; } }
        public bool CanEdit { get { return Role == Role.Admin; } }
    }

    internal sealed class Lookup
    {
        public int Id;
        public string Name;

        public override string ToString()
        {
            return Name;
        }
    }

    internal sealed class Product
    {
        public int Id, CategoryId, SupplierId, Stock, Discount;
        public long Price;
        public string Article, Name, Category, Description, Maker, Supplier, Unit, Photo;
    }

    internal sealed class Order
    {
        public int Id, StatusId, PickupId, CustomerId;
        public string Status, Pickup, Ordered, Delivery, Code;
        public List<OrderItem> Items = new List<OrderItem>();

        public string Articles
        {
            get { return string.Join(", ", Items.Select(item => item.Article + " × " + item.Quantity)); }
        }
    }

    internal sealed class OrderItem
    {
        public int ProductId, Quantity;
        public string Article;
    }

    internal static class Catalog
    {
        public static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");
        public const long MaxPrice = 999999999999;

        public static IEnumerable<Product> Select(IEnumerable<Product> products, string query, int range, int sort)
        {
            string[] words = query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var filtered = products.Where(p =>
                (range == 0 || range == 1 && p.Discount < 1200 ||
                 range == 2 && p.Discount >= 1200 && p.Discount < 1900 ||
                 range == 3 && p.Discount >= 1900) && Matches(p, words));
            switch (sort)
            {
                case 1: return filtered.OrderBy(p => p.Stock).ThenBy(p => p.Id);
                case 2: return filtered.OrderByDescending(p => p.Stock).ThenBy(p => p.Id);
                case 3: return filtered.OrderBy(p => p.Price).ThenBy(p => p.Id);
                case 4: return filtered.OrderByDescending(p => p.Price).ThenBy(p => p.Id);
                case 5: return filtered.OrderBy(p => p.Discount).ThenBy(p => p.Id);
                case 6: return filtered.OrderByDescending(p => p.Discount).ThenBy(p => p.Id);
                default: return filtered.OrderBy(p => p.Id);
            }
        }

        private static bool Matches(Product p, string[] words)
        {
            string[] fields = { p.Article, p.Name, p.Category, p.Description, p.Maker, p.Supplier, p.Unit };
            return words.All(word => fields.Any(field => field != null &&
                Russian.CompareInfo.IndexOf(field, word, CompareOptions.IgnoreCase) >= 0));
        }

        public static long MinorUnits(string input, string field, long maximum)
        {
            decimal amount;
            string normalized = input.Trim().Replace(',', '.');
            int point = normalized.IndexOf('.');
            if (point >= 0 && normalized.Length - point > 3 ||
                !decimal.TryParse(normalized, NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture, out amount) || amount < 0 || amount > maximum / 100m)
                throw new ArgumentException(field + ": укажите неотрицательное число, не более двух знаков после запятой.");
            return (long)(amount * 100m);
        }

        public static int Whole(string input, string field, int minimum)
        {
            int value;
            if (!int.TryParse(input.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) || value < minimum)
                throw new ArgumentException(field + ": укажите целое число не меньше " + minimum + ".");
            return value;
        }

        public static string Required(string input, string field)
        {
            if (string.IsNullOrWhiteSpace(input))
                throw new ArgumentException("Заполните поле «" + field + "».");
            return input.Trim();
        }

        public static string Money(decimal cents)
        {
            return (cents / 100m).ToString("N2", Russian) + " ₽";
        }
    }
}
