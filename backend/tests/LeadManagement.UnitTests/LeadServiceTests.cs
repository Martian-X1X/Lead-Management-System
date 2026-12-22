using LeadManagement.Application.Interfaces;
using LeadManagement.Application.Services;
using LeadManagement.Domain.Entities;
using LeadManagement.Domain.Enums;
using LeadManagement.Domain.Interfaces;
using Moq;
using Xunit;

namespace LeadManagement.UnitTests;

public class LeadServiceTests
{
    private readonly Mock<ILeadRepository> _repo = new();
    private readonly Mock<ILeadActivityRepository> _activities = new();
    private readonly Mock<IAiInsightsService> _ai = new();
    private readonly LeadService _service;

    public LeadServiceTests()
    {
        _ai.Setup(a => a.AnalyzeLeadAsync(It.IsAny<Lead>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AiInsightResult("summary", "next", LeadCategory.Warm, 55, "local-fallback"));
        _service = new LeadService(_repo.Object, _activities.Object, _ai.Object);
    }

    [Fact]
    public async Task CreateLeadAsync_ValidRequest_CreatesLeadAndRunsAi()
    {
        _repo.Setup(r => r.EmailExistsAsync("jane@example.com", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        _repo.Setup(r => r.AddAsync(It.IsAny<Lead>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Lead l, CancellationToken _) => l);

        var result = await _service.CreateLeadAsync(new(
            "Jane Doe",
            "JANE@example.com",
            "Acme",
            null,
            "Need pricing",
            LeadSource.Website,
            LeadStatus.New,
            5000
        ));

        Assert.Equal("jane@example.com", result.Email);
        Assert.Equal(LeadCategory.Warm, result.AiCategory);
        _repo.Verify(r => r.AddAsync(It.Is<Lead>(l => l.Email == "jane@example.com"), It.IsAny<CancellationToken>()), Times.Once);
        _ai.Verify(a => a.AnalyzeLeadAsync(It.IsAny<Lead>(), It.IsAny<CancellationToken>()), Times.Once);
        _activities.Verify(a => a.AddAsync(It.Is<LeadActivity>(x => x.Type == "ai"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateLeadAsync_InvalidEmail_Throws()
    {
        var ex = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateLeadAsync(new(
            "Jane Doe", "not-an-email", null, null, null, LeadSource.Website, LeadStatus.New, null)));

        Assert.Contains("valid email", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CreateLeadAsync_DuplicateEmail_Throws()
    {
        _repo.Setup(r => r.EmailExistsAsync("jane@example.com", null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateLeadAsync(new(
            "Jane Doe", "jane@example.com", null, null, null, LeadSource.Website, LeadStatus.New, null)));
    }

    [Fact]
    public async Task CreateLeadAsync_UndefinedSourceOrStatus_Throws()
    {
        var invalidSource = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateLeadAsync(new(
            "Jane Doe", "jane@example.com", null, null, null, (LeadSource)99, LeadStatus.New, null)));
        Assert.Contains("source", invalidSource.Message, StringComparison.OrdinalIgnoreCase);

        var invalidStatus = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateLeadAsync(new(
            "Jane Doe", "jane@example.com", null, null, null, LeadSource.Website, (LeadStatus)99, null)));
        Assert.Contains("status", invalidStatus.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UpdateLeadAsync_StatusChange_WritesStatusActivity()
    {
        var existing = new Lead { Id = Guid.NewGuid(), FullName = "Jane", Email = "jane@example.com", Status = LeadStatus.New };
        _repo.Setup(r => r.GetByIdAsync(existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(existing);
        _repo.Setup(r => r.EmailExistsAsync("jane@example.com", existing.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var updated = await _service.UpdateLeadAsync(existing.Id, new(
            "Jane", "jane@example.com", null, null, "msg", LeadSource.Website, LeadStatus.Qualified, 1000));

        Assert.NotNull(updated);
        Assert.Equal(LeadStatus.Qualified, updated!.Status);
        _activities.Verify(a => a.AddAsync(It.Is<LeadActivity>(x => x.Type == "status_change" && x.Message.Contains("Qualified")), It.IsAny<CancellationToken>()), Times.Once);
    }
}
