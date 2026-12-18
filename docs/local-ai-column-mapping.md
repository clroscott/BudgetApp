# Optional local AI column mapping (#21)

The same local adapter/switch also supports the separate
[transaction-search helper](local-ai-transaction-search.md). Its typed prompt,
limits, signed-amount semantics and verification are documented separately.

This branch includes the backend adapter and optional CSV/Excel mapping UI. There
is no chat UI or automatic save, staging or approval. CSV and Excel inspection,
saved profiles and manual mapping continue to use normal code. Human acceptance
and broader model evaluation remain required before treating #21 as complete.

## Import-page workflow

1. Select the account/file, and preview Excel/select one worksheet as usual.
2. For a new file structure, the normal mapping form offers **Suggest mapping
   with AI**. It makes no AI request until clicked. Known structures and saved
   profiles continue to bypass this step; AI is not a prerequisite.
3. Only the inspected column names are sent through BudgetApp to the configured
   local model. No file bytes, preview cells or account details are sent to it.
4. Review/edit the five suggested columns. The source-value preview is **raw,
   not parsed or converted**; original worksheet/file row numbers are retained.
   Missing/contradictory/reused/nonexistent/balance-as-money choices cannot be
   accepted. Warnings can be expanded. A complete suggestion can still be wrong.
5. **Use these mappings** copies only Date, Description, Amount, Debit and Credit
   into the manual form. It preserves profile name, categories, account, sign
   convention and date/number formats. Keyboard focus returns to the mapping form.
6. Check those settings, then use the existing **Save profile and upload** action.
   Uploaded rows remain drafts; review/approval is unchanged and always separate.

Cancel AI or Keep manual mapping discards only the proposal. Manual edits remain
usable while inference runs, and no response applies itself. File, worksheet,
account, household or user changes invalidate pending proposals; cancellation is
best effort at the provider. AI failure never changes the mapping or starts a
retry. Suggestions/previews are not stored in localStorage or server history.

## Off switch and manual bypass

`Ai:Enabled` defaults to **false** and is the initial value until an administrator
saves a choice. The saved database setting then takes precedence across restarts.
`Ai:ForceDisabled=true` is the operator's hard block, regardless of the saved
choice. With AI disabled, no new model requests occur; an already-running request
may finish computing, but its reply is discarded after a switch/version change.
Normal inspection/import does not resolve or call the AI provider. Even malformed
model/port settings are ignored while disabled so the off switch cannot break the
rest of the app. AI errors, timeouts and rate limits are isolated from the normal
inspection/staging endpoints. No cloud fallback or background retry exists.

To enable for an intentional Development test, use server-side Development User
Secrets or process configuration:

```json
{
  "Ai": {
    "Enabled": true,
    "ForceDisabled": false,
    "Model": "qwen3.5:4b",
    "Port": 11434,
    "TimeoutSeconds": 60
  }
}
```

Restart the backend after configuration changes. After an administrator has saved
a choice, changing `Ai:Enabled` does not override that choice. To force all calls
off at the operator level, set `Ai:ForceDisabled=true` and restart all backend
instances; keep local model/port/block configuration consistent across instances.
No configuration was enabled or changed in User Secrets by this implementation.
The import UI makes AI an explicit optional action and always retains manual
mapping. Application administration → **Local AI** (`/admin/ai`) shows the server's
enabled/model/installed status and provides **Turn AI on/off**. This requires the
existing application-administrator MFA policy, current password, fresh action-bound
MFA proof, reason and explicit confirmation. Both installation owners and support
administrators may operate it. Household roles grant no permission. No installation
button, model selector, remote endpoint editor or arbitrary configuration editor is
provided. Model availability is read separately, so a failed Ollama probe cannot
prevent turning AI off.

The switch lives in `ApplicationAdministrationState`, not a per-process flag or
configuration-file write. Reads are uncached. A locked transaction commits the
versioned choice and private administrative audit atomically. The existing action
ledger prevents replay/lost-response requests from repeating a mutation. The audit
action identifies an installation AI change; its target ID is the acting operator,
not an affected financial user. No user/session change or notification email is
performed (email MFA verification still uses the operator's existing method).

Apply **`20261017203000_AddLocalAiSwitch`** to the intended development/deployment
database before using this branch. It adds nullable `AiEnabled` and concurrency
version `AiSettingsVersion` to the singleton administration-state row, preserving
existing configuration behavior until the first saved choice. This implementation
does not apply migrations to any local or production database.

The model must already be installed. Only `127.0.0.1` and the configured port are
used; caller-supplied URLs/models, redirects, environment HTTP proxies and model
names containing `cloud` are disallowed. This does not change Ollama's own global
cloud setting or authenticate a third-party local proxy: operators remain
responsible for their loopback service and local-only setup. On another host,
127.0.0.1 means that backend host, not a visitor's laptop. Public AI-hosting design
is not part of this work. API keys never belong in Vite/browser configuration.

## Endpoints

`POST /api/households/{householdId}/ai/column-mapping`

```json
{
  "accountId": "YOUR-PERMITTED-ACCOUNT-ID",
  "headers": ["Booking Date", "Narrative", "Money Out", "Money In"]
}
```

Requires authenticated, confirmed-email access, antiforgery header and existing
import permission. Household Viewers can request for their own active personal
account, not a household account or another member's private account. Membership,
visibility and account state are checked before inference and again afterward.

The response contains a typed `mapping`, `isComplete`, `warnings`, and
`requiresConfirmation: true`. Missing fields stay null. A conservative English
date-header heuristic clears an AI-selected date when multiple possible dates
exist; it does not claim to detect all ambiguity or languages. UI code must never
interpret `isComplete` as permission to save, stage or approve anything. Final
profile/import validators remain authoritative, including date formats, decimal
culture, signs, currency and parser preview. This API infers none of those.

`GET /api/admin/ai/status` requires the existing application-administrator policy
(including MFA). It reports only provider/configured model/installed availability,
not an unrestricted model catalog, prompts, host paths or settings editor. When
disabled it returns status without contacting Ollama. No install/download endpoint.

`GET /api/admin/ai/settings` uses that same policy and no-store behavior. It returns
effective `enabled`, saved/default `requestedEnabled`, `serverBlocked`, configured
model and optimistic `version`, without contacting Ollama. Writes use existing
`/api/admin/actions/prepare`, `/resend` and `/complete` with `EnableLocalAi` or
`DisableLocalAi`. `targetUserId` must be the operator, `version` must be the current
AI-settings version, and the proof is bound to the operation/action/reason/version.
After a lost response use `/api/admin/actions/{operationId}`; never blindly repeat.

Responses use `Cache-Control: no-store`. No prompts, headers, model replies, sample
rows or financial values are persisted or logged by BudgetApp. Operational logs contain safe
outcome/timing metadata and caller identifiers only; there is no fake financial
audit entry for a read-only suggestion. Normal later saves retain their own audit.

## Bounds and errors

- Headers only: no workbook, CSV bytes, preview rows, financial records or account
  details are sent to the model. 1–32 distinct nonblank headers, 128 characters per
  header, 1,024 UTF-8 bytes total; duplicate normalized names/control characters
  rejected. HTTP request limit 16 KiB.
- Local inference: 2,048-token context, 384 output tokens, temperature zero,
  thinking requested off, five-minute keep-alive, configured timeout 1–120 seconds.
- One active provider request per backend process, no waiting work queue. Six
  suggestion requests per user per minute by default. The semaphore is not a
  distributed limiter; multiple backend replicas need a reviewed shared limit.
- Provider envelope capped at 64 KiB even without Content-Length. Require finished
  assistant output from the configured model, exact five JSON fields, string/null
  values, no duplicate/extra fields, exact supplied header names, no reused columns,
  no combined-amount plus debit/credit conflicts, no English balance column as money.
  Schema validation does not guarantee correct semantic mappings or defeat all
  prompt injections; no model tools or execution abilities are exposed.
- Disabled/unreachable model: 503. Busy or per-user rate limit: 429. Timeout: 504.
  Unusable reply: 502. Invalid inputs/archived account: 400. Permissions: 403/404.
  Provider details/bodies are never returned. Caller cancellation is propagated;
  local service cancellation is best effort, not proof Ollama stopped computing.

## Verification

Automated tests use fake provider responses and disposable SQLite databases, never
live email/Production data. They cover typed requests, response bounds, malformed
and truncated output, schema/invariant validation, cancellation, timeout/busy
handling, local-only configuration, access/CSRF, privacy, rate limits and normal
CSV inspection/staging when AI is disabled, rate-limited or failing.

Optional real adapter smoke test (fixed synthetic headers, no database or download):

```powershell
dotnet run --project tools/LocalAiMappingProbe -- --synthetic-only
```

This separately constructs an enabled adapter for the probe only; it does not
enable AI in BudgetApp. The tiny synthetic suite is not a general accuracy claim.
Broader held-out evaluation and user-confirmed UI preview are required before
calling #21 complete. No database migration, deployment or real-data AI test is
required for the inference/UI behavior. The later admin-switch addition does
require the additive migration described above.

### Backend foundation verification (2026-10-17, before UI additions)

- Backend build: passed, zero warnings/errors. Full backend tests: 790 passed,
  including 43 AI-focused cases. No tests require a running Ollama instance.
- Full frontend: 927 passed; client build and lint pass (existing lint warnings).
- Real C# adapter probe: three synthetic checks passed against the installed
  local qwen3.5:4b model. Split amount mapping 7.81 seconds including initial
  request overhead; subsequent combined/ambiguous examples 1.17/1.21 seconds.
  Ambiguous date is cleared by backend validation, not assumed resolved by AI.
- No browser UI was added or claimed tested. Human acceptance and broader
  held-out AI evaluation remain unchecked. No live financial data, database
  migration, Production access, deployment or real email was used.

### Import UI batch verification (2026-10-17)

- Added component/transport/page tests for optional requests, explicit acceptance,
  editable proposals, raw previews, preserved manual settings, cancellation,
  context changes, unavailable/busy/timeout responses, and privileged status reads.
- Client TypeScript/production build and lint passed (existing lint warnings).
- Focused Vitest execution was attempted with one worker. The existing 10 Excel
  cases passed at that point; the four other selected suites could not start due
  to the sandbox temporary-file ENOENT error. Additional page integration cases
  were added afterward. **The new UI suites and full suite are not verified.**
- No approval/escalation was requested while the user was away. Re-run affected
  and full frontend tests in the normal development terminal before merge. The
  backend code has not changed since its earlier passing verification above.
- Human browser/mobile/keyboard acceptance is still unchecked. No machine setting,
  database, GitHub board, deployment or real-data AI request was changed by this
  UI batch. All changes remain uncommitted on `codex/21-local-ai-api`.

### Administrator switch addition (2026-10-17)

- Added durable on/off control, existing password/fresh-MFA confirmation, private
  audit, version conflict handling, idempotency/lost-result lookup, independent
  settings/model reads, an operator hard block, and in-flight result invalidation.
- Added regression coverage for both operator roles, ordinary/password-only users,
  CSRF, invalid password/proof, stale version, replay after later changes, invalid
  model/block behavior, manual imports and UI failure/confirmation paths.
- Client build and lint passed. Backend build/tests, new UI test execution, the
  EF migration/model check and human QA still need normal-terminal verification;
  the previous sandbox failures are not treated as passing tests. Earlier backend
  verification above predates this switch and is not verification of these changes.
- Static comparison confirmed the migration target-model body matches the updated
  snapshot. This is not a substitute for the added EF model/script regression test.
- No migration, saved AI choice, machine setting, deployment or real email was
  applied by implementing this feature. No commit/push/merge was performed.

### Follow-up verification with transaction search (2026-10-17)

The sandbox-only verification gaps above have now been checked in approved normal
test runs: full backend **812 passed**, full frontend **1,000 passed**, latest
affected frontend **129 passed**. Build and lint pass (existing lint warnings).
The new AI-switch EF snapshot/script regression passes without connecting to SQL
Server. No migration or saved switch was applied to an application database.
Human browser/mobile/keyboard acceptance is still pending; see the regression plan
and [transaction-search verification](local-ai-transaction-search.md).

References: [Ollama chat API](https://docs.ollama.com/api/chat),
[structured outputs](https://docs.ollama.com/capabilities/structured-outputs),
[local-only configuration](https://docs.ollama.com/faq#how-do-i-disable-ollamas-cloud-features).
