using System;

namespace CVFlow.Application.Interfaces;

public interface IInterviewTokenService
{
    string GenerateInvitationToken(Guid interviewId, Guid candidateId);
    bool ValidateInvitationToken(string token, out Guid interviewId, out Guid candidateId);
}
