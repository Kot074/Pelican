using System.ComponentModel.DataAnnotations;

namespace Pelican.Consumers.Contracts;

public sealed class ConsumerCard : IValidatableObject
{
    public Guid Id { get; set; }
    [Required, StringLength(255)]
    public string? LastName { get; set; }

    [Required, StringLength(255)]
    public string? FirstName { get; set; }

    [StringLength(255)]
    public string? Patronymic { get; set; }

    [StringLength(255)]
    public string? AcademicDegree { get; set; }

    [StringLength(255)]
    public string? AcademicTitle { get; set; }

    [StringLength(255)]
    public string? Workplace { get; set; }

    [StringLength(255)]
    public string? Position { get; set; }

    [StringLength(255)]
    public string? Country { get; set; }

    [StringLength(255)]
    public string? PostalCode { get; set; }

    [StringLength(255)]
    public string? Region { get; set; }

    [StringLength(255)]
    public string? City { get; set; }

    [StringLength(255)]
    public string? Street { get; set; }

    [StringLength(255)]
    public string? HouseNumber { get; set; }

    [StringLength(255)]
    public string? ApartmentNumber { get; set; }

    [Required, StringLength(255), EmailAddress]
    public string? Email { get; set; }

    [StringLength(255)]
    public string? Recipient { get; set; }

    public int PrimaryPhoneIndex { get; set; }

    public List<string> Phones { get; set; } = [];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Phones is { Count: > 0 } && (PrimaryPhoneIndex < 0 || PrimaryPhoneIndex >= Phones.Count))
        {
            yield return new ValidationResult("Выберите основной телефон из списка.", [nameof(PrimaryPhoneIndex)]);
        }

        if (Phones is null || Phones.Count == 0 || Phones.Any(phone => string.IsNullOrWhiteSpace(phone) || phone.Length > 64))
        {
            yield return new ValidationResult("Укажите хотя бы один телефон. Каждый номер должен содержать от 1 до 64 символов.", [nameof(Phones)]);
        }
    }
}
