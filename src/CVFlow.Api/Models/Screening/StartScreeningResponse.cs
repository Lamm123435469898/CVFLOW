using System;

namespace CVFlow.Api.Models.Screening;

public class StartScreeningResponse
{
    public Guid ScreeningRunId { get; set; }
    public string Status { get; set; } = string.Empty;
}
