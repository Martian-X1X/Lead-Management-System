using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using LeadManagement.Api.Middleware;
using LeadManagement.Infrastructure;
using LeadManagement.Infrastructure.Data;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration);

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? new[] { "http://localhost:5173" };
builder.Services.AddCors(options =>
{
    options.AddPolicy("frontend", p =>
        p.WithOrigins(allowedOrigins)
         .AllowAnyHeader()
         .AllowAnyMethod());
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("api", o =>
    {
        o.PermitLimit = 100;
        o.Window = TimeSpan.FromMinutes(1);
        o.QueueLimit = 0;
    });
});

var app = builder.Build();

app.UseMiddleware<ApiExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.Use(async (context, next) =>
{
    const string header = "X-Correlation-Id";
    var correlationId = context.Request.Headers.TryGetValue(header, out var v) && !string.IsNullOrWhiteSpace(v)
        ? v.ToString()
        : Guid.NewGuid().ToString("N");
    context.Items[header] = correlationId;
    context.Response.Headers[header] = correlationId;
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

app.UseCors("frontend");
app.UseRateLimiter();

app.MapGet("/health", async (LeadManagement.Infrastructure.Data.AppDbContext db) =>
{
    var canConnect = await db.Database.CanConnectAsync();
    return canConnect
        ? Results.Ok(new { status = "healthy", database = "connected", timeUtc = DateTime.UtcNow })
        : Results.Json(new { status = "degraded", database = "unreachable", timeUtc = DateTime.UtcNow }, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.MapControllers().RequireRateLimiting("api");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // For this assessment we use EnsureCreated for simple one-command startup.
    // For production evolution, switch to EF Core migrations.
    await db.Database.EnsureCreatedAsync();

    if (app.Environment.IsDevelopment() && !await db.Leads.AnyAsync())
    {
        db.Leads.AddRange(
            new LeadManagement.Domain.Entities.Lead
            {
                FullName = "Ava Patel",
                Email = "ava.patel@example.com",
                Company = "Northwind Trading",
                Phone = "+1-555-0101",
                Source = LeadManagement.Domain.Enums.LeadSource.Referral,
                Status = LeadManagement.Domain.Enums.LeadStatus.Qualified,
                EstimatedValue = 12000,
                Message = "Interested in annual plan. Asked for security overview and pricing.",
                AiCategory = LeadManagement.Domain.Enums.LeadCategory.Hot,
                AiScore = 82,
                AiSummary = "Referral lead from Northwind Trading asking about annual plan, security, and pricing.",
                AiRecommendedNextAction = "Contact within 24 hours and book a discovery call."
            },
            new LeadManagement.Domain.Entities.Lead
            {
                FullName = "Marcus Lee",
                Email = "marcus.lee@contoso.com",
                Company = "Contoso",
                Phone = "+1-555-0102",
                Source = LeadManagement.Domain.Enums.LeadSource.Website,
                Status = LeadManagement.Domain.Enums.LeadStatus.New,
                EstimatedValue = 3500,
                Message = "Inbound demo request from website form.",
                AiCategory = LeadManagement.Domain.Enums.LeadCategory.Warm,
                AiScore = 58,
                AiSummary = "New website inbound demo request from Contoso with moderate deal size.",
                AiRecommendedNextAction = "Send a tailored follow-up and qualify budget/timeline."
            },
            new LeadManagement.Domain.Entities.Lead
            {
                FullName = "Sara Khan",
                Email = "sara.khan@fabrikam.io",
                Company = "Fabrikam",
                Phone = "+1-555-0103",
                Source = LeadManagement.Domain.Enums.LeadSource.LinkedIn,
                Status = LeadManagement.Domain.Enums.LeadStatus.Contacted,
                EstimatedValue = 2500,
                Message = "Just browsing and asked for general info.",
                AiCategory = LeadManagement.Domain.Enums.LeadCategory.Cold,
                AiScore = 28,
                AiSummary = "LinkedIn lead from Fabrikam with low buying intent and general inquiry.",
                AiRecommendedNextAction = "Nurture with helpful info and recheck interest later."
            }
        );
        await db.SaveChangesAsync();
    }
}

app.Run();

public partial class Program { }



