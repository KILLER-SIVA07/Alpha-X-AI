# Alpha X Personal AI daily LinkedIn follow-up

For optional post status and activity checks see [the separate permission checklist](LIVE-SETUP.md#linkedin-post-follow-up). The default is off. Even after a grant, select checks for each post before approving it in Chat. Pause automation suspends future checks.

## Review a daily draft

The current collector uses BBC general and technology feeds for private reading, NIH NIDCR for health research, and NASA and JPL for science. It caches successful fetches for an hour in the process and labels each source with retrieval time and freshness. BBC items stay out of automatically prepared public drafts. NASA, JPL and NIH items still need a rights and accuracy review before publication. [BBC terms](https://downloads.bbc.co.uk/usingthebbc/bbc_terms_of_use.pdf#page=20) · [NIH NIDCR feeds](https://www.nidcr.nih.gov/about-us/nidcr-rss-feeds) · [NASA feeds](https://www.nasa.gov/rss-feeds/) · [JPL feeds](https://www.jpl.nasa.gov/rss/)

Each check displays the UTC retrieval time and distinguishes unavailable feeds from feeds with no eligible entries. Duplicate links are suppressed within the digest, ignoring fragments. The brief clears prior results when a check fails and keeps any existing editable draft. Retrieval history is not stored between sessions. Different URLs for the same story can still appear. The app cannot resolve conflicting accounts of events.

Open Daily brief and choose **Check now**, or type **/news** in Chat. For unattended local checks, select **Daily at**, choose a Windows local time and save the schedule. Checks run while the Alpha X server console remains open, including when the browser tab is closed. **Pause automation** prevents new scheduled checks. One attempt is reserved per local date, including across restarts. A failed attempt can be retried manually. Open the finished brief from Chat while the server is still running. The result stays in server memory. Closing the console discards the result and stops checks until the next launch.

The broader digest may include items up to 14 days old. A publishable draft requires a dated story from the last 48 hours. It uses the most recent eligible headline and optionally a second category. The text combines source headlines, links, UTC publication dates and a suggested personal perspective. It does not read the full articles or independently verify them. Check accuracy, reuse rights and whether the wording represents your opinion.

Each draft includes a locally rendered 1200 × 627 PNG based on its lead headline, category, domain and date. This is a typographic news graphic, separate from the interface icons. It needs no external image service or payment. AI-generated scene illustrations are not configured. Custom JPEG and PNG attachments remain local only.

The first draft fills an empty editor. An existing draft is preserved until you choose Load latest news draft and graphic. Keep the lead headline and each source date and URL intact. Edit the commentary as needed. **Review locally in Chat** never authorizes publication. Drafts are temporary. The server retains at most eight recent candidates in memory and rejects stale or expired candidates. Reloading loses browser edits.

## Publishing remains off in this build by default

Do not configure or grant anything during development. Future activation requires a separate decision for every prerequisite below.

1. Establish the private owner session and one verified LinkedIn identity as described in [CONNECTIONS.md](CONNECTIONS.md). Confirm native PKCE entitlement, the [Share on LinkedIn product](https://learn.microsoft.com/en-us/linkedin/consumer/integrations/self-serve/share-on-linkedin), member identifier compatibility, access to the versioned [Images API](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/images-api) and [Posts API](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/posts-api). Stop if access or free availability is uncertain. No Page or organization is targeted.
2. Only after approval, an operator would supply ALPHA_LINKEDIN_PUBLISH set to enabled and ALPHA_LINKEDIN_VERSION set to a currently supported six-digit YYYYMM version to the private process. The version format check cannot establish actual API support.
3. Request personal posting permission in Daily brief. This is a separate OAuth review for openid, profile and w_member_social on the same account. The latter also permits comments and likes, which this application does not implement. A different identity is rejected.
4. Review public post in Chat displays the personal member, public audience, caption, image and alternative text. Approve and publish publicly is a single-use instruction to upload and create this specific post immediately. Cancel, edits, expiry after two minutes or a changed identity require a new review. Neither a scheduled check nor a generic chat response can approve a post.
5. The backend reserves a fingerprint of the member and caption before uploading. It initializes an image, accepts only the expected HTTPS LinkedIn upload host and path, uploads the reviewed PNG and submits one public member post. [Reserved punctuation is escaped](https://learn.microsoft.com/en-us/linkedin/marketing/community-management/shares/little-text-format). Only HTTP 201 with a recognized post ID is reported as accepted. Confirm public visibility separately. Processing delays can prevent acceptance. The posting scope alone does not guarantee image status or post-read access.

## Failures and verification

There is no automatic retry. After an error, verify the member's profile and account directly before considering another post. A failed attempt may leave an uploaded image or an uncertain publication. Local markers in .desk-local/post-attempts block identical member and caption pairs even after restart or a failed upload. Edited wording changes that fingerprint. This is conservative local duplicate protection, not distributed exactly-once delivery. Do not remove markers to retry blindly. Protect this directory and keep the prototype on loopback.

Run build.cmd then Desk.exe post-test for offline fixtures. Synthetic feeds, identity responses, token substitutes, upload transport and an in-memory reservation set exercise the backend. No browser or real API runs. Live feeds, consent, application permissions, image processing, publication, browser controls, delivery timing and post analytics remain unverified. Before any live pilot, separately review session protection, consent, the member destination, persistence and failure reconciliation.


