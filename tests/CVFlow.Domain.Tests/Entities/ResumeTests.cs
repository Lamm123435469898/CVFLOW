using System;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using Xunit;

namespace CVFlow.Domain.Tests.Entities;

public class ResumeTests
{
    [Fact]
    public void Resume_CanBeCreated_WithNullCandidateId()
    {
        // Act
        var resume = new Resume(Guid.NewGuid(), Guid.NewGuid(), null, "test.pdf", "key", "hash");

        // Assert
        Assert.Null(resume.CandidateId);
        Assert.Equal("test.pdf", resume.FileName);
        Assert.Equal(ResumeParsingStatus.Pending, resume.ParsingStatus);
    }
}
