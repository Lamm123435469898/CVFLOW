using System;

namespace CVFlow.Api.Models.Interviews;

public class SelectSlotResponse
{
    public Guid SelectedSlotId { get; set; }
    public string Message { get; set; } = string.Empty;
}
