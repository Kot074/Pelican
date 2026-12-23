using System.ComponentModel.DataAnnotations;
using Pelican.Consumers.Contracts;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConsumerCardTests
{
    [Fact]
    public void Validates_a_card_with_multiple_phones_and_optional_fields_omitted()
    {
        Assert.True(IsValid(CreateCard()));
    }

    [Theory]
    [InlineData(nameof(ConsumerCard.LastName))]
    [InlineData(nameof(ConsumerCard.FirstName))]
    public void Rejects_each_missing_required_field(string field)
    {
        var card = CreateCard();
        typeof(ConsumerCard).GetProperty(field)!.SetValue(card, null);

        Assert.False(IsValid(card));
    }

    [Fact]
    public void Validates_a_card_with_only_first_and_last_name()
    {
        Assert.True(IsValid(new ConsumerCard { LastName = "Иванов", FirstName = "Иван" }));
    }

    [Fact]
    public void Rejects_blank_phone_numbers()
    {
        var card = CreateCard();
        card.Phones.Add(" ");

        Assert.False(IsValid(card));
    }

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Validates_primary_phone_index(int index, bool expected)
    {
        var card = CreateCard();
        card.PrimaryPhoneIndex = index;

        Assert.Equal(expected, IsValid(card));
    }

    private static ConsumerCard CreateCard() => new()
    {
        LastName = "Иванов",
        FirstName = "Иван",
        Email = "test@example.com",
        Phones = ["12345", "67890"]
    };

    private static bool IsValid(ConsumerCard card) =>
        Validator.TryValidateObject(card, new ValidationContext(card), [], validateAllProperties: true);
}
