using CVFlow.Application.AI;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using CVFlow.Domain.Enums;
using CVFlow.Domain.ValueObjects;

namespace CVFlow.Application.Marketplace;

public sealed class PrivateCvEvaluator : IPrivateCvEvaluator
{
    private readonly IAIService ai;
    private readonly IEmbeddingService embedding;
    private readonly IResumeTextChunker chunker;
    private readonly IHardFilterEngine hardFilter;
    private readonly ICandidateScoringEngine scoring;
    public PrivateCvEvaluator(IAIService ai, IEmbeddingService embedding, IResumeTextChunker chunker,
        IHardFilterEngine hardFilter, ICandidateScoringEngine scoring)
    { this.ai = ai; this.embedding = embedding; this.chunker = chunker; this.hardFilter = hardFilter; this.scoring = scoring; }
    public async Task<CvCheckResult> EvaluateAsync(string text, PublicJob job, CancellationToken ct)
    {
        var chunks = chunker.ChunkText(text);
        if (job.Requirements.Count is < 1 or > CVFlow.Application.Jobs.RecruitmentInputLimits.MaxRequirements || chunks.Count is < 1 or > ResumeTextChunker.MaxChunks)
            throw new MarketplaceException(400, "MVP hỗ trợ tối đa 20 tiêu chí và 16 đoạn CV; không cắt bỏ nội dung âm thầm.");
        try
        {
            CVFlow.Application.Jobs.RecruitmentInputLimits.Requirements(job.Requirements.Select(r =>
                ((string?)r.Category, (string?)r.Requirement, r.RuleValue)));
        }
        catch (CVFlow.Application.Exceptions.RecruitmentInputException ex)
        { throw new MarketplaceException(400, ex.Message); }
        var profile = await ai.ExtractCandidateProfileAsync(text, ct);
        var candidate = new Candidate(Guid.NewGuid(), profile.FullName, profile.Email)
        { Skills = profile.Skills.ToList(), Education = profile.Education.ToList(), Experience = profile.Experience.ToList() };
        var requirements = job.Requirements.Select(r => {
            var entity = new JobRequirement(r.Id, job.Id, r.Category, r.Requirement, job.RequirementVersion);
            entity.SetConfiguration(r.IsHardRequirement, r.RuleType == null ? null :
                new EvaluationRule(r.RuleType, r.RuleOperator!, r.RuleValue!));
            return entity;
        }).ToList();
        var hard = hardFilter.Evaluate(candidate, requirements);
        var vectors = new List<ReadOnlyMemory<float>>();
        if (hard.AggregateStatus != HardFilterStatus.Fail)
            foreach (var chunk in chunks) vectors.Add(await embedding.GenerateEmbeddingAsync(chunk, ct));
        var feedback = new List<RequirementFeedback>();
        var evidence = new List<MatchEvidence>();
        foreach (var req in requirements)
        {
            var status = hard.RequirementResults.FirstOrDefault(r => r.JobRequirementId == req.Id)?.Status.ToString() ?? "NotApplicable";
            if (hard.AggregateStatus == HardFilterStatus.Fail)
            { feedback.Add(new(req.Id, req.Requirement, status, null, null)); continue; }
            var vector = await embedding.GenerateEmbeddingAsync(req.Requirement, ct);
            var matches = vectors.Select((v, i) => (Similarity: Cosine(v.Span, vector.Span), Index: i))
                .OrderByDescending(x => x.Similarity).ThenBy(x => x.Index).First();
            var match = new MatchEvidence(Guid.NewGuid(), Guid.NewGuid(), req.Id, matches.Similarity,
                chunks[matches.Index], "private-cv:chunk:" + matches.Index);
            match.SetScore(scoring.CalculateEvidenceScore(matches.Similarity));
            evidence.Add(match);
            feedback.Add(new(req.Id, req.Requirement, status, match.Score, chunks[matches.Index]));
        }
        return new(hard.AggregateStatus.ToString(), scoring.CalculateOverallScore(hard.AggregateStatus, evidence, requirements.Count), feedback);
    }
    private static double Cosine(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        if (a.Length != 768 || b.Length != 768) throw new MarketplaceException(502, "Embedding không đúng 768 chiều.");
        double dot = 0, aa = 0, bb = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (!float.IsFinite(a[i]) || !float.IsFinite(b[i])) throw new MarketplaceException(502, "Embedding không hợp lệ.");
            dot += (double)a[i] * b[i]; aa += (double)a[i] * a[i]; bb += (double)b[i] * b[i];
        }
        if (aa == 0 || bb == 0) throw new MarketplaceException(502, "Embedding rỗng.");
        return Math.Clamp(dot / Math.Sqrt(aa * bb), -1, 1);
    }
}
