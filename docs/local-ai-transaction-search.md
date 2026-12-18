# Optional local AI transaction search

Transactions keeps its regular search form. A separate **Search in plain language**
bar prepares a typed filter preview; it does not retrieve or change transactions.
**Use these filters** applies the proposal to the existing URL-backed search and
fills the regular controls. There is one result list, with the same paging, totals,
export, saved-filter and unsaved-edit behavior. Declining the existing navigation
guard keeps the edit and AI preview intact.

## Supported first version

- Date ranges, today/yesterday, calendar month/year, previous month/year and past
  days. Relative dates are resolved in regular code using the household time zone
  and server clock. The preview contains fixed inclusive dates, not a moving period.
- Existing household categories/subcategories, category type, uncategorized-only
  and literal description substrings. A parent category includes its subcategories
  through the ordinary transaction query, not model-generated database logic.
- Signed amount limits, inclusive or strict. “Over 50” is `> 50`; “at least 50” is
  `>= 50`. Equality uses matching inclusive minimum/maximum. Negative amounts stay
  negative; no absolute-value or refund-sign guess is performed. Select a currency
  in the regular controls before asking AI for amount limits.
- In natural-language requests, comma-separated thousands and dot decimals are
  supported (`over $1,000.50` → `> 1000.50`). The regular numeric controls still
  use ungrouped decimal strings. Known malformed/ambiguous numbers, negated amount
  comparisons and OR ranges get guidance before any model call; they are never
  shortened to a valid numeric prefix. Repeated AND limits must match the
  strongest lower/upper bounds. Quoted descriptions are not scanned as filter
  instructions (for example, `description contains "over 50 last month"`). These
  are narrow independent checks, not general language-understanding guarantees.

Applying replaces date/category/description/amount choices. Account, budget
inclusion, currency and Spending only remain as set in the regular controls. The
preview shows those retained values and full parent/subcategory paths. A proposed
Income/Transfer type cannot be applied while Spending only remains selected;
change that regular control and preview again. Unmentioned replaceable filters
are cleared, not silently retained. Requests to change those preserved choices, alter
data, group/summarize/sort, express disjunction/fiscal periods, or use ambiguous
refund/currency semantics must return an unsupported/clarification result. The
model can still make semantic mistakes; confirmation and human review are required.

Regular amount filters work without AI. They compare each transaction's stored,
signed amount in its native currency, with no conversion. Counts, per-currency
totals, export, URL/history, pagination and saved filters use the same limits.
Limits fit decimal(18,4): 14 whole digits and up to four decimal places. Decimal
strings are preserved through the browser; client validation compares scaled BigInt
values and server/SQL comparisons use decimal, not floating-point money arithmetic.
Empty/reversed ranges and strict endpoints without a bound are rejected.

## Privacy, bounds and authorization

`POST /api/households/{householdId}/ai/transaction-search`

```json
{ "query": "Groceries over $50 last month", "currency": "CAD" }
```

Authenticated confirmed-email household viewers may request a read-only preview.
Membership and the shared admin AI switch/version are checked before and after
inference. A changed switch, revoked membership or changed category catalog discards
the response. The browser invalidates requests/previews when manual filters, URL,
household, role, user or readiness change. Cancel is best effort; no automatic retry.

Only the user's request, permitted household category names/IDs/types, reference
date and selected currency go to the fixed local model. No transaction rows,
account details, totals, private notes, bank file or conversation history are sent.
BudgetApp does not log/store the prompt or model reply. The proposal itself is not
saved. Accepted **ordinary filters** appear in the URL as normal; do not put secrets
in search text, since a description filter can appear in browser history or an
explicitly saved preset. The optional bar makes no automatic model call while typing.

Bounds: 500 single-line characters, 4 KiB request body, at most 64 categories and
8 KiB serialized catalog, 4,096 context tokens, 768 output tokens, existing configured
timeout and 64 KiB response cap. Mapping/search/status share one per-process gate;
mapping and search share the existing six-per-user-per-minute AI limiter. Strict
JSON fields, known category IDs, ordinary search validators and server-side error
messages constrain replies. No SQL, execution tools, general prompt or arbitrary
model/URL endpoint is exposed. Search runs only through the existing visibility
predicate after the user accepts filters.

Known limitation: the full category catalog must fit those bounds, even for a
description-only request. Larger catalogs currently require regular search.
This remains a follow-up; no category choices are silently truncated or omitted.

The admin privacy explanation covers both payloads. "Local" means Ollama on the
BudgetApp server, not on each visitor's device; anything typed into the request
is included, even if the user types a sensitive value themselves.

See [local AI configuration and admin switch](local-ai-column-mapping.md). The saved
installation switch and operator hard block affect both AI helpers. The existing
`20261017203000_AddLocalAiSwitch` migration is required; amount filters/search add
no further schema migration. No migration is applied by the implementation.

## Verification

Automated coverage includes calendar/leap-year resolution, exact signed/strict
bounds, malformed/unsupported/ambiguous plans, authorization/CSRF, switch changes,
read-only responses, preview/cancel/accept, guarded application, context changes,
ordinary filters, URL/saved-filter round trips, SQL translation, paging/totals/export
reconciliation, mixed currencies and another user's invisible personal account.
Tests use disposable databases, fake email and fake model responses.

The initial real-model smoke test exposed a rolling-month and inclusive-limit
misinterpretation. The prompt was corrected and independent narrow English checks
now reject those known shifts; these checks do not claim universal language
verification. Re-running the fixed synthetic suite against installed local
`qwen3.5:4b` passed: Groceries `> 50` in September 2026 (5.20 s), exact `-50.0001`
on October 1 (4.34 s), and an unsupported delete request. Only synthetic inputs
were used. This is a tiny smoke test, not a general model-accuracy guarantee.

```powershell
dotnet run --project tools/LocalAiMappingProbe -- --synthetic-search-only
```

The probe constructs an enabled adapter only for these fixed tests; it does not
change the saved app switch, contact a database or download a model. Full automated
verification and human browser/mobile/keyboard acceptance are separate. See the
permanent manual QA plan; no production access, deployment or real email is needed.

### Verification record (2026-10-17)

- Full backend: **812 passed**, zero skipped. Includes the AI switch's EF snapshot/
  script check and SQL Server query translation without a real SQL connection.
- Full frontend: **1,000 passed** across 84 files; final affected UI/filter suite:
  **129 passed**. Client production build passed; lint passed with existing warnings.
- Real local-model synthetic probe passed after the correction described above.
- Human browser/mobile acceptance remains unchecked. No app migration, saved AI
  setting, production access, commit, push, merge or deployment was performed.

### Search-hardening follow-up verification

- Full backend: **845 passed**, zero skipped, including complete-number checks,
  quote handling, repeated/contradictory limits and pre-inference rejection tests.
- Full frontend: **1,006 passed** across 84 files using `npm test -- --maxWorkers=2`.
  The initial concurrent run had one account-page wait failure; that file's 29
  tests passed in isolation, then the entire bounded-worker rerun passed. No
  unrelated account code or test timeout was changed.
- Client production build and lint passed (existing lint warnings only).
  `git diff --check` passed. Permanent manual cases were added for these changes.
- Live-model probes and human browser/mobile acceptance were not rerun for this
  follow-up. No migration, saved switch, production data, commit or deployment was
  changed. The large-category-catalog limitation above remains open.
