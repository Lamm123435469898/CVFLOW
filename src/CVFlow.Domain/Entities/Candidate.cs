using System;
using System.Collections.Generic;
using CVFlow.Domain.Enums;

namespace CVFlow.Domain.Entities;

public class CandidateEducation
{
    public string Institution { get; init; } = string.Empty;
    public string? Degree { get; init; }
    public string? FieldOfStudy { get; init; }
    public string? StartDate { get; init; }
    public string? EndDate { get; init; }
}

public class CandidateExperience
{
    public string Company { get; init; } = string.Empty;
    public string? Position { get; init; }
    public string? StartDate { get; init; }
    public string? EndDate { get; init; }
    public string? Description { get; init; }
}

public class Candidate
{
    public Guid Id { get; init; }
    public string FullName { get; set; }
    public string Email { get; set; }
    public string? Phone { get; set; }
    public CandidateStatus Status { get; set; }
    public List<CandidateEducation> Education { get; set; }
    public List<CandidateExperience> Experience { get; set; }
    public List<string> Skills { get; set; }

    public Candidate(Guid id, string fullName, string email)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("FullName is required.");
        if (string.IsNullOrWhiteSpace(email)) throw new ArgumentException("Email is required.");
        
        Id = id;
        FullName = fullName;
        Email = email;
        Status = CandidateStatus.New;
        Education = new List<CandidateEducation>();
        Experience = new List<CandidateExperience>();
        Skills = new List<string>();
    }
}
