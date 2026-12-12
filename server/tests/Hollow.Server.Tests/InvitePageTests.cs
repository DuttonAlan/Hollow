using System.Net;

namespace Hollow.Server.Tests;

public sealed class InvitePageTests(HollowFactory factory) : IClassFixture<HollowFactory>
{
    [Fact]
    public async Task Invite_page_shows_the_code_and_the_download_without_signing_in()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/invite/k7qf m2xa9prt", UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(">K7QF-M2XA-9PRT<", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://github.com/DuttonAlan/Hollow/releases/latest\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("{{", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Invite_page_only_runs_its_own_script_and_keeps_the_code_private()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri("/invite/K7QF-M2XA-9PRT", UriKind.Relative));
        var html = await response.Content.ReadAsStringAsync();

        var csp = Assert.Single(response.Headers.GetValues("Content-Security-Policy"));
        var nonce = csp.Split("'nonce-")[1].Split('\'')[0];
        Assert.Contains($"<script nonce=\"{nonce}\">", html, StringComparison.Ordinal);
        Assert.Equal("no-referrer", Assert.Single(response.Headers.GetValues("Referrer-Policy")));
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Theory]
    [InlineData("K7QF-M2XA-9PR")]
    [InlineData("K7QF-M2XA-9PRTX")]
    [InlineData("K7QF-M2XA-9PR0")]
    [InlineData("<script>alert(1)</script>")]
    public async Task Invite_page_is_not_found_for_codes_this_server_would_never_give_out(string code)
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync(new Uri($"/invite/{Uri.EscapeDataString(code)}", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
