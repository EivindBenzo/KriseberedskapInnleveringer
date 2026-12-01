using HeimevernetInnlevering1.Models;
using Xunit;

namespace MariaDbIntegrationTests;

/// <summary>Pure unit tests: no database, no web host.</summary>
public class DomainUnitTests
{
    [Fact]
    public void Coordinate_DistanceKmTo_MatchesKnownDistance()
    {
        var oslo = new Coordinate(59.9139, 10.7522);
        var bergen = new Coordinate(60.3913, 5.3221);

        Assert.InRange(oslo.DistanceKmTo(bergen), 300, 310);
        Assert.Equal(0, oslo.DistanceKmTo(oslo), 6);
    }

    [Theory]
    [InlineData("58.14670, 7.99560", true)]
    [InlineData("Kristiansand", false)]
    [InlineData("1,2,3", false)]
    public void Coordinate_TryParse_OnlyAcceptsLatitudeAndLongitude(string text, bool expected)
    {
        Assert.Equal(expected, Coordinate.TryParse(text, out _));
    }

    [Fact]
    public void Coordinate_IsValid_RejectsOutOfRange()
    {
        Assert.True(new Coordinate(58, 8).IsValid);
        Assert.False(new Coordinate(91, 8).IsValid);
        Assert.False(new Coordinate(58, 181).IsValid);
    }

    [Theory]
    [InlineData(ResourceStatus.Available)]
    [InlineData(ResourceStatus.Returned)]
    public void EnumDbValue_IsStable(ResourceStatus status)
    {
        Assert.False(string.IsNullOrWhiteSpace(status.DbValue()));
        Assert.NotEqual(status.DbValue(), ResourceStatus.Assigned.DbValue());
    }

    [Fact]
    public void EnumFromDb_UnknownAuditActionFallsBackToOther_ButOtherEnumsStillReject()
    {
        Assert.Equal(AuditAction.Other, EnumMetadata<AuditAction>.FromDb("EnGammelHandling"));
        Assert.Throws<InvalidOperationException>(() => EnumMetadata<ResourceStatus>.FromDb("finnes ikke"));
    }

    [Fact]
    public void NorwegianTime_ConvertsUnspecifiedTimeFromOsloToUtc()
    {
        var summer = HeimevernetInnlevering1.Services.NorwegianTime.ToUtc(new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Unspecified));
        var winter = HeimevernetInnlevering1.Services.NorwegianTime.ToUtc(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Unspecified));
        Assert.Equal(10, summer.Hour);
        Assert.Equal(11, winter.Hour);
    }

    [Fact]
    public void Eligibility_RespectsAvailabilityPeriod()
    {
        var now = new DateTime(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);
        var today = DateOnly.FromDateTime(now);
        var resource = new Ressurs { Status = ResourceStatus.Available, Antall = 1, TilgjengeligFra = today.AddDays(-1) };
        Assert.True(WorkflowEligibility.IsWithinAvailabilityPeriod(resource, now));

        resource.TilgjengeligFra = today.AddDays(1);
        Assert.False(WorkflowEligibility.IsWithinAvailabilityPeriod(resource, now));

        resource.TilgjengeligFra = today.AddDays(-10);
        resource.TilgjengeligTil = today.AddDays(-1);
        Assert.False(WorkflowEligibility.IsWithinAvailabilityPeriod(resource, now));
    }
}
