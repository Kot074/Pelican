using Microsoft.AspNetCore.Http;
using System.Text;
using System.Text.RegularExpressions;

namespace Pelican.Banners.Services.FileNameService;

/// <summary>
/// Сервис для нормализации имён файлов (транслитерация кириллицы)
/// </summary>
public interface IFileNameService
{
    /// <summary>
    /// Нормализовать имя файла (транслитерация + замена специальных символов)
    /// </summary>
    string Normalize(string fileName);
    
    /// <summary>
    /// Получить полный путь к файлу на FTP
    /// </summary>
    string GetRemotePath(IFormFile file, string? fileName = null);
}

/// <summary>
/// Реализация сервиса нормализации имён файлов
/// </summary>
public class FileNameService : IFileNameService
{
    private static readonly Dictionary<char, string> TranslitMap = new()
    {
        {'А', "A"}, {'а', "a"},
        {'Б', "B"}, {'б', "b"},
        {'В', "V"}, {'в', "v"},
        {'Г', "G"}, {'г', "g"},
        {'Д', "D"}, {'д', "d"},
        {'Е', "E"}, {'е', "e"},
        {'Ё', "Yo"}, {'ё', "yo"},
        {'Ж', "Zh"}, {'ж', "zh"},
        {'З', "Z"}, {'з', "z"},
        {'И', "I"}, {'и', "i"},
        {'Й', "J"}, {'й', "j"},
        {'К', "K"}, {'к', "k"},
        {'Л', "L"}, {'л', "l"},
        {'М', "M"}, {'м', "m"},
        {'Н', "N"}, {'н', "n"},
        {'О', "O"}, {'о', "o"},
        {'П', "P"}, {'п', "p"},
        {'Р', "R"}, {'р', "r"},
        {'С', "S"}, {'с', "s"},
        {'Т', "T"}, {'т', "t"},
        {'У', "U"}, {'у', "u"},
        {'Ф', "F"}, {'ф', "f"},
        {'Х', "Kh"}, {'х', "kh"},
        {'Ц', "Ts"}, {'ц', "ts"},
        {'Ч', "Ch"}, {'ч', "ch"},
        {'Ш', "Sh"}, {'ш', "sh"},
        {'Щ', "Shh"}, {'щ', "shh"},
        {'Ъ', ""}, {'ъ', ""},
        {'Ы', "Yy"}, {'ы', "yy"},
        {'Ь', ""}, {'ь', ""},
        {'Э', "Ee"}, {'э', "ee"},
        {'Ю', "Yu"}, {'ю', "yu"},
        {'Я', "Ya"}, {'я', "ya"},
    };

    public string Normalize(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return "unnamed-file";

        // Разделяем имя и расширение
        var (name, extension) = SplitFileName(fileName);

        // Транслитерация
        var transliterated = Transliterate(name);

        // Замена специальных символов на дефис
        var normalized = ReplaceSpecialChars(transliterated);

        // Удаление множественных дефисов
        normalized = RemoveMultipleDashes(normalized);

        // Удаление ведущих/последующих дефисов
        normalized = normalized.Trim('-');

        // Приведение к нижнему регистру
        normalized = normalized.ToLowerInvariant();

        // Восстанавливаем расширение
        return string.IsNullOrEmpty(normalized) 
            ? $"file{extension}" 
            : $"{normalized}{extension}";
    }

    public string GetRemotePath(IFormFile file, string? fileName = null)
    {
        var actualFileName = fileName ?? file.FileName;
        var normalizedName = Normalize(actualFileName);
        var date = DateTime.UtcNow.ToString("yyyy-MM-dd");
        
        return $"/images/pelican/{date}/{normalizedName}";
    }

    private static (string name, string extension) SplitFileName(string fileName)
    {
        var ext = Path.GetExtension(fileName);
        var name = Path.GetFileNameWithoutExtension(fileName);
        return (name, ext);
    }

    private static string Transliterate(string text)
    {
        var result = new StringBuilder();
        
        foreach (var ch in text)
        {
            if (TranslitMap.TryGetValue(ch, out var translit))
            {
                result.Append(translit);
            }
            else
            {
                result.Append(ch);
            }
        }
        
        return result.ToString();
    }

    private static string ReplaceSpecialChars(string text)
    {
        var result = new StringBuilder();
        
        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch) || ch == '_')
            {
                result.Append(ch);
            }
            else
            {
                result.Append('-');
            }
        }
        
        return result.ToString();
    }

    private static string RemoveMultipleDashes(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(text, "-{2,}", "-");
    }
}
