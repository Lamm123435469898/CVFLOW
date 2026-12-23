# CVFlow

CVFlow is a recruitment workflow application for managing candidates, screening resumes, and coordinating interview scheduling. This repository also includes an n8n workflow used to demonstrate the staging interview delivery pipeline.

## n8n Interview Automation

The scheduled staging worker routes approved interview events through four effects: invitation email, Google Calendar event creation, confirmation email, and a signed callback to the CVFlow staging API. It uses scoped PostgreSQL claims, records provider receipts, and sends unclear provider outcomes to reconciliation instead of retrying automatically.

![CVFlow n8n staging scheduled worker canvas](integrations/n8n/15-staging-scheduled-worker-canvas.png)

- [Workflow portfolio details](integrations/n8n/15-staging-scheduled-worker-portfolio.md)
- [Importable n8n workflow JSON](integrations/n8n/15-staging-scheduled-worker.json)
- [Source-derived workflow overview](integrations/n8n/15-staging-scheduled-worker-overview.svg)

The workflow export is inactive by default and restricted to staging test configuration. Credentials and operator-specific mailbox or calendar values are excluded from the repository.
