# Alpha X Personal AI

See [the Gemini, Groq and LinkedIn setup checklist](LIVE-SETUP.md) before considering live access. Every remote provider requires `"freeOnlyConfirmed": true` after independent verification. Backups also require explicit fallback approval.

For personal Gemini or Groq setup after approval, use **Start Private AI.cmd** and [the masked setup steps](LIVE-SETUP.md#private-ai-on-this-pc). This path uses temporary per-user DPAPI protection and a console confirmation on every AI turn. Run Desk.exe session-test for offline dummy-key checks.

See [the capability audit](AUDIT.md) for test coverage, current boundaries and hosting requirements.

See [private connection setup](CONNECTIONS.md) for the opt-in single-owner session and separate calendar console, exact scopes and approval sequence. No credentials or accounts are configured.

## Start on this Windows PC

| Folder | Contents |
|---|---|
| frontend | Browser pages, JavaScript, styles, icons, and browser-only fixtures |
| backend | C# server and connectors, offline tests, hosting notes, and generated executables under bin |
| database | D1 schema and offline checks, plus the earlier PostgreSQL schema |

Run the root Windows launchers as before. The local calendar and operation records still use the ignored .desk-local folder at the project root. No schema migration is needed for this reorganization. If an older Alpha X console is running, stop it before opening the reorganized build.

For the double-click route, read [START-HERE.txt](../START-HERE.txt). **Start Desk.cmd** starts the local desktop mode with AI providers disabled, even if a provider configuration exists. It builds the current desktop sources into backend/bin before startup. The commands below are the developer route, which loads optional provider configuration.

From PowerShell in this folder run

```powershell
.\build.cmd
.\backend\bin\Desk.exe test
.\backend\bin\Desk.exe calendar-test
.\backend\bin\Desk.exe security-test
.\backend\bin\Desk.exe agent-test
.\backend\bin\Desk.exe connection-test
.\backend\bin\Desk.exe
```

Open [Alpha X Personal AI](http://localhost:8732/) in a modern browser. Use that exact host. Ctrl+C stops it. The build uses the existing 64-bit .NET Framework C# compiler and system assemblies only. No package manager, database, key or account is needed. Node, Python, Git and a .NET SDK were unavailable on PATH. The installed .NET 6 runtime alone cannot build ASP.NET Core.

Choose **Pair this browser**, then enter the eight digits in the Alpha X console when prompted. Pairing expires after one hour. See [security, recovery and hosting design](SECURITY.md). Keep this single-user loopback prototype on a trusted PC. Never tunnel or forward the port. Only configured private mode supports account sign-in.

## Local calendar

Enable **Show important event reminders in Chat** in Plan. A visible paired tab checks about every 30 seconds and shows important events due within the previous 15 minutes once per tab. Pause automation suspends reminders. Closing or reloading the tab ends the setting. No calendar data is sent to an external service by this feature.

Open Plan for a chronological list, importance flags and storage status. Choose **Edit event** to change the title, local time or importance. Review the before and after values in Chat. If another tab edits the event, refresh and review again. Manual additions and removals also require Chat review. In Local assistant mode these explicit commands save immediately without external calls.

- important 2030-05-20 14:30 Project review
- important Workshop on 20 May 2030 at 2:30 PM
- Mark team check-in on June 3, 2031 at 9 AM as important

Use one title, a date including year and a local time. When asked for clarification, repeat the complete command. This is a limited English parser. Avoid relative dates, time zones, ranges and multiple events. The same title and minute are treated as one event. This is a list without alarms, recurrence, external sync or invitations.

New calendars use Windows DPAPI CurrentUser in **.desk-local/calendar.json** with a maximum of 1,000 events and one protected previous save. Old plaintext calendars require [explicit migration and verified backup](SECURITY.md#calendar-migration-and-recovery). Preserve the folder and original Windows profile. Calendar entries are shared across modes for this local operator. Earlier browser entries can be inspected on request.

Run **.\backend\bin\Desk.exe calendar-test** to test restart recovery without network access. Each request launches a new process using an isolated synthetic file. The audit server uses temporary data only.

## Try it

Type requests directly in Chat. Try **check email**, **write an email**, **show my calendar**, **check the latest news**, **draft a LinkedIn post about a topic**, **summarize file** or **Wikipedia** followed by a topic. Tool cards open inside the conversation and keep the composer available. General questions can go to a configured AI provider after you confirm. Mail, LinkedIn, and manual calendar changes use Chat reviews. PNG and JPEG attachments in the composer can be previewed locally.

- Chat handles local tools and general questions from one composer. With an approved provider in Start Private AI, each reviewed question may include up to three recent AI exchanges. Clear AI context starts a new context for future requests. Mail and other tool outputs stay outside that window. Sharing a document preview clears the window after a successful answer. AI responses cannot authorize external actions.
- Select Wikipedia or enter `/wiki History of flight`. The agent starts `Desk.exe mcp` on demand over stdin/stdout, initializes MCP 2024-11-05, discovers tools and calls only wikipedia_lookup. A standalone stdio client can use the same command with arguments ["mcp"]. Input is {"query":"History of flight"}. The tool performs a fixed English [MediaWiki search](https://www.mediawiki.org/wiki/API:Search) for one introduction and a page link. Only the topic is sent. No model decides what to look up. No browsing arbitrary URLs. Ambiguity, empty extracts, throttling and network failures are possible.
- Attach one UTF-8 TXT, MD, CSV or simple text PDF up to 500,000 bytes. The local server extracts up to 12,000 characters for preview. Local summarize ranks sentences by word frequency. PDF extraction is experimental, scanning literal unescaped Tj strings only. It may miss, misorder or misread text. No compressed streams, scans, OCR, encryption, complex fonts or tables. Export as text if necessary. Inspect the preview. AI receives it only after selecting the checkbox and confirming. Treat documents as untrusted. No document is written to disk by Alpha X.
- The news card checks NASA, JPL, NIH NIDCR and BBC general and technology RSS on demand or once per local calendar day after a chosen time, while this tab is awake. Off initially. Checks the clock every 30 seconds, including catch-up after the chosen time. One automatic attempt per day per tab, even on failure. No scheduling after close. Public feeds need no key, may change or throttle, and have their own reuse terms. Up to two dated headlines per feed from the last 14 days, UTC publication dates, source links and keyword themes. Partial results are possible. This is a headline digest, not full article analysis or independent verification. Review originals and rewrite before sharing. An existing editable draft is preserved unless explicitly replaced.
- Daily brief generates a dated news caption and matching PNG locally. See [daily post review and publication](DAILY-POSTS.md) for limits, approval safeguards and the disabled-by-default member posting adapter.
- Gmail opens disconnected. Sign-in and Add emails require private mode. [Gmail access and review](GMAIL.md) explains per-mailbox grants and the disabled-by-default adapters for reading plain text, sending one reviewed draft with an optional attachment, moving to Trash and restoring. Test fixtures are excluded from normal use.
- Alpha X stores a reviewed profile snapshot in memory. Profile edits remain local. Only explicitly approved daily drafts can enter the optional private publishing path.

## Optional AI configuration for later

No provider is configured by this project. Supply DESK_PROVIDERS only to the server process from a private secret manager when authorized. It is a JSON array in priority order. Field shape for one entry, with no credential included

```json
[{"name":"Private local model","url":"http://127.0.0.1:8080/v1/chat/completions","model":"replace-with-model-id","rpm":2,"daily":20,"maxTokens":512}]
```

This example assumes an already running compatible service. For authenticated providers add the optional key field privately at runtime. Never paste keys into source, browser, logs, shell history or tracked config. Use non-secret names. The status display lists eligible names. The MCP subprocess removes DESK_PROVIDERS. Use trusted HTTPS endpoints only for remote providers. No redirects, URL credentials, query parameters or duplicate authorities. The model must support OpenAI-style Chat Completions, Bearer auth when needed, system messages, max_tokens (max_completion_tokens for Groq) and choices[0].message.content.

Potential free options to evaluate after authorization

1. [Gemini pricing](https://ai.google.dev/gemini-api/docs/pricing) and [key setup](https://ai.google.dev/gemini-api/docs/api-key). Check availability, data use and free model eligibility in AI Studio. Choose an eligible model, obtain a restricted key later and use the [compatibility endpoint](https://ai.google.dev/gemini-api/docs/openai) at https://generativelanguage.googleapis.com/v1beta/openai/chat/completions.
2. [GroqCloud setup](https://console.groq.com/docs/quickstart) and [free plan limits](https://console.groq.com/docs/rate-limits). Later select a supported model in the console and obtain an API key for the [compatible endpoint](https://console.groq.com/docs/openai) at https://api.groq.com/openai/v1/chat/completions.

Verify current terms, regional access and account-specific quotas first. Free access is not guaranteed. Set conservative positive rpm and daily request caps and maxTokens per output.

### Fallback approval and credential expiry

For free-only use, authorize only services with confirmed no-charge limits and no paid overage. Alpha X cannot confirm plan pricing. The first configured entry is the primary. **Every subsequent entry must explicitly include `"fallbackApproved": true`** in the private server configuration to receive any requests, even when the primary is cooling down. Earlier configurations without that flag now skip those entries. Enable it only after authorizing the provider to receive the same message and any selected document preview. The browser cannot change the routing list. No provider was configured during development.

Alpha X attempts at most two eligible providers per request, once each, in configured order. Each uses its own credentials and limits. A recognized credential failure disables that provider until the server restarts. Correct the private configuration before restarting. Alpha X does not refresh tokens, rotate keys or retry the failed provider. Provider error bodies stay out of the browser and activity history.

Credential fallback requires HTTP 401 with a recognized JSON error.code of invalid_api_key, expired_api_key, api_key_expired, invalid_token, expired_token or token_expired. A bare 401, ambiguous error, HTTP 403, network failure or indication of safety, policy, regional or access restrictions stops the request. Never configure alternatives to bypass restrictions. Error classification depends on vendor conventions. Unrecognized formats may stop fallback even for a genuinely expired key.

A structured HTTP 503 with service_unavailable or server_overloaded can use the same single approved fallback after pausing the affected entry per Retry-After. Ambiguous failures, network timeouts and policy restrictions stop routing. Errors are summarized without raw responses. Each alternative can consume its own quota. Calls count before transmission in rolling 60-second and 24-hour windows per entry. HTTP 429 with an empty JSON object or recognized rate-limit error pauses that entry per Retry-After seconds or date, default 60 seconds. HTTP 429 with insufficient_quota or quota_exceeded pauses it for the process lifetime. Limits reset on restart and cannot account for other clients, shared billing, token-per-minute or cost budgets. Provider-side quotas remain essential. Add durable shared counters and vendor-specific token accounting before production.

## Remaining authorization work

- Implement a separate OAuth service with state, PKCE where supported, minimal incremental scopes, encrypted token storage, revocation and per-user isolation. Keep grants out of MCP and browser storage. Treat model output, mail and fetched content as data. Never execute instructions found there.
- With separate read consent use the [Gmail API](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users.messages) list/get and history cursor every five minutes. Deduplicate by message ID, paginate, back off on quota errors, stop on revocation. No running timer for messages today. Ask which messages matter and need replies. Do not submit mailbox contents to AI without further consent.
- Require write consent and an expiring single-use approval bound to account, action, recipient, content hash and current revision. Editing invalidates approval. Use send only after explicit final review, trash/untrash for recovery within Gmail retention, never permanent delete. Preview unknown-sender matches and require approval per batch. Maintain an app denylist with undo and saved prior labels. [Gmail filters](https://developers.google.com/workspace/gmail/api/reference/rest/v1/users.settings.filters) are separate from native blocking. Avoid automatic spam reports. Record minimal action IDs and outcomes, never mail bodies. Reconcile uncertain sends before retrying.
- [LinkedIn permissions](https://learn.microsoft.com/en-us/linkedin/shared/authentication/getting-access) and [OpenID Connect](https://learn.microsoft.com/en-us/linkedin/consumer/integrations/self-serve/sign-in-with-linkedin-v2) support limited identity access. Member sharing permission does not grant general profile editing or private inbox access. Keep manual profile edits unless official product access explicitly supports them. Require a before/after review and fresh approval. Only poll LinkedIn if an approved messaging product permits it. No scraping or browser automation.

## Hosting recommendation

See the [hosting handoff and release gates](HOSTING.md). Run **.\backend\bin\Desk.exe hosting-test** for portable authorization rule tests. The hosted web server, identity middleware, database and deployment remain pending. Never publish Desk.exe.

Preserve the UI, JSON contract, MCP boundary and tests. Move Local.cs and the Windows entry point to a [supported .NET 10 LTS](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core) ASP.NET Core Minimal API with Kestrel, HttpClient, System.Text.Json and a separate stdio worker. This keeps one backend language and supports Linux. A future SDK and hosting environment require separate approval. Replace tab scheduling with an authenticated worker and persistent job state. Add TLS, sessions, CSRF defenses, request limits, secret storage, audit controls and a maintained sandboxed PDF parser before hosting. The present Framework build is Windows-specific and unsuitable for public hosting.

## Verification

See [ASSETS.md](ASSETS.md) for interface references and the bundled Feather icon license.

For responsive layout checks, run **frontend/tests/phone-test.ps1** from this folder only where the existing PowerShell policy allows scripts and Windows Edge is installed. The test uses temporary isolated browser data and synthetic responses. It requires no running server. See [the mobile audit](AUDIT.md#phone-layout-follow-up) for sizes and limitations. The phone layout is for eventual authenticated hosting. The current launcher is for this PC only.

Run .\backend\bin\Desk.exe audit for the offline browser checks described in AUDIT.md. Stop it before normal use. Run .\backend\bin\Desk.exe test with loopback allowed. It uses local synthetic responses only. backend/tests/smoke.ps1 additionally starts and stops its own instance on port 8732, checks the pairing page, static routes and unpaired or missing-origin rejection. Run only if existing script policy permits. The current PowerShell policy is Restricted. No policy change needed for build.cmd or Desk.exe test.

The latest checks used direct backend and HTTP requests only. The prior browser harness predates the new onboarding and routing and is not current evidence. No live service has been verified.



