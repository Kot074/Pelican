using Pelican.Proxy.PelicanData;
using Xunit;

namespace Pelican.Proxy.Tests;

public sealed class ConferencePricingTests
{
    [Fact]
    public void EmptyCostsAndCopiesAreZero()
    {
        Assert.Equal(new ConferenceAmounts(0m, 0m, 0m), ConferencePricing.Calculate(new Dictionary<string, decimal>(), []));
    }

    [Fact]
    public void CalculatesProductServicesAndCopiesThenRoundsTotal()
    {
        var costs = new Dictionary<string, decimal>
        {
            ["payment1"] = 1.005m, ["payment2"] = 3m, ["certificate"] = 2m, ["shipping"] = 4m, ["coauthorParticipation"] = 5m
        };

        Assert.Equal(new ConferenceAmounts(3.015m, 3m, 17.02m), ConferencePricing.Calculate(costs, [1m, 2m]));
    }
}

public sealed class ConferenceRulesTests
{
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
