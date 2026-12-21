using LeadManagement.Application.Interfaces;
using LeadManagement.Application.Services;
using LeadManagement.Domain.Interfaces;
using LeadManagement.Infrastructure.Data;
using LeadManagement.Infrastructure.Repositories;
using LeadManagement.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LeadManagement.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config)
    {
        var cs = config.GetConnectionString("DefaultConnection");
        services.AddDbContext<AppDbContext>(opt => opt.UseNpgsql(cs));

        services.AddScoped<ILeadRepository, LeadRepository>();
        services.AddScoped<ILeadActivityRepository, LeadActivityRepository>();
        services.AddScoped<ILeadService, LeadService>();

        services.Configure<CompanyEnrichmentOptions>(config.GetSection("Integrations:CompanyEnrichment"));
        services.Configure<OpenAiOptions>(config.GetSection("Integrations:OpenAI"));

        services.AddHttpClient<ICompanyEnrichmentService, CompanyEnrichmentService>((sp, client) =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<CompanyEnrichmentOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(10);
        });

        services.AddHttpClient<IAiInsightsService, OpenAiInsightsService>((sp, client) =>
        {
            var opts = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<OpenAiOptions>>().Value;
            client.BaseAddress = new Uri(opts.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(20);
        });

        return services;
    }
}
