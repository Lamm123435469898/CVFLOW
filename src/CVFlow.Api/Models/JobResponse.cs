using System;

namespace CVFlow.Api.Models;

public sealed class JobResponse
{
    public Guid Id { get; init; }
    public string Title { get; init; } = default!;
    public string? Department { get; init; }
    public string? Description { get; init; }
    public string Status { get; init; } = default!;
}
