using System;

namespace CVFlow.Application.Screening.Models;

public class StartScreeningResult
{
    public Guid ScreeningRunId { get; init; }
    public string Status { get; init; } = string.Empty;
}
