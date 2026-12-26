using System.Globalization;
using Kittens.Core;

namespace Kittens.Client;
public class CardColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string type && Enum.TryParse<CardType>(type, out var cardType))
        {
            return type switch
            {
                "ExplodingKitten" => Color.FromArgb("#8B0000"), // тёмно-красный
                "Defuse" => Color.FromArgb("#2E8B57"),          // зелёный
                "Nope" => Color.FromArgb("#B03A5B"),            // малиновый
                "Attack" => Color.FromArgb("#D1495B"),          // красный
                "Skip" => Color.FromArgb("#00798C"),            // бирюзовый
                "Shuffle" => Color.FromArgb("#7A5195"),         // фиолетовый
                "SeeTheFuture" => Color.FromArgb("#EF5675"),    // розовый
                "Favor" => Color.FromArgb("#FFA600"),           // оранжевый
                _ => Color.FromArgb("#3A5A78"),                 // кошкокарты — синие
            };
        }
        return Colors.Gray;
    }
    
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
