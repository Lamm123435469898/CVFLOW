using System;
using System.Security.Cryptography;
using System.Text;
using CVFlow.Application.Interfaces;

namespace CVFlow.Application.Interviews;

public class InterviewTokenOptions
{
    public const string SectionName = "InterviewToken";
    
    public string SecretKey { get; set; } = string.Empty;
    public int ExpiryDays { get; set; } = 7;
}

public class InterviewTokenService : IInterviewTokenService
{
    private readonly InterviewTokenOptions _options;

    public InterviewTokenService(InterviewTokenOptions options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
        if (string.IsNullOrWhiteSpace(_options.SecretKey) || Encoding.UTF8.GetByteCount(_options.SecretKey) < 32 || _options.ExpiryDays is < 1 or > 365)
        {
            throw new InvalidOperationException("InterviewToken requires a signing secret of at least 32 bytes and ExpiryDays between 1 and 365.");
        }
    }

    public string GenerateInvitationToken(Guid interviewId, Guid candidateId)
    {
        var expiry = DateTimeOffset.UtcNow.AddDays(_options.ExpiryDays).ToUnixTimeSeconds();
        var payload = $"{interviewId:N}:{candidateId:N}:{expiry}";
        var signature = GenerateSignature(payload, _options.SecretKey);
        
        var token = $"{payload}:{signature}";
        var tokenBytes = Encoding.UTF8.GetBytes(token);
        return Convert.ToBase64String(tokenBytes);
    }

    public bool ValidateInvitationToken(string token, out Guid interviewId, out Guid candidateId)
    {
        interviewId = Guid.Empty;
        candidateId = Guid.Empty;

        if (string.IsNullOrWhiteSpace(token)) return false;

        try
        {
            var tokenBytes = Convert.FromBase64String(token);
            var decodedToken = Encoding.UTF8.GetString(tokenBytes);
            var parts = decodedToken.Split(':');

            if (parts.Length != 4) return false;

            if (!Guid.TryParseExact(parts[0], "N", out var parsedInterviewId)) return false;
            if (!Guid.TryParseExact(parts[1], "N", out var parsedCandidateId)) return false;
            if (!long.TryParse(parts[2], out var expiryUnix)) return false;

            var payload = $"{parts[0]}:{parts[1]}:{parts[2]}";
            var providedSignature = parts[3];
            var expectedSignature = GenerateSignature(payload, _options.SecretKey);

            if (!CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(providedSignature), 
                Encoding.UTF8.GetBytes(expectedSignature)))
            {
                return false;
            }

            var expiryTime = DateTimeOffset.FromUnixTimeSeconds(expiryUnix);
            if (DateTimeOffset.UtcNow > expiryTime)
            {
                return false;
            }

            interviewId = parsedInterviewId;
            candidateId = parsedCandidateId;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GenerateSignature(string payload, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);

        using var hmac = new HMACSHA256(keyBytes);
        var hashBytes = hmac.ComputeHash(payloadBytes);
        return Convert.ToBase64String(hashBytes).Replace("+", "-").Replace("/", "_").Replace("=", "");
    }
}
