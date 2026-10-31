using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Screening.Models;

public record HardFilterRequirementResult(Guid JobRequirementId, HardFilterStatus Status);
