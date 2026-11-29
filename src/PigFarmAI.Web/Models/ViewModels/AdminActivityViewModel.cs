namespace PigFarmAI.Web.Models.ViewModels;

public sealed record AdminActivityRow(
    DateTime OccurredUtc, string? UserId, string? Account, string Result,
    string? Device = null, string? Browser = null, string? OperatingSystem = null,
    string? Model = null, int? InputTokens = null, int? OutputTokens = null, int? TotalTokens = null);

public sealed class AdminActivityViewModel
{
    public bool IsAi { get; init; }
    public string? UserId { get; init; }
    public DateOnly? From { get; init; }
    public DateOnly? To { get; init; }
    public string? Result { get; init; }
    public int Page { get; init; }
    public int PageCount { get; init; }
    public int Count { get; init; }
    public int Failed { get; init; }
    public int Succeeded { get; init; }
    public int Pending { get; init; }
    public long InputTokens { get; init; }
    public long OutputTokens { get; init; }
    public long TotalTokens { get; init; }
    public int ReportedUsage { get; init; }
    public IReadOnlyList<AdminActivityRow> Rows { get; init; } = [];
    public IReadOnlyList<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Accounts { get; init; } = [];
}
