using Pelican.Consumers.Contracts;
using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class LegacyConsumerImportTests
{
    [Fact]
    public void Uses_landline_first_and_deduplicates_formatted_numbers()
    {
        Assert.Equal(["123-456"], LegacyConsumerImport.SelectPhones("123-456", "(123) 456"));
    }

    [Fact]
    public void Falls_back_to_mobile_when_landline_is_invalid()
    {
        Assert.Equal(["123"], LegacyConsumerImport.SelectPhones(new string('1', 65), " 123 "));
    }

    [Fact]
    public void Reports_missing_patronymic_and_invalid_contacts()
    {
        var card = new ConsumerCard { LastName = "Smith", FirstName = "John", Email = "invalid" };
        Assert.Equal(new[] { "Email", "Phones", "Patronymic" }, LegacyConsumerImport.Validate(card));
    }
}
