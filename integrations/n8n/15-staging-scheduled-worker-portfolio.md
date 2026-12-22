# CVFlow n8n Interview Automation

This n8n workflow demonstrates the staging interview delivery pipeline for CVFlow. It polls approved staging work and routes four effects: interview invitation email, Google Calendar event creation, confirmation email, and a signed callback to the CVFlow staging API.

![CVFlow n8n staging scheduled worker overview](./15-staging-scheduled-worker-overview.svg)

## Workflow export

[Open the importable n8n workflow JSON](./15-staging-scheduled-worker.json)

The JSON export is the source for the overview above. The diagram summarizes the four connected effect lanes; it is not a screenshot of the n8n editor canvas.

## Engineering details

- Uses PostgreSQL scoped claims and validates event/effect contracts before provider calls.
- Records provider receipts and completion references in the automation ledger.
- Signs the callback payload and checks freshness before calling the fixed staging API origin.
- Routes unclear provider outcomes to `uncertain`; there is no automatic retry.
- Workflow is inactive by default and restricted to staging test configuration.
- Credentials and operator-specific mailbox/calendar values are excluded from the repository export.

## Scope

This is a staging test worker, not a production multi-candidate dispatcher. Importing the file does not configure provider credentials or activate the workflow.
