using System.Net;

namespace Hollow.Server.Tests;

public sealed class HealthTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Health_returns_ok_without_database()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/health", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
