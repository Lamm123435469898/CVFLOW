using System;

namespace CVFlow.Domain.Enums;

public enum InterviewOutboxStatus
{
    Pending,
    Processing,
    Succeeded,
    Failed,
    Uncertain
}
