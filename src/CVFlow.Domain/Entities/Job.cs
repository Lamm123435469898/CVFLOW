using System;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class Job
{
    public Guid Id { get; init; }
    public Guid? CreatedBy { get; init; }
    public string Title { get; set; }
    public string? Department { get; set; }
    public string? Description { get; set; }
    public JobStatus Status { get; set; }

    public Job(Guid id, string title)
    {
        Id = id;
        Title = title;
        Status = JobStatus.Draft;
    }
}
