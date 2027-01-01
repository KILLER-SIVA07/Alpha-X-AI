# Alpha X Personal AI

Alpha X brings chat, Gmail, LinkedIn, calendar, news, file previews and voice into one conversation. This repository contains the Windows prototype and the foundation for a separate hosted app.

| Area | Status |
|---|---|
| Desktop | Loopback app with local calendar, news scheduling, draft review and optional private AI setup |
| Gmail, Google Calendar and LinkedIn | Desktop adapters and synthetic tests. Each live connection requires its own consent and verification. |
| Hosted app | Authorization policy and database migration. Hosted sign-in, token storage, connector routes and deployment remain pending. |

See the [capability audit](md/AUDIT.md), [connector setup](md/CONNECTIONS.md) and [hosting handoff](md/HOSTING.md). Keep account data and credentials in approved storage outside the repository.
