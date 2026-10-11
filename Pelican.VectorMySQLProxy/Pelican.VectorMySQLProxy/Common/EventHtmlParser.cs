using System.Text.RegularExpressions;

namespace Pelican.VectorMySQLProxy.Common;

/// <summary>
/// Парсер HTML для извлечения URL файлов из introtext
/// </summary>
public static class EventHtmlParser
{
    private const string HtmlTemplate = "<p><a href=\"{0}\" target=\"_blank\">Скачать<span style=\"line-height: 1.3em;\"><img src=\"http://векторнауки.рф/images/dw.jpg\" border=\"0\" alt=\"Скачать\" /></span></a></p>";

    /// <summary>
    /// Извлекает URL файла из HTML introtext
    /// </summary>
    public static string? ExtractFileUrl(string introtext)
    {
        if (string.IsNullOrEmpty(introtext))
            return null;

        // Ищем href="..." в теге <a>
        var match = Regex.Match(introtext, @"href=""([^""]+)""", RegexOptions.IgnoreCase);
        if (match.Success)
        {
            return match.Groups[1].Value;
        }

        return null;
    }

    /// <summary>
    /// Оборачивает URL файла в HTML шаблон
    /// </summary>
    public static string WrapFileUrlInHtml(string fileUrl)
    {
        return string.Format(HtmlTemplate, fileUrl);
    }
}
