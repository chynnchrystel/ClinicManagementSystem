using System.Net;
using ClinicManagementSystem.Tests.Infrastructure;

namespace ClinicManagementSystem.Tests.Integration;

/// <summary>Each test class gets its own app instance, so these limits start from zero.</summary>
public class RateLimitTests : IClassFixture<ClinicWebApplicationFactory>
{
    private readonly ClinicWebApplicationFactory _factory;
    public RateLimitTests(ClinicWebApplicationFactory factory) => _factory = factory;

    [Fact(DisplayName = "TC-SEC-01 The public contact form is rate limited")]
    public async Task ContactForm_IsRateLimited()
    {
        var client = _factory.CreateBrowserClient();
        HttpResponseMessage? last = null;
        for (var i = 1; i <= 6; i++)
        {
            last = await client.PostFormAsync("/Contact", new Dictionary<string, string>
            {
                ["Name"] = "Spam Tester", ["Email"] = "spam@mail.example",
                ["Subject"] = $"Message {i}", ["Message"] = "Checking the contact form rate limit."
            }, tokenPage: "/Contact");
            if (i <= 5) Assert.True(last.IsRedirectTo("/Contact"), $"Message {i}: {last.StatusCode}");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, last!.StatusCode);
        Assert.Contains("Too many requests", await last.Content.ReadAsStringAsync());
    }
}
