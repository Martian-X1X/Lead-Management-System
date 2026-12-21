using LeadManagement.Application.Interfaces;
using LeadManagement.Domain.Entities;
using LeadManagement.Domain.Enums;
using LeadManagement.Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace LeadManagement.UnitTests;

public class IntegrationServiceTests
{
    [Fact]
    public async Task AiService_NoApiKey_UsesFallbackAndCategorizes()
    {
        var http = new HttpClient(new FakeHandler()) { BaseAddress = new Uri("https://api.openai.com/v1/") };
        var svc = new OpenAiInsightsService(http, Options.Create(new OpenAiOptions { ApiKey = "" }), NullLogger<OpenAiInsightsService>.Instance);
        var lead = new Lead { FullName = "Jane Doe", Company = "Acme", Status = LeadStatus.Qualified, Source = LeadSource.Referral, EstimatedValue = 15000, Message = "Need pricing and demo ASAP" };

        var result = await svc.AnalyzeLeadAsync(lead);

        Assert.Equal("local-fallback", result.Provider);
        Assert.Equal(LeadCategory.Hot, result.Category);
        Assert.InRange(result.Score, 0, 100);
        Assert.False(string.IsNullOrWhiteSpace(result.Summary));
        Assert.False(string.IsNullOrWhiteSpace(result.RecommendedNextAction));
    }

    [Fact]
    public async Task EnrichmentService_InvalidDomain_Throws()
    {
        var http = new HttpClient(new FakeHandler()) { BaseAddress = new Uri("https://companyenrichment.abstractapi.com/v1/") };
        var svc = new CompanyEnrichmentService(http, Options.Create(new CompanyEnrichmentOptions { ApiKey = "x" }), NullLogger<CompanyEnrichmentService>.Instance);

        await Assert.ThrowsAsync<ArgumentException>(() => svc.EnrichByDomainAsync("not a domain"));
    }

    [Fact]
    public async Task EnrichmentService_MissingApiKey_ThrowsSafeError()
    {
        var http = new HttpClient(new FakeHandler()) { BaseAddress = new Uri("https://companyenrichment.abstractapi.com/v1/") };
        var svc = new CompanyEnrichmentService(http, Options.Create(new CompanyEnrichmentOptions { ApiKey = "" }), NullLogger<CompanyEnrichmentService>.Instance);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.EnrichByDomainAsync("example.com"));
        Assert.Contains("not configured", ex.Message);
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.InternalServerError));
    }
}
