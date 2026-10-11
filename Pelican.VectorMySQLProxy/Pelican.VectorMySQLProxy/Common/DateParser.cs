using System.Globalization;
using System.Text.RegularExpressions;

namespace Pelican.VectorMySQLProxy.Common;

/// <summary>
/// Парсер дат из строкового представления
/// </summary>
public static class DateParser
{
    private static readonly CultureInfo RussianCulture = new("ru-RU");

    /// <summary>
    /// Парсит дату или диапазон дат из строки
    /// Форматы: "10.09.2026 - 20.10.2026г." или "30 октября 2026г."
    /// </summary>
    public static (DateTime? Start, DateTime? End) Parse(string dateText)
    {
        if (string.IsNullOrWhiteSpace(dateText))
            return (null, null);

        // Проверяем диапазон: "10.09.2026 - 20.10.2026г."
        var rangePattern = @"(\d{2}\.\d{2}\.\d{4})\s*-\s*(\d{2}\.\d{2}\.\d{4})";
        var rangeMatch = Regex.Match(dateText, rangePattern);
        
        if (rangeMatch.Success)
        {
            if (DateTime.TryParse(rangeMatch.Groups[1].Value, RussianCulture, DateTimeStyles.None, out var start) &&
                DateTime.TryParse(rangeMatch.Groups[2].Value, RussianCulture, DateTimeStyles.None, out var end))
            {
                return (start, end);
            }
        }

        // Проверяем одну дату: "30 октября 2026г." или "15.11.2026г."
        var singlePattern = @"(\d{2}\.\d{2}\.\d{4})|(\d{1,2}\s+[\w]+\s+\d{4})";
        var singleMatch = Regex.Match(dateText, singlePattern);
        
        if (singleMatch.Success)
        {
            var dateStr = singleMatch.Groups[1].Success ? singleMatch.Groups[1].Value : singleMatch.Groups[2].Value;
            if (DateTime.TryParse(dateStr, RussianCulture, DateTimeStyles.None, out var date))
            {
                return (date, date);
            }
        }

        return (null, null);
    }

    /// <summary>
    /// Форматирует дату обратно в строку
    /// </summary>
    public static string Format(DateTime? start, DateTime? end)
    {
        if (!start.HasValue)
            return string.Empty;

        // Диапазон дат — короткий формат
        if (end.HasValue && start.Value != end.Value)
            return $"{start.Value:dd.MM.yyyy} - {end.Value:dd.MM.yyyy}г.";

        // Одиночная дата (или диапазон с одинаковыми датами) — полный формат
        return $"{start.Value:dd} {GetMonthNameRus(start.Value.Month)} {start.Value.Year}г.";
    }

    /// <summary>
    /// Возвращает название месяца на русском в родительном падеже
    /// </summary>
    private static string GetMonthNameRus(int month)
    {
        return month switch
        {
            1 => "января",
            2 => "февраля",
            3 => "марта",
            4 => "апреля",
            5 => "мая",
            6 => "июня",
            7 => "июля",
            8 => "августа",
            9 => "сентября",
            10 => "октября",
            11 => "ноября",
            12 => "декабря",
            _ => throw new ArgumentOutOfRangeException(nameof(month), month, "Invalid month number")
        };
    }
}
