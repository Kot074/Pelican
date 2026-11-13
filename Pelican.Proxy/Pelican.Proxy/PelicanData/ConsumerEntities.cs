namespace Pelican.Proxy.PelicanData;

public sealed class ConsumerEntity
{
    public Guid Id { get; set; }
    public string LastName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string? Patronymic { get; set; }
    public string? AcademicDegree { get; set; }
    public string? AcademicTitle { get; set; }
    public string? Workplace { get; set; }
    public string? Position { get; set; }
    public string? Country { get; set; }
    public string? PostalCode { get; set; }
    public string? Region { get; set; }
    public string? City { get; set; }
    public string? Street { get; set; }
    public string? HouseNumber { get; set; }
    public string? ApartmentNumber { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Recipient { get; set; }
    public int PrimaryPhoneIndex { get; set; }
    public List<ConsumerPhoneEntity> Phones { get; set; } = [];
}

public sealed class ConsumerPhoneEntity
{
    public long Id { get; set; }
    public Guid ConsumerId { get; set; }
    public string Number { get; set; } = string.Empty;
}
