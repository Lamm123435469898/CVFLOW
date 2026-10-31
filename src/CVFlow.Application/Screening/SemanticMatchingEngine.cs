using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.AI;
using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;

namespace CVFlow.Application.Screening;

public class SemanticMatchingEngine : ISemanticMatchingEngine
{
    private readonly IEmbeddingService _embeddingService;
    private readonly IResumeEmbeddingSimilarityQuery _similarityQuery;

    public SemanticMatchingEngine(
        IEmbeddingService embeddingService,
        IResumeEmbeddingSimilarityQuery similarityQuery)
    {
        _embeddingService = embeddingService;
        _similarityQuery = similarityQuery;
    }

    public async Task<List<RequirementSemanticMatch>> PerformSemanticMatchingAsync(
        Guid resumeId,
        IReadOnlyList<JobRequirement> requirements,
        CancellationToken cancellationToken)
    {
        var duplicates = requirements.GroupBy(r => r.Id).Where(g => g.Count() > 1).ToList();
        if (duplicates.Any())
        {
            throw new ArgumentException($"Duplicate JobRequirement IDs found: {string.Join(", ", duplicates.Select(g => g.Key))}");
        }

        var results = new List<RequirementSemanticMatch>();

        foreach (var req in requirements)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(req.Requirement))
            {
                throw new InvalidOperationException($"Requirement text for JobRequirement {req.Id} is empty or invalid.");
            }

            var queryEmbeddingMemory = await _embeddingService.GenerateEmbeddingAsync(req.Requirement, cancellationToken);
            if (queryEmbeddingMemory.Length != 768)
            {
                throw new InvalidOperationException($"Invalid embedding generated for JobRequirement {req.Id}. Expected dimension 768.");
            }

            var queryEmbedding = queryEmbeddingMemory.ToArray();
            var bestMatch = await _similarityQuery.FindBestMatchAsync(resumeId, queryEmbedding, cancellationToken);
            
            if (bestMatch == null)
            {
                throw new InvalidOperationException($"Resume {resumeId} has no embedding chunks available for semantic matching. System state is inconsistent.");
            }

            float bestSimilarity = 1.0f - (float)bestMatch.CosineDistance;

            results.Add(new RequirementSemanticMatch
            {
                JobRequirementId = req.Id,
                BestSimilarity = bestSimilarity,
                BestResumeChunkIndex = bestMatch.ChunkIndex,
                BestResumeChunkContent = bestMatch.Content
            });
        }

        return results;
    }
}
