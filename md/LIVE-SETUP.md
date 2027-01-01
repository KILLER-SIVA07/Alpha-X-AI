# Alpha X Personal AI · setup for later review

Before using any web mode, choose **Pair this browser** and enter the eight digits in the Alpha X console when prompted. See [local pairing and recovery](SECURITY.md). Pairing is separate from sign-in, per-turn AI approval and connector consent.

**No live setup has been performed.** Keep Start Desk.cmd for local use. It clears provider configuration for its own process and leaves real accounts disabled. The following are separate future approvals, not setup steps already taken. Do not put keys, OAuth client secrets, access tokens or configuration files in this folder, chat, the browser or command history.

## Private AI on this PC

**Leave this off until you personally approve using each service.** No JSON file is needed. This launcher is separate from app sign-in, Gmail and LinkedIn. Never give your keys to a helper. Use a private Windows session with no screen sharing, recording or clipboard syncing. If the computer or console is untrusted, stop.

1. Decide who may receive prompts. Check [Gemini pricing](https://ai.google.dev/gemini-api/docs/pricing), [Google project limits](https://ai.google.dev/gemini-api/docs/rate-limits) and [Groq limits](https://console.groq.com/docs/rate-limits) as applicable. Verify free access without paid overage, model ID, permitted data use and regional eligibility. If unsure, leave the provider out. Decide separately whether a second provider may receive the same content if the primary cannot serve it.
2. Save any drafts, stop the usual launcher and close old tabs. Double-click **Start Private AI.cmd** in the project folder. Do not enter a key at a shell prompt. If setup fails, quit. A developer can rebuild the included sources with build.cmd and retry.
3. At the menu type **G** for Gemini or **R** for Groq, then Enter. For each provider type **YES** only if you verified free-only access, then **YES** only if you approve the described data sharing. Enter the public model ID, daily cap (1–5) and output token cap (1–256). Each provider is also limited to one request per rolling minute. Use lower limits as needed. A zero allowance means leave the service off.
4. Wait for the provider-specific **KEY (masked, session only)** prompt. Type the key directly there and press Enter. Other setup fields are visible. Only stars should appear for the key. Backspace corrects a character. Esc cancels entry. Empty, too short, oversized or invalid input leaves the previous setup unchanged. Configured means entered, never validated against the provider.
5. Optional **B** adds or replaces the other service as backup with its own approvals and caps. **D** drops the backup. **G** or **R** successfully re-entered replaces the primary and clears the backup. **X** clears both. **Q** quits. Press Enter after each setup choice. Review the provider list and caps, then **S** and Enter starts the loopback app. No model validation call runs at startup.
6. Open Chat, select AI and review the recipients and message. Attachments require explicit preview sharing. For the first separately approved live test use only a harmless synthetic question. Choose Ask. Within 60 seconds type the eight digits displayed by your own pending Chat turn into the Alpha X console and press Enter. Never supply a key at this step. Esc, mismatch or timeout refuses the turn. Ignore unsolicited requests. Other local operations may wait while the console or provider is busy.
7. When running and idle press **S** for usage and cooldowns or **Q** to discard keys and stop. No Enter is needed here. Closing a tab leaves the process running. To change any key after starting, quit and start a new session. Do not restart to bypass limits. Local removal does not revoke a key at its provider. If a key was exposed, stop and revoke it in the provider's own console.

**Protection and limits.** The launcher clears inherited DESK_PROVIDERS for its own process. Keys are held in memory under Windows DPAPI CurrentUser between calls. No key file, saved setup, browser key field or key logging. Plaintext briefly exists during entry and HTTPS authorization. Managed strings, OS paging, crash dumps, clipboard history and same-user malware remain risks. Session exit discards the protected buffers. An already transmitted request cannot be recalled. The eight-digit check is a local approval step, not login or protection against a compromised computer. Local tools require browser pairing. Keep the app on localhost. Billing, retention and shared limits are controlled by the providers. Read the failure behavior below.

## Gemini and Groq developer reference

1. Review the account, country, permitted data use, current model availability and free-only terms for **each** service. For Gemini use [AI Studio key management](https://ai.google.dev/gemini-api/docs/api-key), [pricing](https://ai.google.dev/gemini-api/docs/pricing) and [project rate limits](https://ai.google.dev/gemini-api/docs/rate-limits). For Groq use the [developer console quickstart](https://console.groq.com/docs/quickstart) and [free-plan limits](https://console.groq.com/docs/rate-limits). Choose only a model with a confirmed free allowance on a project or organization with no paid overage. If this cannot be assured or requires enabling billing, leave that service disabled.
2. The legacy developer path **Desk.exe** with no arguments accepts an ordered JSON array DESK_PROVIDERS from a private process environment. It lacks per-turn console approval. Use the separate masked launcher above for personal keys. Private account mode and both double-click launchers ignore this variable. Never share keys between providers.
3. Use these fields for each entry. Exact API URLs are required for the named hosts. Both use JSON Chat Completions with server-side Bearer authentication.

| Field | Gemini primary example | Groq backup example |
|---|---|---|
| name | Gemini | Groq |
| url | https://generativelanguage.googleapis.com/v1beta/openai/chat/completions | https://api.groq.com/openai/v1/chat/completions |
| model | Exact free chat model ID from AI Studio | Exact available free chat model ID from Groq Console |
| key | Private Gemini value supplied at runtime | Private Groq value supplied at runtime |
| freeOnlyConfirmed | true only after verifying free-only operation | Same independent check required |
| fallbackApproved | false for the first entry | false until the user approves sending the same prompt and optional preview here |
| rpm | 1 or a lower applicable limit | 1 or a lower applicable limit |
| daily | 5 or a lower positive limit | 5 or a lower positive limit |
| maxTokens | 256 or a lower positive output cap | 256 or a lower positive output cap |

These are conservative example ceilings, not provider entitlements. A remote entry without freeOnlyConfirmed is skipped. The flag records operator confirmation and cannot detect billing changes. If any applicable quota is zero, omit the entry. The first entry is the designated primary. To reverse priority, reorder the entries and separately approve the new backup. Never set fallbackApproved merely because a key exists. The oldest configurations without these approvals will not silently opt in. Only configured eligible names appear in Chat. A configured name is not a health check.

4. Review [Gemini compatibility](https://ai.google.dev/gemini-api/docs/openai) and [Groq compatibility](https://console.groq.com/docs/openai). Gemini uses max_tokens. Groq uses max_completion_tokens. A reviewed AI question may include up to three recent AI exchanges from the tab. Choose Clear AI context to reset that window. A document preview requires separate selection and confirmation. A successful document answer clears the context so its contents do not carry over. A fallback receives the same content. Never include sensitive material if any listed recipient is inappropriate. Use a synthetic prompt for a later authorized live smoke test and verify the responding provider. Do not deliberately consume a provider's quota.

### Limits and failure behavior

- Calls count before transmission. A local rolling minute or day cap skips the entry. Gemini numeric 429 RESOURCE_EXHAUSTED and Groq rate_limit_exceeded can switch to the next approved eligible provider. A recognized Gemini RetryInfo delay can extend Retry-After. Explicit daily-limit signals pause for at least 24 hours. A recognized hard quota or credential error suspends that entry for the process lifetime. Recognized temporary overloads can fall back. See [Google error guidance](https://ai.google.dev/gemini-api/docs/troubleshooting).
- Maximum two attempted providers per turn. No repeat of the same provider, account rotation or automatic retry of an uncertain network outcome. Restrictions, policy or permission denials and unknown responses stop the request. Only sanitized reasons are shown. Unsupported model IDs, API changes or unusual error bodies can still fail.
- Caps reset on restart. They cannot meter other applications, shared quotas, exact input/token-per-minute usage, pricing or the remaining remote balance. A provider may reject a request earlier. The local limits do not guarantee zero cost. Keep provider-side free-only controls and verify them again before use.

## LinkedIn post follow-up

**Monitoring is unavailable until LinkedIn approves the relevant restricted permission and the member grants it.** The [Posts API permissions table](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/posts-api#permissions) lists r_member_social for reading member posts, comments and likes. The write scope w_member_social cannot authorize reads. The separate aggregate activity endpoint has its own restricted permission listed below. No scraping or browser automation is used to fill gaps.

1. Review [single-owner sign-in and identity](CONNECTIONS.md) and [the publication checklist](DAILY-POSTS.md). Required first are an approved private app session, one verified LinkedIn member, approved native PKCE, access to the versioned Images and Posts APIs, ALPHA_LINKEDIN_PUBLISH=enabled, a supported ALPHA_LINKEDIN_VERSION in YYYYMM format and separate openid profile w_member_social approval. Posting permission does not grant read access. No Page, scraping or unofficial monitoring path exists.
2. Confirm the app has the specific restricted read product and scope for the supported API version in the LinkedIn developer portal. Set ALPHA_LINKEDIN_FOLLOW only in a future approved private process. If neither permission is available, omit this setting. Do not request broad access just to test availability.

| Setting | Additional scope required | Official request |
|---|---|---|
| status | r_member_social | [Posts API](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/posts-api) GET /rest/posts/{encodedPostURN}?viewContext=AUTHOR |
| activity | r_member_social_feed | [Network Update Social Actions](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/network-update-social-actions) GET /rest/socialActions/{encodedPostURN} |
| both | Both scopes above | Both endpoints |

3. Start the configured private mode only after approval. In Daily brief select **Review LinkedIn read permissions**. Review the complete existing and additional scope set with the same member. Authorization may permit reading more posts than the application checks. The returned scopes and identity must match exactly. A denied grant cannot be replaced by a different provider or account.
4. For each individual news post, choose whether to check it before opening the publication review. The checkbox starts off. Chat states whether follow-up is included. Only approval of that exact public post and a successful LinkedIn response with a recognized post ID can register it. Cancelled drafts, failed or uncertain submissions, pre-existing posts and manually entered IDs are never monitored.
5. Keep the tab and session active. Daily brief shows the latest available lifecycle status and aggregate likes and comments with separate verification times in UTC. Activity records update notices and a button links back to the results. Missing counts remain unavailable. No impression totals, names, comment text, email, push notifications or inferred statistics. The first check is due after five minutes. An open tab asks the local server for updates approximately every 30 seconds. The server services at most one due post per tick and never polls a post more frequently than every five minutes. Background throttling, busy requests, quota limits and sleep can delay checks.
6. **Pause automation** also pauses post reads for this session. Already running requests can finish. Resume allows the next due check. HTTP 429 pauses both read endpoints for at least 15 minutes or longer if Retry-After requires it. A 403 stops the denied endpoint. A 401 stops both. Other failures wait for a later scheduled check. Disconnect or sign out to discard monitoring state. There is no background service, refresh token or persistent watch list. The session lasts at most an hour and may end sooner.

## Evidence

The provider suite uses synthetic error bodies and an isolated loopback HTTP server. The post suite uses a synthetic clock and injected responses. No browser simulation, live grant, real key, post or external API test was used for this follow-up. Real endpoint compatibility, permission eligibility, quotas, delivery and UI behavior remain unverified.

## Groq chat with Gemini images

For chat, choose **R** in **Start Private AI.cmd** and use your existing Groq key at the masked prompt. Verify the model ID and current free allowance in [Groq Models](https://console.groq.com/docs/models) and [Groq Rate Limits](https://console.groq.com/docs/rate-limits). The key is temporary. **Start Desk.cmd** leaves AI disabled.

For images, type **/image your idea** in Alpha X. Edit the prompt, choose **Copy image prompt**, and open [Gemini](https://gemini.google.com/) in the new tab. If image creation is available to your account, paste the prompt there, generate the image, and download it. Return to Alpha X and choose **Attach image** to preview a PNG or JPEG up to 5 MB with the local LinkedIn draft. Copying and opening the link are separate steps. Alpha X does not send prompt text, keys, files or draft details to Gemini through the link.

Google lists no free API tier for Gemini 3.1 Flash Image or Flash Lite Image. A Groq key and a Gemini text key do not enable free Gemini image API calls. The Gemini website has its own account limits. Imported images remain local draft previews and are outside the current remote publishing path. [Gemini API pricing](https://ai.google.dev/gemini-api/docs/pricing#gemini-3.1-flash-lite-image)

## Optional Cloudflare image setup

Workers AI lists a 10,000-neuron daily allowance on Workers Free. Check the current terms, model availability and plan before proceeding. Shared account usage can exhaust the allowance sooner. Keep Workers on the Free plan to avoid paid overages. Alpha X cannot inspect plan or remaining neurons. [Cloudflare pricing](https://developers.cloudflare.com/workers-ai/platform/pricing/)

After separate approval, follow the Workers AI REST guide for the public account ID and a token scoped to the intended account and Workers AI. Use the official Workers AI token template. Never put the token into Chat, source or shell history. [Cloudflare REST setup](https://developers.cloudflare.com/workers-ai/get-started/rest-api/)

1. Open **Start Private AI.cmd** and choose **I**. Confirm Workers Free and permission to share reviewed image prompts. Enter the account ID and wait for the masked token prompt. Choose **U** to remove the image token before startup. **X** clears all configured providers.
2. Choose **S** to start and pair your browser. In Chat type **/image your image idea** to open the editable prompt. Choose **Review and generate image**, confirm Cloudflare as the recipient, then enter the displayed number in the console.
3. Review the JPEG in Chat. **Use in local LinkedIn draft** attaches it for a local preview. The supported remote post workflow still requires the app's dated headline graphic and a separate per-post approval. Review rights and quality before sharing an image.

The adapter uses the fixed FLUX.1 schnell model at four steps with no redirects or fallback. It sends only the reviewed image prompt. It allows two attempts per process session with a one-minute minimum between attempts. Quota or authorization rejection stops further image attempts for that session. Launcher exit clears the protected token. API credentials, a real image request and browser preview remain unverified. [FLUX model and request format](https://developers.cloudflare.com/workers-ai/models/flux-1-schnell/)


