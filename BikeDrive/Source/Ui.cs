using System;
using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;

namespace BikeDrive
{
    internal static class Ui
    {
        public static readonly Brush Accent = Color("#4B0082");
        public static readonly Brush Secondary = Color("#6A5ACD");
        public static readonly Brush Discount = Color("#483D8B");
        public static readonly Brush Line = Color("#CCC6E6");
        public static readonly Brush Pale = Color("#F1EFFA");

        private static Brush Color(string color)
        {
            var brush = (Brush)new BrushConverter().ConvertFromString(color);
            brush.Freeze();
            return brush;
        }

        public static void Setup(Window window, PhotoStore photos)
        {
            window.FontFamily = new FontFamily("Arial");
            window.FontSize = 15;
            window.Language = XmlLanguage.GetLanguage("ru-RU");
            window.Background = Brushes.White;
            window.Icon = photos.Icon;
            window.UseLayoutRounding = true;
        }

        public static TextBlock Text(string value, double size = 15, Brush color = null, bool bold = false)
        {
            return new TextBlock
            {
                Text = value,
                FontSize = size,
                Foreground = color ?? Brushes.Black,
                FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
                TextWrapping = TextWrapping.Wrap
            };
        }

        public static Button Button(string caption, Action action, bool primary = false)
        {
            var button = new Button
            {
                Content = caption,
                Padding = new Thickness(14, 7, 14, 7),
                Margin = new Thickness(0, 0, 8, 0),
                MinHeight = 34,
                Background = primary ? Accent : Brushes.White,
                Foreground = primary ? Brushes.White : Accent,
                BorderBrush = primary ? Accent : Line
            };
            button.Click += delegate { action(); };
            return button;
        }

        public static TextBox Field(string value = "")
        {
            return new TextBox
            {
                Text = value ?? "",
                MinHeight = 31,
                VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(7, 3, 7, 3),
                BorderBrush = Secondary
            };
        }

        public static ComboBox Combo(IEnumerable items, int index)
        {
            return new ComboBox
            {
                ItemsSource = items,
                SelectedIndex = index,
                MinHeight = 31,
                Padding = new Thickness(7, 3, 7, 3),
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = Secondary
            };
        }

        public static FrameworkElement Labeled(string caption, Control field)
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
            box.Children.Add(new Label
            {
                Content = caption,
                Target = field,
                Padding = new Thickness(0, 0, 0, 4),
                Foreground = Accent
            });
            box.Children.Add(field);
            return box;
        }

        public static Border Panel(UIElement content, Brush background, Thickness padding)
        {
            return new Border { Child = content, Background = background, Padding = padding };
        }

        public static void Error(Window owner, Exception error, string fallback)
        {
            string message = fallback;
            if (error is ArgumentException || error is UnauthorizedAccessException || error is InvalidOperationException)
                message = error.Message;
            var sqlite = error as SqliteFailure;
            if (sqlite != null && sqlite.Code == 5)
                message = "База данных занята. Подождите и повторите действие.";
            MessageBox.Show(owner, message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }

        public static void Warn(Window owner, string text)
        {
            MessageBox.Show(owner, text, "Внимание", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public static bool Confirm(Window owner, string text)
        {
            return MessageBox.Show(owner, text, "Подтверждение удаления", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
        }
    }
}
