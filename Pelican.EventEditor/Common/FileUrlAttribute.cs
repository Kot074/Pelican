using System.ComponentModel.DataAnnotations;

namespace Pelican.Events.Common;

/// <summary>
/// Валидатор для URL файла — принимает абсолютные URL и относительные пути.
/// </summary>
public class FileUrlAttribute : ValidationAttribute
{
    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                return new ValidationResult("FileUrl is required");

            // Разрешаем абсолютные URL
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return ValidationResult.Success;

            // Разрешаем относительные пути, блокируем path traversal
            if (url.Contains("..") || url.Contains("\\"))
                return new ValidationResult("FileUrl must not contain path traversal sequences");

            return ValidationResult.Success;
        }

        return new ValidationResult("FileUrl must be a string");
    }
}
