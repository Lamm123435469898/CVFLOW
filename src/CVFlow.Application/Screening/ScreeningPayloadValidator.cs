using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace CVFlow.Application.Screening;

public static class ScreeningPayloadValidator
{
    public static IReadOnlyList<Guid> ParseAndValidateCandidateIds(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson) || payloadJson.Length > CVFlow.Application.Jobs.RecruitmentInputLimits.MaxScreeningPayloadLength)
        {
            throw new ArgumentException("Screening payload is empty or exceeds its supported budget.");
        }

        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            root = document.RootElement.Clone();
        }
        catch (JsonException ex)
        {
            throw new ArgumentException("Payload is not valid JSON.", ex);
        }

        if (!root.TryGetProperty("candidateIds", out var candidateIdsElement))
        {
            throw new ArgumentException("Payload is missing 'candidateIds' property.");
        }

        if (candidateIdsElement.ValueKind != JsonValueKind.Array)
        {
            throw new ArgumentException("'candidateIds' must be a JSON array.");
        }

        if (candidateIdsElement.GetArrayLength() > CVFlow.Application.Jobs.RecruitmentInputLimits.MaxScreeningCandidates)
            throw new ArgumentException("Screening payload supports at most 100 candidates.");

        var candidateIds = new List<Guid>();

        foreach (var element in candidateIdsElement.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.String)
            {
                throw new ArgumentException("All elements in 'candidateIds' must be valid UUID strings.");
            }

            var idString = element.GetString();
            if (!Guid.TryParse(idString, out var guid) || guid == Guid.Empty)
            {
                throw new ArgumentException("Invalid UUID value in 'candidateIds'.");
            }

            candidateIds.Add(guid);
        }

        if (candidateIds.Count == 0)
        {
            throw new ArgumentException("'candidateIds' array cannot be empty.");
        }

        // Defensive normalization: return distinct list
        return candidateIds.Distinct().ToList();
    }
}
