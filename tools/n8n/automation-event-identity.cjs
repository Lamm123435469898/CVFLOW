'use strict';

const crypto = require('node:crypto');

function stableIdentity(event) {
  if (!event || typeof event !== 'object' || typeof event.eventType !== 'string' ||
      typeof event.eventId !== 'string' || !event.payload || typeof event.payload !== 'object') {
    throw new Error('INVALID_AUTOMATION_EVENT');
  }
  if (!['InterviewApproved', 'InterviewConfirmed'].includes(event.eventType)) {
    throw new Error('UNSUPPORTED_AUTOMATION_EVENT');
  }

  const payload = event.payload;
  const common = {
    eventType: event.eventType,
    interviewId: requiredString(payload.InterviewId),
    action: requiredString(payload.Action),
    recipientEmail: requiredString(payload.RecipientEmail).trim().toLowerCase(),
  };

  if (event.eventType === 'InterviewApproved') {
    return {
      ...common,
      candidateId: requiredString(payload.CandidateId).toLowerCase(),
      jobId: requiredString(payload.JobId).toLowerCase(),
    };
  }

  if (event.eventType === 'InterviewConfirmed') {
    return {
      ...common,
      slotId: requiredString(payload.SlotId).toLowerCase(),
      startTimeUtc: requiredString(payload.StartTimeUtc),
      endTimeUtc: requiredString(payload.EndTimeUtc),
    };
  }

  throw new Error('UNSUPPORTED_AUTOMATION_EVENT');
}

function requiredString(value) {
  if (typeof value !== 'string' || value.trim() === '') throw new Error('INVALID_AUTOMATION_EVENT');
  return value;
}

function identitySha256(event) {
  const identity = stableIdentity(event);
  const canonical = JSON.stringify(identity);
  return `\\x${crypto.createHash('sha256').update(canonical, 'utf8').digest('hex')}`;
}

module.exports = { stableIdentity, identitySha256 };
