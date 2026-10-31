using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Application.Jobs.Models;

public record JobResult(Guid Id, string Title, string? Department, string? Description, JobStatus Status);
