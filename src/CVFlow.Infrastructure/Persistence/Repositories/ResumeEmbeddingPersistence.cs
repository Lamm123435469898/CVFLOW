using CVFlow.Application.Interfaces;
using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace CVFlow.Infrastructure.Persistence.Repositories;

public class ResumeEmbeddingPersistence : IResumeEmbeddingPersistence
{
    private readonly CVFlowDbContext _context;

    public ResumeEmbeddingPersistence(CVFlowDbContext context)
    {
        _context = context;
    }

    public async Task ReplaceEmbeddingsAsync(Guid resumeId, IReadOnlyList<ResumeEmbedding> embeddings, CancellationToken cancellationToken)
    {
        // Begin transaction to ensure atomic replacement
        using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        
        // Atomically delete existing embeddings for this resume
        await _context.ResumeEmbeddings
            .Where(e => e.ResumeId == resumeId)
            .ExecuteDeleteAsync(cancellationToken);
            
        // Insert new embeddings
        await _context.ResumeEmbeddings.AddRangeAsync(embeddings, cancellationToken);
        
        await _context.SaveChangesAsync(cancellationToken);
        
        await transaction.CommitAsync(cancellationToken);
    }
}
