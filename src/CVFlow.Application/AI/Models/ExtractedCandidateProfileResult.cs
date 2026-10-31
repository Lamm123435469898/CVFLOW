using System.Collections.Generic;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.AI.Models;

public class ExtractedCandidateProfileResult
{
    public string FullName { get; }
    public string Email { get; }
    public string? Phone { get; }
    public IReadOnlyList<CandidateEducation> Education { get; }
    public IReadOnlyList<CandidateExperience> Experience { get; }
    public IReadOnlyList<string> Skills { get; }

    public ExtractedCandidateProfileResult(
        string fullName,
        string email,
        string? phone,
        IReadOnlyList<CandidateEducation> education,
        IReadOnlyList<CandidateExperience> experience,
        IReadOnlyList<string> skills)
    {
        FullName = fullName;
        Email = email;
        Phone = phone;
        Education = education ?? new List<CandidateEducation>();
        Experience = experience ?? new List<CandidateExperience>();
        Skills = skills ?? new List<string>();
    }
}
