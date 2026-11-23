using NEngine.Host.CombatReplay;
using NEngine.Rules.Eve.Combat;
using Xunit;

namespace NEngine.Engine.Tests;

public sealed class DirectionalContactsTests
{
    [Fact]
    public async Task Query_filters_the_published_contacts_in_order_and_includes_boundaries()
    {
        var session = Open();
        try
        {
            var before = session.Frames(0, 0);
            var observation = ReplayJson.Bytes(session.Observe("red"));
            var recordBytes = session.RecordBytes;
            Assert.Equal(new[] { "apex", "cone-edge", "range-edge" },
                session.DirectionalContacts("red", 0, "observer", new(3, 0, 0), 5, 90));
            Assert.Equal(new[] { "apex", "range-edge" },
                session.DirectionalContacts("red", 0, "observer", new(double.Epsilon, 0, 0), 5, 0));
            Assert.Equal(new[] { "apex", "behind", "cone-edge", "outside", "range-edge" },
                session.DirectionalContacts("red", 0, "observer", new(1, 0, 0), 5, 360));
            Assert.Equal("apex", Assert.Single(
                session.DirectionalContacts("red", 0, "observer", new(1, 0, 0), 0, 90)));
            Assert.Equal(0, session.Revision);
            Assert.Equal(recordBytes, session.RecordBytes);
            Assert.Equal(ReplayJson.Bytes(before), ReplayJson.Bytes(session.Frames(0, 0)));
            Assert.Equal(observation, ReplayJson.Bytes(session.Observe("red")));
        }
        finally { await session.CloseAsync(); }
    }

    [Theory]
    [InlineData(0, 5, 90, "direction")]
    [InlineData(double.PositiveInfinity, 5, 90, "direction")]
    [InlineData(1, double.NaN, 90, "rangeMetres")]
    [InlineData(1, -1, 90, "rangeMetres")]
    [InlineData(1, 5, -1, "coneDegrees")]
    [InlineData(1, 5, 361, "coneDegrees")]
    public async Task Invalid_geometry_is_rejected(double x, double range, double angle, string path)
    {
        var session = Open();
        try
        {
            var fault = Assert.Throws<ScenarioFault>(() =>
                session.DirectionalContacts("red", 0, "observer", new(x, 0, 0), range, angle));
            Assert.Equal(("INVALID_INPUT", path), (fault.Code, fault.Path));
        }
        finally { await session.CloseAsync(); }
    }

    [Fact]
    public async Task Query_requires_the_current_tick_and_an_owned_observer()
    {
        var session = Open();
        try
        {
            session.Step("step", 0);
            Assert.Equal("tick", Assert.Throws<ScenarioFault>(() =>
                session.DirectionalContacts("red", 0, "observer", new(1, 0, 0), 5, 90)).Path);
            Assert.Equal("observerId", Assert.Throws<ScenarioFault>(() =>
                session.DirectionalContacts("red", 1, "range-edge", new(1, 0, 0), 5, 90)).Path);
            Assert.Equal(1, session.Revision);
        }
        finally { await session.CloseAsync(); }
    }

    private static CombatReplaySession Open()
    {
        var fit = CombatReplaySessionTests.Fit("[Rifter, sandbox]");
        var rows = new (string Id, string Team, int X, int Y)[]
        {
            ("observer", "red", 10, 0), ("range-edge", "blue", 15, 0), ("cone-edge", "blue", 13, 3),
            ("behind", "blue", 9, 0), ("apex", "blue", 10, 0), ("outside", "blue", 13, 4),
            ("far", "blue", 16, 0), ("hidden", "blue", 12, -2),
        };
        return CombatReplaySession.Open(Shared.Data, new(17, 5, [new("red", "Red", "#c44"),
            new("blue", "Blue", "#44c")], rows.Select(row => new ScenarioShip(row.Id, row.Team, row.Id, fit)).ToArray(),
            Setup: string.Concat(rows.Select(row => FormattableString.Invariant(
                $"setup.place('{row.Id}',[{row.X},{row.Y},0],[0,0,0]);"))),
            Grids: [new("near", new(8, -1, -6), new(18, 6, 6)), new("far", new(8, -6, -6), new(18, -1, 6))]));
    }
}
