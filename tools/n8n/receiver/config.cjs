'use strict';

function validateDatabaseTarget(databaseUrl, expectedDatabaseName) {
  let parsed;
  try {
    parsed = new URL(databaseUrl);
  } catch {
    throw new Error('INVALID_AUTOMATION_DATABASE_URL');
  }
  if (!['postgres:', 'postgresql:'].includes(parsed.protocol) || !parsed.hostname ||
      !parsed.username || !parsed.password || !parsed.pathname || parsed.pathname === '/' ||
      !expectedDatabaseName || !/^cvflow[_-]automation[_-][a-z0-9_-]+$/i.test(expectedDatabaseName) ||
      decodeURIComponent(parsed.pathname.slice(1)) !== expectedDatabaseName ||
      [...parsed.searchParams.keys()].some(key => /^ssl(mode|cert|key|rootcert|negotiation)?$/i.test(key))) {
    throw new Error('INVALID_AUTOMATION_DATABASE_TARGET');
  }
  return parsed;
}

module.exports = { validateDatabaseTarget };
