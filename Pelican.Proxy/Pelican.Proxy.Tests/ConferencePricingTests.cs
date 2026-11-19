using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferencePricingTests
{
    [Fact]
    public void EmptyCostsAreZero()
    {
        Assert.Equal(new ConferenceAmounts(0m, 0m), ConferencePricing.Calculate(new Dictionary<string, decimal>(), 3));
    }

    [Fact]
    public void MultipliesPageRateByPageCountAndAddsServicesIncludingSms()
    {
        var costs = new Dictionary<string, decimal>
        {
            ["payment1"] = 99m, ["payment2"] = 1.005m, ["certificate"] = 2m, ["shipping"] = 4m,
            ["coauthorParticipation"] = 5m, ["sms"] = 3m
        };

        Assert.Equal(new ConferenceAmounts(3.015m, 17.02m), ConferencePricing.Calculate(costs, 3));
    }
}

public sealed class ConferenceRulesTests
{
    [Fact]
    public void IncomingNumberStartsAtOneAndAdvancesPastLargestNumericNumber()
    {
        Assert.Equal("1", ConferenceRules.NextIncomingNumber([]));
        Assert.Equal("2", ConferenceRules.NextIncomingNumber(["1"]));
        Assert.Equal("13", ConferenceRules.NextIncomingNumber(["9", "12", "002", "99-А", "-10"]));
        Assert.Equal("9007199254740994", ConferenceRules.NextIncomingNumber(["9007199254740993"]));
    }

    [Fact]
    public void OnlyActiveConferencesAllowChangesToPapers()
    {
        var conference = ConferenceRules.Create(" Конференция ");
        Assert.Equal("Конференция", conference.Name);
        Assert.True(ConferenceRules.CanEditPapers(conference));

        conference.Archived = true;
        Assert.False(ConferenceRules.CanEditPapers(conference));

        conference.Archived = false;
        Assert.True(ConferenceRules.CanEditPapers(conference));
    }

    [Fact]
    public void SupportsZeroOrSeveralDistinctCoauthors()
    {
        var author = Guid.NewGuid();
        var coauthor = Guid.NewGuid();
        Assert.True(ConferenceRules.HasValidParticipants(author, []));
        Assert.True(ConferenceRules.HasValidParticipants(author, [coauthor, Guid.NewGuid()]));
        Assert.False(ConferenceRules.HasValidParticipants(author, [author]));
        Assert.False(ConferenceRules.HasValidParticipants(author, [coauthor, coauthor]));
    }

    [Fact]
    public void ReceivalDateDefaultsToCreationTimeAndAcceptsAReplacement()
    {
        var now = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);
        var stored = now.AddHours(-1);
        var replacement = new DateTimeOffset(2026, 11, 15, 13, 0, 0, TimeSpan.FromHours(3));
        Assert.Equal(now, ConferenceRules.ReceivedAt(null, null, now));
        Assert.Equal(stored, ConferenceRules.ReceivedAt(null, stored, now));
        Assert.Equal(now.AddHours(-2), ConferenceRules.ReceivedAt(replacement, stored, now));
    }
}
