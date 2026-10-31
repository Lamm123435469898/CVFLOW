using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CVFlow.Application.Interfaces;
using CVFlow.Application.Screening;
using CVFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Pgvector.EntityFrameworkCore;

namespace CVFlow.Infrastructure.Persistence.Queries;

public class ResumeEmbeddingSimilarityQuery : IResumeEmbeddingSimilarityQuery
{
    private readonly CVFlowDbContext _dbContext;

    public ResumeEmbeddingSimilarityQuery(CVFlowDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<ResumeChunkSimilarity?> FindBestMatchAsync(
        Guid resumeId, 
        float[] queryEmbedding, 
        CancellationToken cancellationToken)
    {
        var connection = _dbContext.Database.GetDbConnection();
        var wasClosed = connection.State == System.Data.ConnectionState.Closed;
        if (wasClosed)
            await connection.OpenAsync(cancellationToken);

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT chunk_index AS ChunkIndex, content AS Content, embedding <=> @queryVector AS CosineDistance
                FROM resume_embeddings
                WHERE resume_id = @resumeId
                ORDER BY embedding <=> @queryVector
                LIMIT 1;";
                
            var pResume = command.CreateParameter();
            pResume.ParameterName = "@resumeId";
            pResume.Value = resumeId;
            command.Parameters.Add(pResume);

            var pVector = command.CreateParameter();
            pVector.ParameterName = "@queryVector";
            pVector.Value = new Pgvector.Vector(queryEmbedding);
            command.Parameters.Add(pVector);

            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                return new ResumeChunkSimilarity
                {
                    ChunkIndex = reader.GetInt32(reader.GetOrdinal("ChunkIndex")),
                    Content = reader.GetString(reader.GetOrdinal("Content")),
                    CosineDistance = reader.GetDouble(reader.GetOrdinal("CosineDistance"))
                };
            }
            return null;
        }
        finally
        {
            if (wasClosed)
                await connection.CloseAsync();
        }
    }
}
