# Alpha X Personal AI capability audit

The normal launcher starts disconnected. See [CONNECTIONS.md](CONNECTIONS.md) for the gated single-owner desktop path. No live grant, mailbox or identity test.

## Latest offline verification

The current desktop build passed 321 offline checks. The new daily news scheduler runs in the local server with per-date reservation, durable settings and pause, and an explicit Chat control to open the result. Eight synthetic checks cover default-off behavior, due time, pause, restart deduplication, subsequent days, disable and corrupt settings. The scheduled result is held in memory. Live scheduled fetches and browser interaction remain unverified.

The Word-plan follow-up added durable, protected sender suggestions scoped to the verified Gmail mailbox. The 313 desktop offline checks included review gating, frozen destination, persistence, account isolation and rejection of a stale rule review. These checks used synthetic mail and a temporary rule file. Local rules suggest actions for review, while Gmail delivery blocking and unattended filtering remain unavailable.

The private AI launcher now supports follow-ups using up to three recent AI exchanges held in the tab. The requester confirms when prior exchanges are included. Private file previews do not enter that history. The regression suite checks message order, role validation and context length. Live model responses and browser interactions remain unverified.

After the folder reorganization, both Windows executables built under backend/bin and 353 synthetic checks passed. The checks include relocated frontend pages, audit fixtures, MCP subprocesses, and schema validation. The HTTP handler refused direct requests for database files. Browser interaction and live integrations remain unverified.

The audit implementation passed **338 synthetic checks**. This combines 289 desktop offline checks, 40 provider and MCP loopback checks and nine D1 schema checks against an in-memory Windows SQLite database. Chat uses one composer and inline cards. Calendar writes require an expiring review. Empty quota responses fail closed. Gmail distinguishes quota from permission failures and validates the parent before sending a reviewed threaded reply with one optional PDF. LinkedIn binds commentary and media to its duplicate guard. Browser rendering, the Worker runtime, live provider actions and unattended jobs remain pending.

Cloudflare image setup, reviewed prompt requests and local calendar reminders passed the current 277 offline checks. Seven added checks cover image configuration gating, approval, JPEG validation, cooldown, session cap and the calendar reminder window. Cloudflare REST and browser interaction remain unverified. See LIVE-SETUP.md for approved setup and free-plan limitations.

Chat is the main workspace. Tool panels mount below the conversation and the composer remains available. The default Assistant mode routes supported requests to local tools, with separate confirmation before sending a general question to a configured AI provider. The 31 agent checks and seven other offline suites passed 270 checks. JavaScript syntax and element references passed static validation. Live browser layout and integration behavior remain unverified.

AI answers offer optional read-aloud in browsers that expose a local speech synthesis voice matching the chosen English or Tamil language. Playback starts on demand and reads up to 4,000 characters. Missing voice or browser support leaves the text available. JavaScript syntax was verified. Voice playback and physical devices remain untested.

Gmail Spam and Inbox recovery passed six added checks within the 40-check mail suite. These cover scope and folder rejection, exact label operations, replay rejection and parsed sender addresses. The tab also supports reversible sender suggestions. Browser interaction and live Gmail effects remain unverified.

The Inbox monitor adds nine synthetic agent checks. They cover opt-in defaults, baseline, the five-minute minimum interval, pause, partial-page failure, deduplication, duplicate ticks, account switching and expired access. The local tab and linked session must remain active. No Google mailbox or browser was tested. Details and remaining scheduler limitations are in GMAIL.md.

On 1 January 2027 the plan reconciliation build passed **290 synthetic checks** across test (40), security-test (42), connection-test (63), mail-test (34), agent-test (17), post-test (33), calendar-test (20), session-test (16) and hosting-test (25). Five additional checks cover calendar edits, stale changes and durability. Three cover duplicate news links, retrieval time, empty feeds and outages. The unreadable-calendar fixture deliberately raises InvalidDataException and verifies preservation. JavaScript parsed and static element references matched. No simulated browser, user data migration or live account test.

The five phases remain open for different reasons. Phase 1 needs a permitted visual and real-device review. Phase 2 needs separately authorized provider checks, richer document handling and time-zone support. Phase 3 has disconnected adapters and lacks a background mailbox worker, spam rules and sender blocking. Phase 4 has authorization policy tests and proposed SQL without a web host or verified database. Phase 5 has no release destination or deployment. See the dated update at the end of the original Word plan. Earlier results below describe prior builds.

The hosting preparation build passed 282 synthetic checks across test (40), security-test (42), connection-test (63), mail-test (34), agent-test (14), post-test (33), calendar-test (15), session-test (16) and hosting-test (25). A page generation check rejects stale tabs after sign-in, sign-out or re-pairing even if a newer cookie is available. Inbox suggestions use header rules and local editable templates. See [release gates](HOSTING.md). The checks do not validate a live browser, real mailbox, hosted identity, .NET 10 build or database. Older results below are historical.

The Gmail lifecycle update includes a real Add emails callback parser, verified Google subject and Gmail address, per-grant optional session renewal, same-account reconnect and distinct local disconnect and remote revocation reviews. See [Gmail verification and blockers](GMAIL.md). The 63 connection tests and 41 security tests include synthetic grant and HTTP-handler coverage. The 31 mail operation checks remain fixture-only. No browser simulation, live credentials, callback socket, real Google request, grant or mailbox operation was used. Earlier totals below are historical.

The security update passed 220 checks across security-test (36), test (40), mail-test (31), connection-test (35), agent-test (14), post-test (33), calendar-test (15) and session-test (16). The launcher served the pairing page and rejected an unpaired HTTP request with 403. Enter stopped the no-browser instance. Synthetic in-memory HTTP requests covered paired access and lock. Calendar tests used temporary data, including corrupted snapshots, interrupted migration safeguards and encrypted recovery. No user calendar was opened or migrated. No browser simulation, real credential, live connector or deployment was used. See [security and recovery](SECURITY.md). Earlier audit entries are historical.

Gmail adapters passed 31 synthetic checks with injected Google responses. The [Gmail verification notes](GMAIL.md) cover grant boundaries, duplicate handling and residual risks. No browser simulation, live access, send or mailbox change.

Private AI passed 16 dummy-key session checks and the provider suite with loopback access. A separate interactive launcher check entered a synthetic key, confirmed masking and cap status, cleared the session and exited before server startup. Redirected input was refused. The real browser-to-console approval exchange, live model calls and billing remain unverified. See [private setup](LIVE-SETUP.md#private-ai-on-this-pc).

The restricted LinkedIn permission update passed 82 synthetic checks across post-test (33), agent-test (14) and connection-test (35). This rerun includes two new checks for missing and denied read access. JavaScript syntax was checked without running a browser. The previous full suite is recorded below.

135 synthetic checks passed across Desk.exe test (40), post-test (31), agent-test (14), connection-test (35) and calendar-test (15). These totals supersede earlier counts below. Gemini and Groq routing used local HTTP fixtures. LinkedIn checks used a controlled clock and injected responses. The [live setup review](LIVE-SETUP.md) covers required approvals and limits. No browser simulation, account authorization, live provider test or publication was performed for this update.

## What the controls actually do

| Area | Current behavior | Boundary |
|---|---|---|
| Chat and MCP | Local command routing, single-turn AI requests, explicit Wikipedia lookup via stdio MCP | No autonomous agent, conversation memory or configured provider. Provider and Wikipedia network paths unverified live. |
| AI limits | One approved alternative for recognized quota or invalid/expired credential failures and explicit service outages. Process-local request caps and cooldowns | No live credentials, automatic renewal, shared token accounting or billing protection. See README. |
| Documents | Local text preview and frequency-based sentence selection. Optional confirmed sharing of the preview with AI | One file, 500 KB, 12,000 characters. Only simple PDF literal text. No OCR. |
| Voice | Tap Voice to request one recognition session. English India and Tamil India language hints. Review and edit before Ask | Browser and speech service dependent. Audio may leave the device. No microphone test, spoken answers, continuous listening or Tamil command parser. |
| Daily brief | BBC general, health and technology plus NASA. Dated links, keyword themes and editable post text. An opt-in server schedule can prepare a brief with the tab closed. | Headline matching only. Up to two items per feed, last 14 days. The local server must be running. The latest scheduled result is held in memory. Live feeds remain unverified. |
| Activity and pause | Recent activity retains timestamps and fixed action labels in memory. The news schedule pause survives restart. | Manual actions and in-flight requests can continue. Gmail and LinkedIn monitoring depend on active sessions. |
| Gmail | Each separately authorized mailbox starts with headers. Selected-account adapters cover reviewed body reads, sends and replies with attachments, reversible Trash and Spam, and optional inbox monitoring while the tab is open. Local sender rules suggest actions for review. | Disconnected and unverified live. Incoming attachment downloads, permanent deletion, Gmail sender blocking and an unattended polling worker remain unavailable. |
| LinkedIn | Daily headline captions and graphics are generated locally. Optional private member posting requires matching identity, separate scope and specific Chat approval. | Disconnected. No Page, profile edits, inbox, remote illustration, document publishing or live verification. |
| Post updates | Optional session-only status and aggregate activity for an approved, accepted member post. Pause automation stops future checks. | Off by default. Requires separate restricted grants and an active tab. No guaranteed cadence or live verification. |
| Calendar | Plan saves a local event after review. In Local mode use **important 2030-05-20 14:30 Project review** to save immediately. Missing or malformed details prompt for the full command. Removal requires review | Local wall time only. New saves use Windows DPAPI. A previous plaintext file requires manual migration. No invitations, alerts, external calendar or background reminders. |
| Login | Private mode requires a verified Google subject matching a configured owner. Every browser session requires local pairing. | No production authentication, multi-user support or live verification. |

Only one review is pending at a time. Another review, account switch or relevant edit expires it. Post edits and image changes remove approval. Local approvals are demonstrations and confer no authority for later external use. Re-review every real action once integrations exist.

## Synthetic verification

[Daily post follow-up](DAILY-POSTS.md) passed 19 backend fixture checks. Images were generated and decoded locally. No browser simulation or external action was used.

The current build passed 14 chat routing checks, 35 synthetic connector and session checks, 15 calendar checks, 28 backend checks and six direct localhost API checks. No browser simulation was run after the instruction to stop. All browser results below are historical. New controls and live OAuth remain unverified.

### Interface refresh

After the seven-size baseline below, the navigation, shortcuts, controls and typography were updated. Edge screenshots of desktop Chat (1200×800), phone Chat (390×844) and practice mail (320×568) were visually reviewed with synthetic data. The review found the native file input alongside the custom File button. A hidden-state CSS override and regression checks were added. The final rendering rerun was declined. The seven-size baseline predates this refresh. Static checks verified JavaScript parsing and the original geometry of all 14 locally embedded icons. See [ASSETS.md](ASSETS.md).

### Phone layout follow-up

The installed Windows Edge headless renderer ran phone-test.ps1 with synthetic in-memory API responses and fresh temporary browser data. The test embeds the current HTML, CSS and JavaScript in isolated frames. No Desk listener, real accounts, live APIs, microphone or user documents are needed. The earlier simulated browser results below predate this rendering check.

All seven CSS viewport checks passed at 320×568, 360×640, 390×844, 430×932, 390×360 (reduced height), 844×390 (landscape) and 1366×768 (desktop). Checks covered horizontal fit on six screens, common narrow-screen button, select and summary heights, prompt font size, a long filename, file removal and consent reset, long review text, initial review visibility, keyboard cancellation and focus return. The existing 23 synthetic interaction assertions also ran in each frame, including image decoding, draft approval invalidation and account switching.

This is desktop Chromium at specified CSS sizes. It does not reproduce a physical keyboard opening, iOS safe areas, real touch events, assistive technology, mobile file pickers, speech permissions or Safari. Verify on devices after authenticated HTTPS hosting is authorized. Keep the local prototype bound to loopback. Do not use a LAN address or tunnel.

### Earlier checks

Windows launcher checks used a temporary project copy without user data and the no-browser argument. Startup served the home page with zero providers. A second launch failed with the port conflict message and the first continued serving. Enter stopped the first process cleanly. A missing stylesheet prevented launch. Windows browser auto-opening and a physical double-click were not exercised.

Calendar follow-up passed 15 checks with fresh executable processes and isolated files. These covered clarification without writes, persistence, duplicate prevention, ordering, removal, invalid dates and preservation of unreadable data. A simulated interface reload also rebuilt the event list from disk and verified removal after another reload. The calendar calls used the real compiled request handler over test standard input, bypassing HTTP. A physical browser restart remains unverified.

Run build.cmd, then Desk.exe test. All 28 backend checks passed with synthetic data including MCP discovery, rejected tools, text/PDF fragments, RSS filtering and provider routing. The loopback fixture tested HTTP 401 and 429 handling, skipped unapproved providers, the two-attempt ceiling, suppression of failed credentials, restricted responses and error redaction. Earlier loopback smoke tests covered HTTP routes, a generated PDF and origin rejection. No live provider or account tests.

For a repeatable browser test, stop the normal instance, run **Desk.exe audit**, then visit http://localhost:8732/ in a fresh browser tab. Audit mode skips provider configuration, substitutes news and Wikipedia responses, uses a temporary in-memory calendar and appends audit.js to the UI script. It runs automatically. Use synthetic inputs only. Close the tab and stop the process with Ctrl+C afterward.

The browser control host was unavailable during this audit. The 23 interaction assertions passed in a JavaScript simulation of the DOM, file APIs, storage and local responses. This checks application logic, including review invalidation, cancel, mailbox isolation, rule undo, attachment state, calendar reads, pause and activity privacy. It does not verify real rendering, responsive layout, image decoding, microphone access, persistence across a browser restart, actual timer delivery or external services.

## Requirements before hosting

1. Replace the prototype listener with a maintained web framework such as ASP.NET Core LTS. Require HTTPS, trusted proxy configuration, explicit origins, request limits and security headers. Keep MCP isolated with minimal environment and network permissions. Disable audit routes and demo accounts in production.
2. Use a managed identity provider with OpenID Connect authorization code and PKCE, MFA or passkeys, validated state and nonce, server-side sessions, Secure HttpOnly SameSite cookies, session rotation, logout, idle expiry and CSRF protection. A login screen alone provides no authorization.
3. Enforce ownership on every API request and worker job. Separate sign-in from consent to each Gmail or calendar account. Key grants, drafts, cursors, message IDs, rules, queues and revocations by signed-in user plus immutable provider account ID. Encrypt tokens outside the frontend. Keep message polling off until separately authorized per account. Then check every five minutes with backoff and deduplication.
4. Require a server-side, expiring, single-use approval bound to the signed-in user, connected identity, operation, recipients or audience, exact revision and attachment digest. Recheck before execution. Invalidate on edits, account switches or revoked access. Require approvals for calendar invites and remote changes. Use idempotent jobs and reconcile ambiguous failures. Provide a durable pause respected by workers.
5. Use an encrypted database with backups, retention controls, per-user quotas and redacted event records. Validate file signatures, size and decoded dimensions, isolate document parsing, scan attachments and strip unnecessary metadata before approved transfers. Test cross-account denial and recovery before deployment.

LinkedIn documents [member posting permissions and post creation](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/posts-api), [image assets](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/images-api) and [document assets](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/documents-api). Support depends on approved product access, scopes and API version. The optional adapter uploads the approved graphic and references the returned image identifier. Final processing and visibility are unverified. No such entitlement has been verified here. General profile edits and private messaging remain outside the proposed self-service posting flow.



