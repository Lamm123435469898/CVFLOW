using System;
using System.Collections.Generic;
using CVFlow.Application.Copilot.Models;
using CVFlow.Application.Copilot.Validation;
using CVFlow.Domain.Enums;
using Xunit;

namespace CVFlow.Application.Tests.Copilot.Validation;

public class CopilotCitationValidatorTests
{
    private readonly ICopilotCitationValidator _sut;
    private readonly CopilotPromptContext _context;
    private readonly Guid _req1Id = Guid.NewGuid();
    private readonly Guid _req2Id = Guid.NewGuid();
    private readonly Guid _req3Id = Guid.NewGuid();

    public CopilotCitationValidatorTests()
    {
        _sut = new CopilotCitationValidator();

        _context = new CopilotPromptContext(
            RunId: Guid.NewGuid(),
            JobId: Guid.NewGuid(),
            RequirementVersion: 1,
            Candidate: new CopilotCandidateContext(Guid.NewGuid(), "Test User", "Resume Text"),
            Requirements: new List<CopilotRequirementContext>
            {
                new CopilotRequirementContext(
                    JobRequirementId: _req1Id,
                    Category: "Skill",
                    RequirementText: "C#",
                    IsHardRequirement: true,
                    EvaluationStatus: HardFilterStatus.Pass,
                    Evidence: new CopilotEvidenceContext(95, "5 years of C# experience", "resume.pdf")
                ),
                new CopilotRequirementContext(
                    JobRequirementId: _req2Id,
                    Category: "Skill",
                    RequirementText: "Python",
                    IsHardRequirement: false,
                    EvaluationStatus: HardFilterStatus.Unknown,
                    Evidence: null
                ),
                new CopilotRequirementContext(
                    JobRequirementId: _req3Id,
                    Category: "Skill",
                    RequirementText: "SQL",
                    IsHardRequirement: true,
                    EvaluationStatus: HardFilterStatus.Pass,
                    Evidence: new CopilotEvidenceContext(85, "Extensive relational database SQL optimization experience", "database_cert.pdf")
                )
            }
        );
    }

    [Fact]
    public void ValidateCitation_WithValidCatalogEntry_ReturnsValid()
    {
        // Valid quote: case-insensitive substring of server-controlled evidence text
        var result = _sut.ValidateCitation(_context, _req1Id, "C# experience", "resume.pdf");

        Assert.True(result.IsValid);
        Assert.Equal(_req1Id, result.ValidatedJobRequirementId);
        Assert.Equal("C# experience", result.ValidatedQuote);
        Assert.Equal("resume.pdf", result.ValidatedSourceReference);
    }

    [Fact]
    public void ResumeQuote_CanSupportSkillNotInScreeningExcerpt()
    {
        var context = _context with { Candidate = _context.Candidate with {
            ResumeText = "Skills: C#, PostgreSQL. Built ASP.NET Core APIs." } };
        var result = _sut.ValidateCitation(context, _req2Id, "Skills: C#, PostgreSQL", "candidate-resume");
        Assert.True(result.IsValid); // This requirement has no recorded screening evidence.
        Assert.Equal("candidate-resume", result.ValidatedSourceReference);
        Assert.Equal(_req2Id, result.ValidatedJobRequirementId);
    }

    [Theory]
    [InlineData("Different candidate has C# experience")]
    [InlineData("C#")]
    [InlineData("")]
    [InlineData(null)]
    public void ResumeQuote_RejectsUnmatchedOrUnsubstantiatedQuote(string? quote)
    {
        Assert.False(_sut.ValidateCitation(_context, _req1Id, quote, "candidate-resume").IsValid);
    }

    [Fact]
    public void ResumeQuote_CannotBypassHistoricalRequirementIdentity()
    {
        Assert.False(_sut.ValidateCitation(_context, Guid.NewGuid(), "Resume Text", "candidate-resume").IsValid);
        Assert.False(_sut.ValidateCitation(_context, _req1Id, "Resume Text", "candidate-resume:other-id").IsValid);
    }

    [Fact]
    public void ValidateCitation_WithNullCitationQuote_ReturnsValid()
    {
        // Null citation quote represents referencing the requirement without an attached quote
        var result = _sut.ValidateCitation(_context, _req1Id, null, "resume.pdf");

        Assert.True(result.IsValid);
        Assert.Equal(_req1Id, result.ValidatedJobRequirementId);
        Assert.Null(result.ValidatedQuote);
        Assert.Equal("resume.pdf", result.ValidatedSourceReference);
    }

    [Fact]
    public void ValidateCitation_WithEmptyCitationQuote_ReturnsInvalid()
    {
        var result = _sut.ValidateCitation(_context, _req1Id, "", "resume.pdf");

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("empty or whitespace", result.ErrorMessage);
    }

    [Fact]
    public void ValidateCitation_WithWhitespaceOnlyCitationQuote_ReturnsInvalid()
    {
        var result = _sut.ValidateCitation(_context, _req1Id, "   ", "resume.pdf");

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("empty or whitespace", result.ErrorMessage);
    }

    [Theory]
    [InlineData("C#")]
    [InlineData("SQL")]
    [InlineData("four")]
    public void ValidateCitation_WithQuoteShorterThanFiveCharacters_ReturnsInvalid(string shortQuote)
    {
        var result = _sut.ValidateCitation(_context, _req1Id, shortQuote, "resume.pdf");

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("too short", result.ErrorMessage);
    }

    [Fact]
    public void ValidateCitation_WithFabricatedQuote_ReturnsInvalid()
    {
        var result = _sut.ValidateCitation(_context, _req1Id, "10 years of Java experience", "resume.pdf");

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("not a valid substring", result.ErrorMessage);
    }

    [Fact]
    public void ValidateCitation_WithForeignJobRequirementId_ReturnsInvalid()
    {
        var result = _sut.ValidateCitation(_context, Guid.NewGuid(), "C# experience", "resume.pdf");

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("does not belong to the historical context", result.ErrorMessage);
    }

    [Fact]
    public void ValidateCitation_WithForeignSourceReference_ReturnsInvalid()
    {
        var result = _sut.ValidateCitation(_context, _req1Id, "C# experience", "other_resume.pdf");

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("does not match the approved source", result.ErrorMessage);
    }

    [Fact]
    public void ValidateCitation_WithMissingEvidence_AndProvidedQuote_ReturnsInvalid()
    {
        var result = _sut.ValidateCitation(_context, _req2Id, "I know Python", null);

        Assert.False(result.IsValid);
        Assert.NotNull(result.ErrorMessage);
        Assert.Contains("no evidence text exists", result.ErrorMessage);
    }
    
    [Fact]
    public void ValidateCitation_WithMissingEvidence_AndNoQuote_ReturnsValid()
    {
        var result = _sut.ValidateCitation(_context, _req2Id, null, null);

        Assert.True(result.IsValid);
        Assert.Equal(_req2Id, result.ValidatedJobRequirementId);
        Assert.Null(result.ValidatedQuote);
        Assert.Null(result.ValidatedSourceReference);
    }

    [Fact]
    public void ValidateCitation_WithCitationFieldsFromDifferentEvidenceEntries_RejectsContamination()
    {
        // Case A: Req 1's ID & Req 1's source, but quote taken from Req 3's evidence
        var mixedQuoteResult = _sut.ValidateCitation(_context, _req1Id, "SQL optimization", "resume.pdf");
        Assert.False(mixedQuoteResult.IsValid);
        Assert.NotNull(mixedQuoteResult.ErrorMessage);
        Assert.Contains("not a valid substring", mixedQuoteResult.ErrorMessage);

        // Case B: Req 1's ID & Req 1's quote, but source taken from Req 3's evidence
        var mixedSourceResult = _sut.ValidateCitation(_context, _req1Id, "C# experience", "database_cert.pdf");
        Assert.False(mixedSourceResult.IsValid);
        Assert.NotNull(mixedSourceResult.ErrorMessage);
        Assert.Contains("does not match the approved source", mixedSourceResult.ErrorMessage);

        // Case C: Req 3's ID & Req 3's source, but quote taken from Req 1's evidence
        var crossReqResult = _sut.ValidateCitation(_context, _req3Id, "C# experience", "database_cert.pdf");
        Assert.False(crossReqResult.IsValid);
        Assert.NotNull(crossReqResult.ErrorMessage);
        Assert.Contains("not a valid substring", crossReqResult.ErrorMessage);
    }
}
