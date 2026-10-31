using System;
using CVFlow.Domain.Entities;
using Xunit;

namespace CVFlow.Domain.Tests.Entities;

public class CandidateTests
{
    [Fact]
    public void Constructor_SetsPropertiesAndDefaults()
    {
        var id = Guid.NewGuid();
        var candidate = new Candidate(id, "John Doe", "john@example.com");

        Assert.Equal(id, candidate.Id);
        Assert.Equal("John Doe", candidate.FullName);
        Assert.Equal("john@example.com", candidate.Email);
        Assert.Equal(Enums.CandidateStatus.New, candidate.Status);
        Assert.NotNull(candidate.Education);
        Assert.Empty(candidate.Education);
        Assert.NotNull(candidate.Experience);
        Assert.Empty(candidate.Experience);
        Assert.NotNull(candidate.Skills);
        Assert.Empty(candidate.Skills);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_EmptyFullName_ThrowsArgumentException(string fullName)
    {
        Assert.Throws<ArgumentException>(() => new Candidate(Guid.NewGuid(), fullName, "john@example.com"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_EmptyEmail_ThrowsArgumentException(string email)
    {
        Assert.Throws<ArgumentException>(() => new Candidate(Guid.NewGuid(), "John Doe", email));
    }
}
