using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Pelican.Proxy.DTOs;
using Serilog;
using SerilogILogger = Serilog.ILogger;

namespace Pelican.Proxy.Common;

/// <summary>
/// Парсер HTML-кода афиш из jos_modules
/// Новый подход: работа с DTO для упрощения логики
/// </summary>
public static class BannerHtmlParser
{
    private static readonly SerilogILogger Logger = Log.Logger.ForContext("SourceContext", "BannerHtmlParser");

    /// <summary>
    /// Структура для афиши после парсинга (используется как внутреннее DTO)
    /// </summary>
    public record BannerItem(
        Guid Id,
        string Url,
        string Color,
        string Type,
        string Title,
        string DateText,
        string HtmlBlock,
        bool IsVisible = true,
        BannerScheduleDto? Schedule = null
    );

    private const string BannerIdPattern = @"<!--\s*banner_id:\s*([0-9a-fA-F\-]{36})\s*-->";
    private const string BannerTextPattern = @"<div[^>]*>(.*?)</div>";

    private const string HiddenPrefix = "<!-- pelican_hidden_banner: ";
    private const string HiddenPattern = @"<!-- pelican_hidden_banner: ([A-Za-z0-9+/]+={0,2}) -->";
    private const string SchedulePattern = @"<!-- pelican_banner_schedule: ([0-9-]+) ([0-9-]+) -->";
    private const string ScheduleDateFormat = "yyyy-MM-dd";

    #region Public Methods

    /// <summary>
    /// Парсит HTML контент и извлекает все афиши
    /// </summary>
    public static List<BannerItem> ParseBanners(string htmlContent)
    {
        var banners = new List<BannerItem>();
        
        if (string.IsNullOrEmpty(htmlContent))
            return banners;

        // Извлекаем все <table> блоки с контентом афиш
        var tablePattern = $@"{HiddenPattern}|<table[^>]*>.*?</table>";
        var tables = Regex.Matches(htmlContent, tablePattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        foreach (Match table in tables)
        {
            var hidden = table.Groups[1].Success;
            string tableHtml;
            try
            {
                tableHtml = hidden ? DecodeHiddenTable(table.Groups[1].Value) : table.Value;
            }
            catch (FormatException)
            {
                continue;
            }
            
            // Проверяем, что это таблица афиши (есть onclick с window.open)
            if (!tableHtml.Contains("window.open", StringComparison.OrdinalIgnoreCase))
                continue;

            var banner = ParseSingleBanner(tableHtml);
            if (banner != null)
                banners.Add(banner with { HtmlBlock = table.Value, IsVisible = !hidden });
        }

        return banners;
    }

    /// <summary>
    /// Генерирует HTML блок для одной афиши
    /// </summary>
    public static string GenerateBannerHtml(Guid id, string url, string color, string type, string title, string date)
    {
        var colorFileName = $"scroll_{color.ToLower()}.png";
        var baseUrl = "http://векторнауки.рф";
        var fullBgUrl = $"{baseUrl}/images/{colorFileName}";

        // Экранируем спецсимволы
        var encodedUrl = HtmlEncodeAttribute(url);
        var encodedType = HtmlEncodeContent(type);
        var encodedTitle = HtmlEncodeContent(title);
        var encodedDate = HtmlEncodeContent(date);

        // При сохранении всегда добавляем кавычки «»
        var formattedTitle = $"«{encodedTitle}»";

        return $@"<table style=""width: 168px; height: 246px; cursor: pointer; ""
    onclick=""window.open('{encodedUrl}', '_blank')"" border=""0"">
    <!-- banner_id: {id} -->
    <tbody>
        <tr
            style=""background: url({fullBgUrl}); background-repeat: no-repeat; background-size: 100% 100%;"">
            <td style=""padding-top: 30%; padding-bottom: 30%;"">
                <div
                    style=""width: 88%; margin: auto; font-family: 'Times New Roman', Times, serif; font-weight: bold; font-size: 10pt; text-align: center;"">
                    {encodedType}<br />{formattedTitle}<br /><br />{encodedDate}</div>
            </td>
        </tr>
    </tbody>
</table>";
    }

    /// <summary>
    /// Генерирует полный HTML контент из списка баннеров (DTO)
    /// Сортирует по дате начала (убывание)
    /// </summary>
    public static string GenerateFullHtml(List<BannerItem> banners)
    {
        // Сортируем: сначала по StartDate (убывание), null-значения в конце
        var sortedBanners = banners
            .OrderByDescending(b => DateParser.Parse(b.DateText).Start)
            .ToList();

        var result = new System.Text.StringBuilder();
        
        foreach (var banner in sortedBanners)
        {
            result.Append(string.IsNullOrEmpty(banner.HtmlBlock)
                ? RenderBanner(banner, GenerateBannerHtml(banner.Id, banner.Url, banner.Color,
                    banner.Type, banner.Title, banner.DateText))
                : banner.HtmlBlock);
            result.Append("\n\n");
        }

        return result.ToString().Trim();
    }

    /// <summary>
    /// Вставляет новый баннер в HTML контент с сортировкой
    /// Если баннер с таким ID уже существует, он будет заменён
    /// </summary>
    public static string InsertBannerInOrder(string htmlContent, Guid id, string url, string color, string type, string title, string date, DateTime? startDate,
        bool isVisible = true, BannerScheduleDto? schedule = null)
    {
        // 1. Парсим существующие баннеры
        var banners = ParseBanners(htmlContent);

        // 2. Проверяем, существует ли баннер с таким ID
        var existingIndex = banners.FindIndex(b => b.Id == id);
        if (existingIndex >= 0)
        {
            // Заменяем существующий
            banners[existingIndex] = new BannerItem(id, url, color, type, title, date, string.Empty, isVisible, schedule);
            Logger.Information("Banner with id {Id} updated (found in existing banners)", id);
        }
        else
        {
            // Добавляем новый
            banners.Add(new BannerItem(id, url, color, type, title, date, string.Empty, isVisible, schedule));
            Logger.Information("New banner added with id {Id}", id);
        }

        // 3. Генерируем новый HTML с правильной сортировкой
        return GenerateFullHtml(banners);
    }

    /// <summary>
    /// Обновляет существующую афишу по ID
    /// </summary>
    public static string UpdateBannerInHtml(string htmlContent, Guid id, string url, string color, string type, string title, string date,
        bool? isVisible = null, BannerScheduleDto? schedule = null)
    {
        // 1. Парсим существующие баннеры
        var banners = ParseBanners(htmlContent);

        // 2. Ищем баннер по ID
        var index = banners.FindIndex(b => b.Id == id);
        if (index < 0)
        {
            Logger.Warning("Banner with id {Id} not found for update", id);
            return htmlContent;
        }

        // 3. Обновляем данные
        banners[index] = new BannerItem(id, url, color, type, title, date, string.Empty,
            isVisible ?? banners[index].IsVisible, schedule ?? banners[index].Schedule);

        // 4. Генерируем новый HTML
        return GenerateFullHtml(banners);
    }

    internal static string? ReplaceDateInHtml(string content, BannerItem banner, string date)
    {
        var block = GetTable(banner);
        var blockIndex = content.IndexOf(block, StringComparison.Ordinal);
        var text = Regex.Match(block, BannerTextPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase).Groups[1];
        var dateIndex = text.Value.LastIndexOf(banner.DateText, StringComparison.Ordinal);
        if (blockIndex < 0 || !text.Success || dateIndex < 0) return null;

        block = block.Remove(text.Index + dateIndex, banner.DateText.Length)
            .Insert(text.Index + dateIndex, HtmlEncodeContent(date));
        var guid = Regex.Match(block, BannerIdPattern, RegexOptions.IgnoreCase);
        if (!guid.Success || !Guid.TryParse(guid.Groups[1].Value, out _))
            block = block.Insert(block.IndexOf('>') + 1, $"<!-- banner_id: {banner.Id} -->");

        return content.Remove(blockIndex, banner.HtmlBlock.Length).Insert(blockIndex, WrapTable(block, banner.IsVisible));
    }

    /// <summary>
    /// Удаляет афишу по ID
    /// </summary>
    public static string RemoveBannerFromHtml(string htmlContent, Guid id)
    {
        // 1. Парсим существующие баннеры
        var banners = ParseBanners(htmlContent);

        // 2. Ищем и удаляем баннер по ID
        var index = banners.FindIndex(b => b.Id == id);
        if (index < 0)
        {
            Logger.Warning("Banner with id {Id} not found for deletion", id);
            return htmlContent;
        }

        banners.RemoveAt(index);
        Logger.Information("Banner with id {Id} deleted", id);

        // 3. Генерируем новый HTML из оставшихся баннеров
        return GenerateFullHtml(banners);
    }

    internal static string ChangePublication(BannerItem banner, bool isVisible, BannerScheduleDto? schedule) =>
        RenderBanner(banner with { IsVisible = isVisible, Schedule = schedule }, GetTable(banner));

    private static string GetTable(BannerItem banner) => banner.IsVisible
        ? banner.HtmlBlock
        : DecodeHiddenTable(Regex.Match(banner.HtmlBlock, HiddenPattern).Groups[1].Value);

    private static string DecodeHiddenTable(string encoded) => Encoding.UTF8.GetString(Convert.FromBase64String(encoded));

    private static string WrapTable(string table, bool isVisible) => isVisible
        ? table
        : HiddenPrefix + Convert.ToBase64String(Encoding.UTF8.GetBytes(table)) + " -->";

    private static string RenderBanner(BannerItem banner, string table)
    {
        table = Regex.Replace(table, SchedulePattern, "");
        if (!Regex.IsMatch(table, BannerIdPattern))
            table = table.Insert(table.IndexOf('>') + 1, $"<!-- banner_id: {banner.Id} -->");

        if (banner.Schedule is { } schedule && (schedule.ShowOn.HasValue || schedule.HideOn.HasValue))
        {
            var showOn = schedule.ShowOn?.ToString(ScheduleDateFormat, CultureInfo.InvariantCulture) ?? "-";
            var hideOn = schedule.HideOn?.ToString(ScheduleDateFormat, CultureInfo.InvariantCulture) ?? "-";
            table = table.Insert(table.IndexOf('>') + 1, $"<!-- pelican_banner_schedule: {showOn} {hideOn} -->");
        }

        return WrapTable(table, banner.IsVisible);
    }

    private static DateOnly? ParseScheduleDate(string value) =>
        DateOnly.TryParseExact(value, ScheduleDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    #endregion

    #region Private Methods

    // Regex patterns for quote characters
    private const string QuoteDouble = "\"";
    private const string QuoteSingle = "'";
    private const string QuoteChars = $"[{QuoteDouble}{QuoteSingle}]";

    /// <summary>
    /// Парсит один блок таблицы афиши
    /// </summary>
    private static BannerItem? ParseSingleBanner(string tableHtml)
    {
        try
        {
            // Извлекаем GUID из комментария <!-- banner_id: {guid} -->
            var guidMatch = Regex.Match(tableHtml, BannerIdPattern, RegexOptions.IgnoreCase);
            
            Guid bannerId;
            if (guidMatch.Success && Guid.TryParse(guidMatch.Groups[1].Value, out var parsedGuid))
            {
                bannerId = parsedGuid;
            }
            else
            {
                bannerId = GenerateFallbackId(tableHtml);
            }

            // Извлекаем URL из onclick="window.open('URL', '_blank')"
            // Используем * вместо + чтобы допустить пустой URL
            var onclickPattern = $"onclick\\s*=\\s*[{QuoteDouble}{QuoteSingle}]window\\.open\\(['{QuoteDouble}{QuoteSingle}]([^'{QuoteDouble}{QuoteSingle}]*)['{QuoteDouble}{QuoteSingle}]";
            var onclickMatch = Regex.Match(tableHtml, onclickPattern, RegexOptions.IgnoreCase);
            
            if (!onclickMatch.Success)
            {
                // Альтернативный паттерн без пробелов вокруг =
                var altPattern = $"onclick=[{QuoteDouble}{QuoteSingle}]window\\.open\\(['{QuoteDouble}{QuoteSingle}]([^'{QuoteDouble}{QuoteSingle}]*)['{QuoteDouble}{QuoteSingle}]";
                onclickMatch = Regex.Match(tableHtml, altPattern, RegexOptions.IgnoreCase);
            }
            
            if (!onclickMatch.Success)
                return null;

            var url = onclickMatch.Groups[1].Value.Trim();

            // Извлекаем цвет из background: url(URL)
            var bgPattern = $@"background:\s*url\(['{QuoteDouble}{QuoteSingle}]?([^'{QuoteDouble}{QuoteSingle}\s]*)['{QuoteDouble}{QuoteSingle}]?\)";
            var bgMatch = Regex.Match(tableHtml, bgPattern, RegexOptions.IgnoreCase);
            var color = ExtractColor(bgMatch.Success ? bgMatch.Groups[1].Value : "");

            // Извлекаем содержимое внутреннего <div>
            var divMatch = Regex.Match(tableHtml, BannerTextPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (!divMatch.Success)
                return null;

            var divContent = divMatch.Groups[1].Value;

            // ВАЖНО: сначала разбиваем по <br />, потом удаляем HTML-теги из каждой строки
            var parts = Regex.Split(divContent, @"<br\s*/?>");
            
            // Сохраняем все строки (включая пустые) для корректного парсинга
            var allLines = parts.Select(part => Regex.Replace(part, @"<[^>]+>", string.Empty).Trim())
                                .ToList();

            // Находим первую непустую строку (type)
            var firstNonEmpty = allLines.FindIndex(l => !string.IsNullOrEmpty(l));
            if (firstNonEmpty < 0)
                return null;

            // Находим последнюю непустую строку (date)
            var lastNonEmpty = allLines.FindLastIndex(l => !string.IsNullOrEmpty(l));
            if (lastNonEmpty < 0 || lastNonEmpty <= firstNonEmpty)
                return null;

            var type = allLines[firstNonEmpty];
            var dateText = allLines[lastNonEmpty];
            
            // Всё между type и date — это title (может быть пустым), пустые строки пропускаем
            var titleParts = allLines.Skip(firstNonEmpty + 1).Take(lastNonEmpty - firstNonEmpty - 1)
                .Where(l => !string.IsNullOrEmpty(l));
            var title = string.Join(" ", titleParts).Trim();
            
            // Убираем кавычки «» если они есть
            if (title.StartsWith("«") && title.EndsWith("»"))
                title = title.Substring(1, title.Length - 2);

            var scheduleMatch = Regex.Match(tableHtml, SchedulePattern);
            var schedule = scheduleMatch.Success
                ? new BannerScheduleDto(ParseScheduleDate(scheduleMatch.Groups[1].Value),
                    ParseScheduleDate(scheduleMatch.Groups[2].Value))
                : null;
            return new BannerItem(bannerId, url, color, type, title, dateText, tableHtml, Schedule: schedule);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Генерирует fallback ID для старых афиш без GUID
    /// Использует MD5 для стабильности
    /// </summary>
    private static Guid GenerateFallbackId(string html)
    {
        using var md5 = System.Security.Cryptography.MD5.Create();
        var bytes = System.Text.Encoding.UTF8.GetBytes(html);
        var hash = md5.ComputeHash(bytes);
        // MD5 дает 16 байт, GUID нужно 16 байт
        return new Guid(hash);
    }

    /// <summary>
    /// Извлекает цвет из URL фона
    /// </summary>
    private static string ExtractColor(string bgUrl)
    {
        if (string.IsNullOrEmpty(bgUrl))
            return "base";

        var fileName = Path.GetFileNameWithoutExtension(bgUrl);
        if (fileName.StartsWith("scroll_"))
            return fileName.Substring(7).ToLower();
        
        return "base";
    }

    /// <summary>
    /// Экранирует спецсимволы для HTML-атрибутов
    /// </summary>
    private static string HtmlEncodeAttribute(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }

    /// <summary>
    /// Экранирует спецсимволы для HTML-контента
    /// </summary>
    private static string HtmlEncodeContent(string value)
    {
        if (string.IsNullOrEmpty(value))
            return value;

        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
    }

    #endregion
}
