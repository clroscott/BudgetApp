# Manual QA and Regression Test Plan

Use this living checklist to verify BudgetApp before a release. Update it whenever
a feature adds a user workflow or a defect reveals a regression case that should
never be missed again.

This plan is for normal feature testing and regression testing in Development or
Scratch. It is deliberately more thorough than the short Production smoke test in
the [local Production deployment checklist](local-production-deployment-checklist.md).

## When to use this plan

- **During feature development:** run the checks for the changed workflow and any
  directly affected workflows.
- **Before merging:** run the changed-workflow checks and the Critical Regression
  section.
- **Before a release:** run the complete checklist against `BudgetAppDb_DEV` or a
  disposable `BudgetAppDb_Scratch` database.
- **After Production deployment:** run only the safe smoke tests in the deployment
  checklist. Do not perform the full destructive regression suite in Production.

## Product acceptance and internet-hosting preparation

The manual pass is also the owner's opportunity to go through every workflow and
record what they like, dislike, find confusing, or want improved before hosting
the app on an internet-accessible address (even with restricted registration/access).

- [ ] Review each page/workflow as a user, not only as a pass/fail test. Record
      confusing wording, excessive steps, layout/readability problems, missing
      guidance, and useful improvements with the page and reproduction/screenshot.
- [ ] Separate functional defects, privacy/security concerns, usability preferences,
      and new feature ideas. Decide which are required before internet hosting and
      which can wait; do not treat every visual preference as a release blocker.
- [ ] Create/link actionable board items and retest required fixes. Record known
      limitations instead of silently considering an untested flow complete.
- [ ] Complete the separate actual-host deployment/security/recovery checks before
      exposure. Liking the UI or passing this checklist alone does not establish
      internet-hosting readiness. Hosting #107 and encryption #151/#204 remain deferred.

## Test run record

Copy this block into the pull request, release notes, or a dated QA record.

```text
Test date:
Tester:
Branch / commit:
Build or release:
Environment: Development / Scratch
Database:
Browser and version:
Screen sizes tested:
Result: Pass / Pass with known issues / Fail
Failed or skipped checks:
Related issue links:
Usability/visual feedback:
Required before internet hosting:
Later improvements / accepted limitations:
Notes:
```

## Saved transaction filters (#155)

- [ ] Apply a search using account, date mode, category/subcategory, description,
  currency, budget inclusion and spending-only. Save a named preset. Reload and
  apply it; all choices, all-page totals and exported results match the search.
- [ ] Repeat with uncategorized, all dates, a fixed date, a fixed month (including
  leap February), a fixed range, and a rolling past-X-days period. Reapply rolling
  filters later: dates move with the local calendar, fixed choices do not.
- [ ] Apply from page two: results start on page one. Change filter controls but
  do not apply: export still uses applied filters and saving a preset is blocked.
- [ ] Rename and delete presets. Duplicate names ignoring case are rejected.
  Deleting a preset leaves the current results and all transactions unchanged.
- [ ] Another member (including Owner/Admin) cannot see your presets; a Viewer
  can manage their own. Switch households: presets never carry into another
  household. Verify isolation again after signing out and changing users.
- [ ] Deactivate a referenced account/category: historical filtering still works.
  For removed/inaccessible references, apply stages the original selections with
  explained warnings, keeps current results, and blocks applying unchanged
  invalid selections. Explicitly choose valid/all selections and apply again.
- [ ] Cancel preset application while a transaction/inclusion edit is unsaved:
  edits, filters and results remain intact. Name/rename edits also warn on route
  changes, refresh and household switching; canceled navigation keeps them.
- [ ] Simulate failed initial list load and refresh: no false empty state or
  enabled stale actions; retry is available. Failed creation/rename keeps names;
  retry after a lost creation response does not create duplicates. Concurrent
  rename/delete returns a conflict with reload guidance.
- [ ] Open annual overview drill-down, then apply a different preset: report
  mismatch is explained. Restore report filters and return to the original year
  and scope through `/budgeting/annual-overview`. No origin metadata is saved.
- [ ] Keyboard-test selector, apply, details, naming, rename and delete controls.
  Check visible focus, screen-reader labels/status messages, narrow widths and
  200% zoom. Long preset names must not cause horizontal page overflow.

## Test data and roles

Prepare reusable non-Production test data:

- [ ] An owner account with an established household.
- [ ] A second account that can accept an invitation and act as a household member.
- [ ] A viewer account for read-only permission checks.
- [ ] Two households available to a multi-household user.
- [ ] At least one shared account and one personal account.
- [ ] Active and deactivated categories, including root categories and subcategories.
- [ ] A small valid CSV containing income, spending, duplicate candidates, and
      uncategorized descriptions.
- [ ] A malformed CSV for validation testing.
- [ ] Draft, Active, and Closed monthly budgets where practical.
- [ ] Annual targets covering overall-category and subcategory budgeting modes.

Do not use real financial information, passwords, tokens, or Production exports as
ordinary QA fixtures.

## Entry checks

- [ ] The intended branch and commit are checked out.
- [ ] There are no unexplained local changes.
- [ ] Development starts against `BudgetAppDb_DEV`, or the test explicitly uses
      `BudgetAppDb_Scratch`.
- [ ] Startup logs identify the expected environment and database.
- [ ] Required database migrations have been applied to the test database.
- [ ] The client production build succeeds.
- [ ] Client lint succeeds.
- [ ] Automated tests pass, or every existing failure is recorded and understood.
- [ ] Browser developer tools show no unexpected errors on initial load.

## Backend dependency maintenance

- [ ] Update EF Core providers, Design references, Identity integration, and the
      local `dotnet-ef` manifest together. Restore without downgrade warnings or
      conflicting EF assemblies; check transitive/native SQLite dependencies.
- [ ] Restore local tools and verify the pinned EF version. Discover migrations
      with `--no-connect` in Testing configuration with disabled email and a dummy
      connection string. Do not apply migrations or use a real database for this
      dependency-only check. CI runs the same offline discovery.
- [ ] Run backend tests, frontend tests, lint, and client/solution builds. Include
      transitive dependencies when checking NuGet advisories; investigate rather
      than suppress warnings. Record any remaining warnings or skipped checks.
- [ ] In Development/Scratch, smoke-test sign-in, loading household budgets and
      transactions, and saving/reloading one disposable edit. Recheck ordinary
      authorization boundaries. Dependency-only updates must not add migrations
      or change existing financial records.

## Frontend dependency and Node compatibility

- [ ] From a clean install on a supported Node 24 patch, run `npm.cmd ci`, client
      lint/build, and all client tests. CI must also build/test on Node 22; both
      lines must meet the client package's declared patch minimums.
- [ ] Verify `package.json` and `package-lock.json` agree on the jsdom dependency
      and Node engine range, and that setup documentation matches. Unsupported
      Node versions must receive an engine error, not a misleading DOM/test error.
- [ ] After a jsdom upgrade, keep keyboard/focus, tutorials, MFA entry, navigation,
      and import-review regression tests enabled. Fix actual compatibility issues
      without weakening assertions or granting browser-like layout to jsdom.
- [ ] Confirm a normal Development start still works on the developer's supported
      Node installation. These tool/test updates must not alter financial data,
      require database migrations, or change the published app's configuration.

## Critical regression checklist

Run this shorter section before every merge, even when the change appears isolated.

- [ ] Application starts and the health endpoint succeeds.
- [ ] A registered user can sign in and sign out.
- [ ] Unverified users reach the dedicated confirmation page instead of app-data
      pages. Direct data APIs are blocked; existing data is preserved and verified
      recipients regain access and can accept matching invitations (#149).
- [ ] Refreshing an authenticated page preserves the expected session and route.
- [ ] Dashboard loads for the selected household.
- [ ] Sidebar navigation reaches every primary and Settings page and can scroll.
- [ ] The current household is clearly identified and household switching works.
- [ ] A user cannot see another household's data.
- [ ] A user cannot see another member's personal accounts or personal budget data.
- [ ] Account, category, transaction, monthly budget, and annual target pages load.
- [ ] A small CSV can be staged, reviewed, and completed without duplicate official
      transactions.
- [ ] Transaction filters return plausible results and CSV export matches the
      visible filters.
- [ ] A Draft monthly budget can be edited, saved, refreshed, and reopened with the
      same values.
- [ ] No unexpected error or fatal entry appears in the server log.

## Authentication and recovery

- [ ] Registration with valid details requests confirmation, signs in with the
      just-entered credentials, and reaches the verification gate without typing
      the password again. Passwords are not saved in browser storage.
- [ ] Duplicate registration has the same public status/message and sends no extra
      registration message. Incorrect credentials retain generic guidance; correct
      credentials use the normal sign-in behavior. A temporary sign-in failure
      offers manual sign-in/recovery without creating or mailing twice.
- [ ] Login succeeds with valid credentials.
- [ ] Login fails with an incorrect password without revealing sensitive details.
- [ ] Logout ends the authenticated session.
- [ ] Protected pages redirect an unauthenticated visitor to login.
- [ ] Password recovery always shows the same confirmation for existing and unknown
      email addresses.
- [ ] An existing account produces a password-recovery message in the configured
      File outbox or SMTP recipient inbox.
- [ ] The recovery link uses the configured public base URL.
- [ ] A valid recovery link resets the password and allows login with the new one.
- [ ] An invalid or expired recovery token is rejected without changing the password.
- [ ] No password, reset token, or secret is written to normal client-visible data or
      routine logs.

## Application administration / account support (#130)

Setup: `docs/application-administration.md`. Use disposable Development accounts and
the audit/grant migrations. Never test recovery against real users or production.

- [ ] No database grants: no account automatically becomes an app admin. Legacy
      configured administrator IDs are ignored and cannot bypass the database grants.
      Ordinary users and household Owner/Admin users cannot access any `/api/admin`
      GET/POST even by direct URL or a modified browser navigation flag.
- [ ] Run the email-based initial-owner tool: inspect Development server/catalog,
      explicitly confirm, and verify private audit/notification. Cancellation, missing
      account, unconfirmed email, disabled MFA or a second setup cannot grant access.
      There is no browser-accessible bootstrap endpoint. No UUID lookup is required.
- [ ] Password-only/no-MFA sign-in cannot
      access operator APIs. Enable/complete MFA, then enter via sidebar or Account
      settings; the page is also reachable without household membership.
- [ ] Search/status returns only basic account/security metadata. App-admin access
      does not grant access to another household's financial APIs or activity.
- [ ] Open Application administration → Users: existing users appear without typing
      a search. Check 20-row pagination, optional name/email filtering, filter retention
      across pages, Show all users, and verified/unverified/MFA/role/lockout labels.
      Ordinary users and password-only sessions cannot view the directory by direct URL.
- [ ] User-row Account support/Manage administrator access shortcuts select the right
      account with fresh server data and no automatic action or MFA request. Only owners
      see access-management shortcuts. Failed linked loads stop loading and offer retry.
      Canceled navigation away from existing support/access drafts preserves them.
- [ ] Directory initial/refresh failures are not reported as zero users; stale lists
      explain the refresh failure and disable shortcuts. A 401/403 hides retained rows.
      Verify keyboard, screen-reader labels, narrow widths and 200% zoom.
- [ ] Search, selected-account and audit loading/failure/empty/stale states are
      distinct. Failed refresh disables actions; revoked access hides retained data.
      Keyboard, labels, route title/skip link, narrow layouts and 200% zoom work.
- [ ] A support action requires a reason, the operator's current password, and fresh
      MFA. Prepared target/action/reason cannot be changed without starting again.
      Wrong user/action/version/code, expired codes and canceled confirmation do not
      execute the action. Resend/starting over does not reset attempt limits.
- [ ] Password-reset mail goes only to the account's verified email; no password is
      exposed/assigned by the operator. Resetting it leaves MFA on and invalidates
      old sessions as the existing recovery flow specifies.
- [ ] Sending/opening MFA recovery does not reset anything. Only the delivered,
      unexpired latest link plus the recipient's current password completes it.
      Old recovery codes/pending logins/sessions then fail; ten new codes appear once.
      MFA stays on; recovery does not auto-login or modify financial data.
- [ ] Replaced/used/expired/undelivered links, changed email/password, revoked actor
      grant/session, and actor MFA disabled are rejected. Wrong recipient passwords
      are limited by Identity lockout. There is no lost-email/no-codes recovery bypass.
- [ ] Session revocation invalidates existing sessions immediately, preserves all
      financial/account/MFA data, and attempts a private notification. Notification
      failure does not claim the revocation failed or automatically repeat it.
- [ ] Self/other application-administrator accounts cannot be changed by support tools.
      There are no impersonation, arbitrary email, deletion or
      unconditional MFA-disable controls.
- [ ] Only installation owners can list/manage administrators. Support admins and
      household owners cannot grant/revoke roles, including by direct API calls.
      New grants require verified email and MFA; account/grant version conflicts,
      altered action details, wrong/expired proof and canceled confirmation do not write.
- [ ] Grant, promote/demote and remove administrators without restarting. Affected
      sessions/proofs become invalid; new login reflects current privileges. Reasons,
      actor/target, result and notification failure stay in the private audit only.
      A failed notification does not undo or repeat a committed grant.
- [ ] Keep the last eligible installation owner: reject removal, demotion and MFA
      disabling. With another eligible owner, own-role removal signs out predictably.
      Concurrent SQL Server owner-removal/MFA-disable requests cannot leave zero
      eligible owners. Directly clearing grants does not reopen bootstrap.
- [ ] All executions and completed recovery are in the private administrative audit,
      not household activity. Reasons contain no credentials/financial details. Codes,
      links and passwords are absent from audit/API metadata/browser storage/safe logs.
- [ ] Simulate a lost response: Check recorded result performs only a read. Repeat
      the same operation UUID: no duplicate email/write. Check real SQL Server
      concurrent submissions: a recovery link/code is consumed at most once.
- [ ] Failed SMTP provides an honest recorded delivery result, keeps security intact,
      and permits only explicit later retry. Pending/unknown delivery is not reported
      as success. Failed/canceled forms clear passwords but preserve safe draft context.
- [ ] Unfinished forms/once-only recovery codes protect route and household switching;
      canceled navigation preserves edits. Recovery-link tokens leave the address bar.

## Optional email multi-factor authentication (MFA) (#135)

Use disposable Development accounts, never production credentials/recovery codes.
Record SMTP mode, browser/assistive technology, viewport, and results. Setup details:
`docs/email-login-verification.md`.

- [ ] An existing unenrolled account signs in normally. The dashboard shows a
      non-blocking setup reminder linked to personal Account settings; no enrollment
      or email is triggered by visiting either page. Confirmed/unconfirmed/no-household
      account settings remain correctly available.
- [ ] Enrollment requires current password and an emailed six-digit code. Requesting
      a code alone does not enable verification. Delivery failure leaves it off and
      gives an explicit retry. An incorrect/expired/replaced code cannot enable it.
- [ ] Settings, dashboard, sign-in, and security emails consistently call the feature
      Multi-factor authentication (MFA). There is one **Resend code** action (with a
      cooldown), not a second ambiguous "start new verification" action.
- [ ] The email input shows six boxes. Type and paste all six digits (including
      leading zeros and codes copied with spaces/hyphens); try Backspace, arrows,
      select-all/replace, clicking a filled digit, and one-time-code autofill. It
      remains one labeled keyboard/screen-reader input, fits narrow/200% layouts,
      and rejects longer/nonnumeric codes instead of silently truncating them.
      Switching to recovery-code entry focuses its normal, full-length input.
- [ ] In settings, an expired/unavailable challenge offers explicit **Resend code**
      recovery with the current password; no save or automatic resend occurs. On
      expired login, return to password sign-in; no expired pending session bypass.
- [ ] Successful enrollment displays ten codes once, protects navigation/household
      switching until acknowledged, and leaves financial records/shared activity
      unchanged. Save codes offline; none appear in browser storage or safe logs.
- [ ] Sign out/in: password-only success does not authorize account or financial APIs.
      The second screen is keyboard reachable and announces its purpose. Correct code
      completes without another password and preserves a safe intended destination.
- [ ] On login only, type the sixth digit, paste a full code (including leading zeros
      or copied spaces/hyphens), and use one-time-code autofill: verification starts
      once without pressing **Verify and sign in**. Partial/invalid/expired entries
      do not auto-submit. The button remains available; no timer/render retry occurs.
      While checking, repeated input, clicks and Enter do not duplicate requests.
- [ ] A wrong code/network failure keeps the challenge, shows the error, clears the
      field, and returns keyboard focus. Re-entering the same attempted code waits
      for the button/Enter; a different complete code checks once automatically.
      Successful explicit resend resets this guard and clears the old entry; failed
      resend does not. Leaving the challenge prevents late responses from updating
      the page or navigating back into the app.
      Recovery codes and enabling/disabling MFA still require explicit submission.
- [ ] Refresh the pending screen or reopen it in the same browser: resume the challenge
      without sending another email. Cancel returns to password sign-in; canceled,
      consumed, wrong-user, wrong-purpose, or expired challenges cannot complete.
- [ ] Codes expire after five minutes; sessions after ten. Resend has a one-minute
      cooldown and invalidates the old code without extending the session or resetting
      failed attempts. Five failed code attempts lock login for fifteen minutes,
      including attempts split across new password steps. Check real SQL Server
      simultaneous submissions: one code/recovery code must succeed at most once.
- [ ] Simulate email failure only in an isolated installation. No password-only
      bypass occurs; explicit resend/recovery remains available. A recovery code works
      once, reduces the remaining count, and leaves verification on.
- [ ] Code replacement requires password plus fresh action-specific verification,
      invalidates all older codes, and displays only the new set once. Lost success
      responses give a safe read/re-enrollment path, not automatic duplicate writes.
- [ ] Turning off the last method requires fresh proof and explicit warning.
      Cancel does not write. Successful disabling preserves data, removes recovery
      codes, restores password-only sign-in and dashboard reminder, and attempts a
      private security-notification email.
- [ ] Password/email changes require fresh proof while enabled. Pending replacement
      does not receive login codes until confirmed; confirmation keeps verification
      enabled, uses the new mailbox, and invalidates older sessions/challenges.
      Password reset changes only the password, does not sign in or turn verification off.
- [ ] Other pre-enrollment sessions are revoked. Completed verified sessions survive
      normal reads/profile refresh without repeatedly asking for sign-in. Keep me
      signed in applies only to the completed session, not trusted-device bypass.
- [ ] Failed security saves preserve non-secret form context, clear passwords/codes,
      stop saving indicators, and offer an explicit retry without claiming success.
- [ ] At 390px, 200% zoom, and with keyboard/screen reader: labels, error/retry states,
      code type toggle, countdown/expiry guidance, recovery list, confirmation, and
      acknowledgement are reachable and understandable without horizontal clipping.
- [ ] Losing email and all saved codes clearly explains the lack of self-service
      recovery. No household-admin reset or emergency password-only bypass is offered.

## Email ownership and email changes (#149)

Use Development/Scratch accounts and inboxes you control. Email changes can now
be tested through **Settings → Account settings** (#156).

- [ ] Register a new address. Confirmation arrives in the configured File outbox
      or SMTP inbox and uses the correct reachable HTTPS frontend.
- [ ] Sign in unverified. Dashboard, household setup/settings, budgets, transactions,
      imports, reports, tutorials, and invitation URLs lead to the dedicated
      **Confirm your email** page; no sidebar or private data is displayed.
- [ ] Direct read/create/edit/import/delete API requests receive confirmation-required
      `403`, with no data writes/deletions. Account status, resend/confirmation,
      recovery, and sign-out remain available without a redirect loop.
- [ ] An existing unverified account's memberships, budgets/amounts, transactions,
      and saved household selection remain intact while blocked. Verify, continue
      to the intended page, and confirm those same records are accessible again.
- [ ] Request confirmation for an older account that had never verified its address.
      No migration, bulk mailing, or automatic verified flag is needed.
- [ ] Open a confirmation link while signed out or in the wrong account. Guidance
      explains how to sign in correctly and no verification occurs on page load.
- [ ] Explicit confirmation verifies the address; refreshing preserves it. Reuse,
      tampering, missing tokens, and expiry after one hour fail safely.
- [ ] Confirm in a second tab using the same browser/profile and exact app host.
      Neither tab requires another login. Returning to the waiting tab automatically
      exposes **Continue**; manual **Check confirmation status** remains available.
      Continue preserves the intended page, filters, and invitation URL. A different
      browser/profile/device requires one matching-account sign-in, not another
      after successful confirmation. Ordinary proof does not revoke existing sessions.
- [ ] Background status refresh failures keep the page/session and allow retry;
      a delayed response cannot overwrite successful confirmation or sign-out.
      Reopening an old link for the already confirmed matching address provides
      Continue instead of attempting to consume it again.
- [ ] Rapid resend requests do not produce additional messages. After one minute,
      one explicit retry generates a new link; the older unexpired link no longer works.
- [ ] Resend cooldown survives application restart. Concurrent requests through
      separate SQL Server-backed sessions do not bypass the delivery cooldown.
- [ ] Request-rate rejection shows retry guidance and a usable retry action, not
      an endless spinner. It does not silently send or queue extra mail.
- [ ] For an account registered under someone else's address, every pending-list,
      preview, token-accept, and ID-accept call is rejected without revealing invitation
      metadata. A confirmed matching recipient can then accept exactly once.
- [ ] Recover an impersonated test registration using its inbox, reset the password,
      and confirm a fresh link. Old sessions/links cannot regain invitation access.
- [ ] Request a new email with the current password. Before confirmation, the old
      address, verification state, login, memberships, and financial data are unchanged.
- [ ] Confirm the new-address link as the requesting account. New-address login and
      invitations work; old-address login/invitation matching stops; other sessions
      must sign in again. No membership/budget/transaction record is duplicated.
- [ ] Wrong passwords, expired/used/wrong-account links, duplicate addresses, and
      an address claimed after request leave the original email and username intact.
- [ ] SQL Server concurrent target-address claims cannot produce duplicate emails
      or a partially changed username/email pair; record any conflict/retry behavior.
- [ ] Simulate Disabled or failed delivery. The account and data are preserved, but
      unverified app access remains blocked. Resend, recovery, and sign-out remain
      usable; the address is not changed and retry/support guidance is clear.
      Restore delivery and complete a fresh request after the cooldown.
- [ ] Routine logs contain no passwords, raw proofs, target addresses, or token-bearing
      links. Development outbox files remain sensitive test artifacts.
- [ ] Confirmation/resend pages and notices work with keyboard, screen reader,
      narrow layout, long email addresses, and 200% zoom; meaningful status/errors
      are announced and controls remain reachable.

## Email delivery

- [ ] The Gmail setup script works from a different working directory, hides the
      app password, and preserves the existing database connection secret.
- [ ] File, Disabled, and SMTP modes take effect after restart.
- [ ] With SMTP enabled, password recovery arrives at the existing test account's
      real inbox; the link opens the configured frontend and resets the password.
- [ ] An invitation arrives at the intended test inbox; acceptance, resend, and
      revocation behave correctly with delivered links.
- [ ] An invalid app password produces a controlled backend Authentication failure;
      recovery keeps a generic response and invitations remain pending for Resend.
- [ ] Disabled mode does not claim an invitation was delivered.
- [ ] Provider acceptance is distinguished from inbox arrival: inspect spam/bounces
      when a message is accepted but absent from the inbox.
- [ ] A localhost link is tested on the host computer; any LAN/private link is tested
      on the intended recipient device with trusted HTTPS.
- [ ] Development user secrets are used by Visual Studio; the local deployed app
      uses its own protected credential and backend environment settings.
- [ ] No SMTP password, recipient address, message body, or token-bearing link is
      present in routine logs, API configuration, or frontend assets.
- [ ] Returning to File mode stops real sends and produces the expected local files.

## Account settings regression (#156)

Use disposable Development/Scratch accounts and inboxes you control. Never record
password values, confirmation proofs, or pending private addresses in shared QA evidence.

- [ ] **Settings → Account settings** is identifiable/current in the sidebar. It
      is also linked from onboarding and verification, and remains accessible with
      no household or a failed household load. Direct anonymous access preserves
      the destination through login. No household role grants access to another account.
- [ ] The three sections have visible labels and independent save buttons. Current
      email, verification status, and pending replacement are unmistakably different.
      Without verification, only account maintenance is available; financial APIs
      stay blocked and existing data remains unchanged.
- [ ] Save a display name and verify it persists after refresh and appears as the
      own profile/member name. Empty/whitespace/overlong names fail safely. A stale
      second-tab save cannot overwrite the first tab; reload asks before discarding.
- [ ] Saving one section retains edits in the other sections. Canceled sidebar,
      Back/Forward, return, refresh/close, sign-out, and household switching keep
      edits. A household switch never retargets an account edit or creates shared
      account-security activity. Delayed household loading does not reset the form.
- [ ] Current-password checks reject invalid email/password changes. Failed saves
      retain safe name/email edits but clear password inputs; retries require re-entry.
      Passwords are not placed in browser storage, shared activity, or routine logs.
- [ ] Request a replacement email. The current email/login and verification remain
      unchanged; the pending address/expiry become visible only in this account.
      Duplicate-address/delivery-failure guidance does not reveal another account.
      After one-hour expiry, request a new link explicitly; wait a minute between requests.
- [ ] Confirm the replacement as the matching account and return to settings. The
      new login/email is verified, pending status clears, and membership/financial
      ownership stays attached to the same account. Other sessions must sign in again.
- [ ] Clear email form discards only unsaved entries—not an already submitted request.
      Resending current-address confirmation never confirms a pending replacement.
- [ ] Change password successfully: the finishing browser stays signed in, other
      sessions are revoked, old credentials fail, and new credentials work. Older
      pending confirmation links require fresh requests.
- [ ] Initial/refresh failures stop loading and offer a read-only retry. Stale data
      is clearly marked and unavailable for saves. A failed read after a successful
      email/password write never repeats that write. Rapid clicks issue one pending write.
- [ ] Own-account APIs ignore arbitrary target-user IDs; anonymous callers cannot
      read settings, and profile mutations without antiforgery fail. Security changes,
      pending addresses, and confirmation details are absent from shared household activity.
- [ ] Keyboard, Skip to main content, titles/announcements, focus outlines, narrow
      layouts, long email addresses, 200% browser zoom, and a screen reader work
      across all sections. Focus/entered values are not reset by routine status reads.

## Contextual help regression (#154)

Use Development/Scratch sample records. Help itself is read-only; do not confirm
destructive actions against records that must be kept.

- [ ] Open **About scope and privacy** on Accounts, Transactions/budget inclusion,
      Monthly Budget, Annual Targets/Overview, and import controls. Explain account
      access versus budget inclusion, full-amount Personal + Household counting,
      overlap, and which personal-account transaction details become shared.
- [ ] On Monthly Budget, open **About budget states**. Draft/Active/Closed match
      enabled actions. Closed planned amounts are read-only, but historical actuals
      are not claimed to be frozen. Missing amounts and explicit zero are distinct.
- [ ] Read annual-target help beside plan/default and allocation controls. Changing
      the household default or plan start never claims to rewrite existing monthly
      budgets. Selected months, independent copies, cents, and protected states are
      explained. Enable Draft replacement: its overwrite/no-Undo warning is visible
      even while help is collapsed; cancel confirmation and verify no changes.
- [ ] On CSV Import/Review, help distinguishes upload, correction, approval, and
      **Create approved transactions**. Explain why approval alone does not change
      actuals and why Exclude differs from Neither budget. Bulk page/all-matching
      scope and skipped rows match the implemented controls.
- [ ] Critical sharing and deletion/discard consequences stay visible without
      opening help. Cancel Draft deletion/import discard: existing data remains;
      confirmation explains that ledger transactions are not deleted by these actions.
- [ ] Open an inline disclosure while a budget, import row, or account form is dirty:
      no save, approval, changed value, or guard clearing occurs. Follow **Read more**,
      cancel leaving, and verify corrections/selected context stay intact. Accept
      leaving only on disposable edits. Ctrl-click/new-tab retains the correct topic.
- [ ] Visit **Settings → Help** and every deep link. Reload, Back, Forward, and topic
      switching show the intended article/current-topic indicator; unknown IDs give
      a safe fallback. Help starts no tutorial and makes no financial/progress writes.
- [ ] Read `/help` anonymously, with no household, and while unverified. Return links
      fit that state, no financial navigation is exposed, and financial API gates
      remain enforced. Household-load failures do not prevent static help access.
- [ ] Keyboard-only: Tab reaches named help summaries, Enter/Space toggles them,
      Tab reaches the deeper link, Escape closes and returns focus. No focus trap or
      inaccessible hover content. Help routes/topics have meaningful headings,
      current-page state, visible focus, Skip, and the shared route announcements.
- [ ] At narrow/tablet/desktop sizes and real 200% browser zoom, disclosures and
      topic navigation wrap, content remains readable without page overflow, and
      expanded help does not enlarge the fixed Save bar. With a screen reader, verify
      disclosure state, topic heading navigation, list meanings, and warning text.

## Security baseline

- [ ] Production is reachable only over HTTPS with the intended trusted certificate.
- [ ] Production responses include HSTS; Development does not pin its local hostname.
- [ ] Responses include CSP, frame-denial, MIME-sniffing, referrer, and permissions
      headers without breaking normal page behavior.
- [ ] API responses containing account or financial data specify `Cache-Control:
      no-store`.
- [ ] The authentication cookie is host-only, Secure, HttpOnly, SameSite=Strict, and
      does not contain a Domain attribute.
- [ ] An authenticated POST, PUT, or DELETE without a valid antiforgery header fails.
- [ ] Anonymous requests cannot read any household, personal, import, budget,
      transaction, activity, dashboard, or tutorial endpoint.
- [ ] A member cannot substitute another household, user, account, import, budget,
      transaction, or invitation ID to cross an authorization boundary.
- [ ] Repeated failed sign-ins trigger lockout/rate limiting without revealing whether
      the email exists.
- [ ] Oversized import and import-profile inspection files are rejected before parsing.
- [ ] Application and error logs contain no passwords, bearer tokens, connection
      strings, complete CSV rows, or unnecessary financial details.
- [ ] Local Production Gmail setup prompts for a hidden Google app password,
      stores only a Windows-protected credential outside Git/publish with restricted
      file permissions, refuses existing destinations, and does not change database
      or key settings. Its emitted SMTP startup block replaces the legacy File
      block, preserves the reachable HTTPS URL, and never prints a password.
- [ ] Production real email delivery succeeds to an inbox you control; no localhost
      link is sent to another device. A missing/inaccessible SMTP credential fails
      without reverting to File/Disabled delivery or claiming success.
- [ ] Dependency and secret scanning are enabled and have no unresolved High/Critical
      finding accepted without a documented decision.
- [ ] CodeQL has analyzed the current PR commit. New High/Critical findings are
      resolved or have a documented, reviewed disposition before merging.
- [ ] Annual-target links to existing monthly budgets open the correct year, month,
      and Household/Personal scope. Selected CSV profile templates download from
      the current household's internal template endpoint.
- [ ] URL-encoding regression tests pass: delimiter/HTML-looking dropdown values
      stay within their encoded query value or path segment, do not add markup,
      and do not inject extra query parameters or fragments (#157 security follow-up).

## First-time user and household onboarding

- [ ] A new uninvited user is guided to create a household.
- [ ] A new invited user who signs in and confirms their email sees the matching
      pending invitation before the create-household form, without requiring the
      invitation email link. Unverified users first see confirmation guidance.
- [ ] An invitation can be accepted after the invited user registers, signs in,
      and confirms email ownership.
- [ ] Invitation acceptance selects the joined household.
- [ ] An account with a different email cannot see or accept the invitation by ID.
- [ ] Refreshing or signing in again does not restart completed onboarding.
- [ ] A user with no household receives a clear next action.
- [ ] Tutorials can be exited and restarted without changing financial data.

## Household membership and switching

- [ ] An owner can edit allowed household details.
- [ ] An owner can invite a new email address with the intended role.
- [ ] Pending, accepted, expired, and revoked invitations display correctly.
- [ ] Resending and revoking an invitation behave correctly.
- [ ] Invitation email links use the configured public base URL.
- [ ] Listing, previewing, and accepting an invitation require the matching,
      verified signed-in email address.
- [ ] A member can leave a household when household rules permit it.
- [ ] The last owner cannot leave without satisfying the ownership rules.
- [ ] A multi-household user can switch households from the persistent header.
- [ ] Switching households refreshes all household-scoped pages and counts.
- [ ] A Viewer can view allowed information but cannot perform owner/member writes.
- [ ] Direct API or copied-URL access cannot cross household boundaries.

## Household settings regression (#138)

Open Manage household → Settings. Use Development/Scratch and disposable
households; currency changes are permitted only before financial setup/data.
See [household settings](household-settings.md). The automated integration suite
uses SQLite; also run the conflict/race cases on the normal SQL Server test app.

- [ ] Name, time zone, default fiscal-year starting month, and default currency
      display the selected household's current settings. The header and section
      navigation clearly identify the household and active page.
- [ ] Owner and Admin can save; Editor and Viewer can view but not save. Direct
      PUT requests, including yearly-plans/default-start-month, enforce the same
      permissions. An outsider, former member, or unauthenticated user cannot
      read or change the household. Editor annual/monthly budget editing still works.
- [ ] An unused household with only categories can change currency. Accounts
      (including private/archived ones), staged imports, saved monthly budgets,
      annual plans, transactions, and recurring expenses lock it. The UI explains
      the disabled control without exposing private financial details.
- [ ] Load settings for an unused household, then create financial data in another
      tab before saving a currency change. The server rejects the whole settings
      save; no partial name/fiscal update or activity event is left behind.
- [ ] Save valid name/time-zone/fiscal changes with locked currency. Existing
      transaction dates/amounts, account currencies, monthly budgets, annual plan
      periods/targets, and recurring expenses remain unchanged. A new unsaved
      annual plan uses the new default; a saved plan retains its own start month.
- [ ] Invalid/blank/long names, unsupported currency/time-zone IDs, invalid months,
      and missing/stale versions fail safely and preserve entered values.
- [ ] Successful saves create one household-visible activity event with only the
      changed settings. Failed, denied, stale, and unchanged saves create no event.
- [ ] Save from two tabs with the same version: the stale write cannot overwrite
      the first. Repeat a previously committed request and verify no duplicate
      change/event. Check simultaneous submissions in SQL Server too.
- [ ] Dirty route/tab changes, sign-out, household switching, Refresh, Cancel, and
      browser unload warn. Cancel keeps values and household selection. Confirmed
      household switching loads the new household without carrying old edits over.
- [ ] A failed save retains edits and protection. A conflict/permission response
      requires a confirmed reload before another save. Rapid clicks/Enter while
      saving do not issue multiple writes; Retry loading issues reads only.
- [ ] Initial read failure stops Loading and offers Retry without displaying an
      empty settings form. Refresh failure marks retained settings stale and
      disables writes. Revoked read access hides retained settings. A genuinely
      unselected household receives a clear next step without requesting settings.
- [ ] Successful saves update the header/household switcher without changing the
      selected household, forcing focus away, or reloading away the editor.
- [ ] All labels and help text are associated with controls. Check keyboard-only
      selection, saving/canceling, skip navigation, section navigation and heading
      focus; also check screen-reader output, narrow widths and actual 200% zoom.
- [ ] Annual Targets has only its per-plan start-month editor and a shared-default
      explanation/settings link. Canceling that link preserves annual edits; there
      is no second household-default form or storage source.

## Navigation, layout, and tutorials

- [ ] Sidebar items are reachable at normal desktop height.
- [ ] Sidebar scrolls when its contents exceed the viewport.
- [ ] Collapsing and expanding the sidebar works and persists as intended.
- [ ] Mobile navigation opens, closes, and reaches every page.
- [ ] Header household context remains understandable on narrow screens.
- [ ] Browser Back and Forward preserve the expected page.
- [ ] Refreshing a nested page does not produce a blank page or 404.
- [ ] Unsaved-edit warnings appear where expected and allow both Stay and Leave.
- [ ] Keyboard focus remains visible on links, buttons, inputs, and dialogs.
- [ ] The learn-only tutorial highlights the correct controls and can be completed.
- [ ] Coming-soon tutorials are clearly unavailable rather than appearing broken.

## Accessible page navigation regression (#178)

Run in Development/Scratch with a keyboard and a supported screen reader. These
are manual sign-off cases, not claims established by automated DOM tests. See
[the shared behavior guide](accessible-page-navigation.md).

- [ ] On first load, Tab reveals Skip to main content before sidebar/header
      controls. Enter moves to the main heading (main landmark if no heading),
      closes the mobile menu when open, and skips repeated navigation. Shift-Tab
      and subsequent Tab continue in a sensible order.
- [ ] Skip does not change the URL, append Back history, prompt about unsaved
      edits, or discard them. Existing main IDs still work.
- [ ] Sidebar and budgeting section navigation announce the exact current page.
      On Annual targets/overview, Monthly budget is not also marked current.
      Collapsed icon links retain their accessible names and visible focus.
- [ ] Navigate between Dashboard, Accounts, Transactions, Import/Review, budgets,
      Tutorials, Categories, and Household. Browser titles identify each page;
      focus moves to the destination heading and the page change is announced.
      Repeat for login/register/recovery/invitation/setup routes with disposable
      accounts; titles must not contain query tokens or private financial values.
- [ ] Repeat with browser Back/Forward. A canceled unsaved-change prompt keeps
      the page/title and does not focus/announce the destination. Accepting it
      focuses the actual destination once.
- [ ] Change transaction filters, row pagination/filtering, year/month, or
      Household/Personal scope. Focus stays with the operated control; no new
      page announcement is generated merely by same-page updates/query changes.
- [ ] Switch households from the header with clean edits, and with disposable
      unsaved edits (Cancel and Leave). The switcher retains focus; an accepted
      switch resets household-specific editor state and loads the correct data.
      No old household draft or private data remains in the new editor.
- [ ] Delay a destination's lazy page load. Focus does not land on a hidden old
      page or jump to the loading fallback. When ready, focus reaches the new
      heading; if the user interacted while waiting, readiness is announced
      without stealing their chosen focus.
- [ ] Replay Getting started. Its coach retains focus priority across route
      changes; page navigation does not fight it or jump to a heading on Exit.
- [ ] At 200% actual browser zoom and approximately 390px width, repeat Skip and
      navigation with the menu open/closed and desktop sidebar collapsed. Focus
      rings and headings are visible, not clipped by scrolling/sticky navigation;
      all required controls remain reachable without a keyboard trap.
- [ ] Open monthly and annual calculators using the keyboard. Calculation is
      focused; trigger expansion/relationship and the non-modal calculator name
      are announced. Tab can leave normally. Escape from input, keypad, Close,
      or trigger closes and returns focus without applying/saving an amount.
- [ ] Calculator Close returns focus. Enter evaluates only; Use result applies
      once and returns focus. Invalid arithmetic stays open with an announced
      error. Repeat near the bottom of a long page and at 200% zoom/narrow width;
      Close/keypad/result controls can be reached by keyboard and scrolling.
- [ ] Scroll Annual targets with saved and unsaved values. Back to top appears
      inside the annual save bar, beside or wrapped above Save annual targets;
      neither button overlaps or clips at normal/narrow widths or 200% zoom.
      Back to top scrolls without saving, clearing edits or bypassing the guard.
- [ ] In monthly and annual budgets, calculate without applying, then open a
      different row's calculator by mouse and keyboard. Only the new calculator
      remains open and its Calculation field receives focus. The old row's amount
      is unchanged. Clicking/tapping outside or switching away from the browser
      dismisses without applying or pulling focus back; calculator keypad/input
      interactions remain open. Reopening starts from the row's current amount.

## Tutorial resilience regression (#177)

Use Development or Scratch. These are permanent manual cases, not a record of
completed browser testing. See [the implementation guide](tutorial-resilience.md).
Only tutorial progress metadata may change during the existing Learn-only tour.

- [ ] Start/replay Getting started with the mobile menu closed at 760px, 800px,
      and 880px. Each required navigation link becomes visible and clickable.
      Repeat after resizing during a step; no hidden link is accepted as ready.
- [ ] Run with the desktop sidebar collapsed. Icon links remain reachable and
      named; the tour does not change the saved collapse preference.
- [ ] Repeat at actual browser 200% zoom, including a short/narrow viewport.
      Coach content can scroll; Exit, Back, and recovery actions remain reachable;
      the required target is not covered by the coach when interacting with it.
- [ ] Complete the tour with only Tab, Shift-Tab, Enter/Space, and Escape. Focus
      starts at the coach heading, reaches both coach and highlighted link, and
      does not escape to household switching, sign-out, forms, or other links.
- [ ] Use Read highlighted area / Go to highlighted control. Focus moves without
      clicking or saving. Informational headings are readable; Customize and form
      controls in Learn-only spotlights cannot be operated.
- [ ] With a screen reader, hear step instructions/recovery feedback and reach
      the intended highlighted area and coach region. Unrelated inert background
      actions are absent from normal browse/control navigation. No false modal
      announcement hides the intended target.
- [ ] On disposable preview data, use the browser element inspector to hide or
      remove the current target (or delay a lazy page). After five seconds, waiting
      stops and explained Retry target / Skip step / Exit controls appear. Restore
      the element: the tour recovers automatically. Repeat after a target had
      already been found. Retry never invokes a save, import, invite, or deletion.
- [ ] Back changes route/step and focuses the new coach. Exit and Escape release
      background controls and restore launch focus, or the current page heading if
      the launcher was removed. Replay does not receive delayed focus from Exit.
- [ ] With a dirty editor, attempt a required navigation click; Cancel prompts
      once, retains edits and the step, and does not advance. Leave advances normally.
      Test Back and Finish route guards too. Prefer disposable edits.
- [ ] Block only `/api/tutorial-progress` requests. A failed progress save is
      explained; Exit/Escape/Finish still dismiss the overlay immediately. No
      financial/configuration request is sent by recovery or Learn-only steps.
- [ ] Finish returns to Tutorials and records completion when connected, unless
      a guided task offers an explicit Continue action to stay on its page. Exit
      can resume its checkpoint; Replay starts at step one. Planned guided tours
      remain Coming soon rather than accidentally becoming enabled.
- [ ] When guided tours are added, missing required actions expose Retry/Exit
      without Skip; only explicitly skippable information can be skipped. Recovery
      must never execute the intended financial/setup action automatically.

## Unsaved-change protection regression (#157)

Use disposable Development or Scratch data. These are manual checks to run, not a
record that browser testing has already passed. The shared implementation is
described in [the unsaved-change protection guide](unsaved-change-protection.md).

Repeat the relevant checks for monthly budgets, annual targets and the household
fiscal-year default, transaction edits, staged import corrections, CSV uploads,
accounts, categories/subcategories, categorization rules, CSV import profiles,
recurring expenses, invitation forms, and household creation/setup.

- [ ] Opening a page or an existing editor without changing values does not warn.
- [ ] Changing a value, then returning it to its original value, removes the warning.
- [ ] With unsaved values, try a sidebar link, section link, and Return to dashboard.
      Cancel keeps the values, page, URL, and selection; Leave prompts once and navigates.
- [ ] Try browser Back and Forward with unsaved values. Cancel restores the current
      URL and values without adding duplicate history entries; subsequent Back and
      Forward still work after leaving or saving.
- [ ] Cancel a household switch. The header, stored household choice, and editor
      stay in the original household. Accept a switch and verify the new household
      loads without carrying unsaved values into it. Selecting the same household
      does not warn.
- [ ] Cancel sign-out and verify no logout happens. Accept sign-out and verify it
      prompts once; a failed logout leaves the editor protected.
- [ ] Cancel monthly budget month/year/scope changes and annual plan year/scope
      changes. Values and selections remain unchanged. Accept and verify the newly
      selected data loads. Selecting the existing value does not warn.
- [ ] Cancel replacing an edited row, canceling an editor, or resetting a form.
      Entered values remain. Accept and verify only the intended editor is discarded.
- [ ] A successful save clears that editor's warning. A failed save retains values
      and the warning so the user can retry. Saving one form does not clear another
      dirty form on the same page.
- [ ] On Annual targets, cancel navigating to Household settings with unsaved
      target amounts; all edits remain. Saving a per-plan start-month change does
      not alter the household default. Shared-default editing is only in settings.
- [ ] On import review, cancel row Refresh and navigation/filter/import changes
      while corrections are unsaved. Explicitly clear a category, hide and reveal
      that row, and verify it remains cleared. Failed bulk saves remain protected.
- [ ] A selected CSV file is protected before upload. A successfully uploaded file
      ready for review no longer triggers the unsaved-upload warning.
- [ ] Refresh or close a tab after interacting with a dirty form. Where the browser
      permits it, its native warning appears; Cancel keeps the page. Repeat after
      saving and verify there is no unsaved-change warning. Native warning text is
      controlled by the browser, not BudgetApp.
- [ ] Complete or exit a tutorial with a dirty editor. Canceling navigation does not
      advance or complete the tutorial. Normal tutorial navigation still works.

## Interface acceptance checklist

Use this short checklist for every new page or substantial workflow change. Run it
as both a new and a returning user where applicable. Record Pass, Fail, or Not
applicable; a source review alone is not a passed visual/keyboard test. See the
[2026-10-05 interface audit](interface-usability-audit-2026-10-05.md) for the
initial findings and pending live tasks.

- [ ] The page title, current navigation item, household, and financial scope make
      the user's current location and data context clear.
- [ ] The main action and next step are understandable without reading a tutorial;
      secondary/destructive actions are distinguishable and explain consequences.
- [ ] Loading, successful empty results, stale data, and failed requests have
      distinct messages. Failures stop loading and offer a safe recovery path.
- [ ] Save progress and success are clear. Failed saves preserve entered values,
      and retries do not create duplicate writes.
- [ ] With dirty edits, test sidebar links, section links, Return to dashboard,
      Back/Forward, sign-out, refresh/close, and household/year/scope changes.
      Stay preserves values and context; Leave proceeds only after confirmation.
- [ ] Report links preserve the intended period, scope, category, currency, and
      budget-inclusion filters; results reconcile across all transaction pages.
- [ ] Keyboard users can reach all intended controls, skip repeated navigation,
      identify current location, and follow route changes with predictable focus.
- [ ] Inputs and icons have meaningful accessible names; financial values retain
      category/column meaning without relying only on color or indentation.
- [ ] Dialogs, calculator popovers, and tutorials have usable keyboard dismissal
      and focus return. A guided tour allows its intended target, not unrelated
      background actions, and explains recovery when a target is unavailable.
- [ ] Check desktop, narrow screens, 200% zoom, and navigation breakpoint widths
      including 760px, 800px, and 880px; menus, tables, and tutorial targets remain usable.
- [ ] Viewer, personal-scope, and multi-household cases explain permitted actions
      without exposing another user's or household's data.
- [ ] Help uses consistent terms: annual target, monthly equivalent, Draft,
      protected month, staged import, and official transaction. Coming-soon actions
      cannot be mistaken for working features.

## Accounts and recurring expenses

- [ ] A shared account can be created, edited, archived, and reactivated.
- [ ] A personal account is visible only to its owner.
- [ ] Account currency and scope display correctly.
- [ ] Invalid account details produce useful validation messages.
- [ ] A recurring expense can be created, edited, deactivated, and reactivated.
- [ ] Recurring expenses use valid active categories and the intended scope.
- [ ] Building a monthly budget from recurring expenses produces the expected totals.
- [ ] Repeating the operation does not silently overwrite a protected budget.

## Categories and categorization rules

- [ ] Root categories and subcategories can be created and reordered.
- [ ] Duplicate category names at the same level are rejected.
- [ ] Categories can be deactivated and reactivated.
- [ ] Renaming a category updates its displayed name on assigned historical
      transactions and budgets without altering transaction descriptions.
- [ ] Existing category assignments remain attached after a rename.
- [ ] A categorization rule can be created for each supported match operator.
- [ ] Rule priority can be reordered and persists after refresh.
- [ ] Rules can be edited, deactivated, reactivated, and deleted.
- [ ] Rules never overwrite a manually supplied category unless the user explicitly
      chooses the reapply action.
- [ ] Creating a rule during import review offers to fill other matching
      uncategorized rows.
- [ ] Choosing Not now leaves the remaining rows unchanged.

## CSV import and review

- [ ] The CSV template downloads successfully.
- [ ] A valid CSV upload creates staged rows, not official transactions.
- [ ] File size, row limit, required column, date, and amount errors are explained.
- [ ] Import profiles map columns and amount conventions correctly.
- [ ] Uploading the same file is detected and requires explicit confirmation.
- [ ] Submit an invalid or repeated file while scrolled to the Upload button:
      failure/confirmation feedback must become visible without searching up the
      page, preserve the selected file/form, explain the next action, and be
      announced accessibly. It must not disappear before the user can act.

      Known deferred usability finding (2026-10-08, #201): the current upload
      error summary appears above the form and can remain outside the viewport.
      Plan a persistent top-of-viewport feedback pattern with accessible focus/
      announcement behavior and clearance for the app header; retain relevant
      inline details. This is not fixed by the #208 algorithm change.
- [ ] Duplicate checking identifies plausible existing matches.
- [ ] A staged row can be corrected and saved.
- [ ] Leaving with unsaved staged corrections warns the user where applicable.
- [ ] Fill uncategorized applies active rules only to eligible rows.
- [ ] Reapply to all requires confirmation and reports changed/unchanged counts.
- [ ] Approve, exclude, undo/reset, and remove-row actions update the correct rows.
- [ ] Possible duplicates require the intended acknowledgement before approval.
- [ ] Completing an import creates exactly the approved transactions.
- [ ] Completing or retrying does not create duplicate official transactions.
- [ ] Discarding an in-progress import requires confirmation and removes only staging
      data.
- [ ] Completed imports remain understandable as historical records.

### Format-neutral import foundation (#22, Part 1)

Historical checkpoint for the Part 1 commit only: it is a backend CSV refactor;
no migration or Excel capability exists at that checkpoint. Part 2 below supersedes
the workbook-rejection check and adds a nullable metadata migration. Run the CSV
compatibility checks against the combined feature as well.

- [ ] Import a standard CSV: source values, row numbers, raw details, category
      suggestions and Personal/Household inclusion match the existing behavior.
      The upload creates drafts only; approval/completion remain required.
- [ ] Inspect an unfamiliar CSV layout, save a profile, and reuse it. Header
      matching, amount-sign conventions, category/subcategory mappings and the
      profile's CSV template remain unchanged.
- [ ] Repeat a file, then repeat with explicit confirmation. The same-file hash
      and transaction duplicate acknowledgement rules remain in force.
- [ ] Check malformed headers/rows, invalid dates/amounts, quotes/commas, leading
      zero text, refunds, four-decimal amounts, the 10 MB file limit and 10,000
      row limit. Failure preserves the selected upload; no official transactions
      or partial import are created by a failed read.
- [ ] Attempt `.xlsx`, `.xls` and `.xlsm` uploads/inspection through the API:
      they still reject unsupported file types, even if renamed CSV text was
      supplied. The inspection path now validates the extension as upload does.
- [ ] A household Viewer cannot upload into a shared account, can upload into
      their own active personal account, and cannot use another member's private
      account. Archived accounts reject new imports. Other households/private
      imports remain invisible; unsaved upload/review guards remain intact.

### Bounded staged-import read contract (#212, outcome 1)

This first slice added server reads; the review UI now uses them in outcome 3.
Use disposable Development/Scratch imports and never
Production data for large fixtures. See [read contract and measurements](import-draft-read-contract.md).
The owner's full manual sweep remains deferred; these boxes are not marked from automated tests.

- [ ] With 100/1,000/10,000 synthetic rows, request `/imports/{id}/drafts` under the
  household API prefix. Each response has at most 100 items, full matching count,
  and exact whole-batch counts. `/imports/{id}/summary` contains no draft/raw data.
- [ ] Repeat and navigate first/last/out-of-range pages: source row order/IDs are
  stable, pages do not overlap, and out-of-range pages clamp. Empty filters return
  page 1/zero total pages; invalid page/filter queries reject rather than load all.
- [ ] Compare every row filter with the existing review screen, including inactive
  parents with children, root categories without children, uncategorized rows,
  duplicates, invalid rows, approved/excluded rows. Global totals do not become
  filter totals. Change a row's decision and verify counts and page normalization.
- [ ] Compare paged rows with existing details for CSV/Excel provenance, labels,
  signed four-decimal amounts, category selection and Personal/Household inclusion.
  Raw/private source columns and another user's personal inclusion identity are
  not exposed in the new response.
- [ ] Check shared imports as Owner/Editor/Viewer, the Viewer's own personal import,
  another member's private import and another household. Visibility/control flags
  match existing rules. Anonymous/unconfirmed accounts cannot gain access.
- [ ] Read a Completed import, then verify existing write commands still reject
  changes. New GETs must create no transaction, audit write or email. Current UI
  edits, all-matching bulk actions and completion still use their existing behavior.
- [ ] Retest stale reads, failed saves,
  explicit category clearing, cross-page dirty corrections, rules, Back/Forward,
  canceled navigation, whole-matching bulk actions and idempotent completion.
  Backend coverage alone does not substitute for the client/manual cases below.

### Targeted staged-import commands (#212, outcome 2)

See [command contract and verification](import-targeted-commands.md). The screen
now uses targeted responses through outcome 3. Use disposable staging
data; the full owner manual sweep remains deferred.

- [ ] Save/correct, Approve, Exclude, return to Pending and Remove individual rows
  in the existing review screen. Counts, duplicate warnings, category restrictions
  and permissions match previous behavior. Removing the final row is still blocked.
- [ ] Through the API, opt into `returnChanges=true`. Single-row replies contain
  only that row (or removed ID), accurate whole-import counts and a new timestamp,
  even with 10,000 staged rows. Old callers retain their prior response shapes.
- [ ] Save multiple corrections spanning different pages, including an explicitly
  cleared category and invalid values. All requested changes commit together;
  an invalid/foreign row ID or protected choice must not partially save other rows.
- [ ] Supply an obsolete `expectedImportUpdatedAtUtc`: get 409 and retain edits.
  Use two editors concurrently; a losing save must not overwrite the winner or
  corrupt global counters. Refresh/reconcile before a deliberate retry; do not
  replay writes automatically or assume a missing response means no write occurred.
- [ ] Interrupt/fail a save: row values, file counts and audit must roll back
  together. Retrying explicitly saves once. Approval/correction/removal creates
  no official transaction; final completion keeps its existing atomic/idempotent rules.
- [ ] Repeat as shared-account Viewer, personal-account owner with Viewer role,
  another member and outsider. Neither richer responses nor supplied timestamps
  bypass privacy, Household inclusion restrictions, completed-import read-only
  rules, confirmation or antiforgery protections.

### Paged import review and bulk staging (#212, outcome 3)

See [client integration, contracts and evidence](import-review-paging.md). These
manual cases remain unchecked until the owner/tester actually performs them; no
automated result substitutes for the deferred full #197 manual sweep.

- [ ] With a disposable import containing more than 100 rows, edit page 1, change
  row page/filter and return. Text, amount, explicitly cleared category, and budget
  choices remain intact with no confirmation for safe row paging/filtering. A dirty
  rule editor still prompts before changing rows, and Cancel preserves its text/page.
  Cancel leaving the import/household and verify the selected
  context and corrections do not change. Rule-editor cancellation remains protected.
- [ ] Browser Network shows only `/drafts?filter=...&page=...` reads (at most 100
  returned rows), not legacy full-detail downloads. Summary and matching counts
  remain exact for 100/1,000/10,000 rows. Page navigation does not reload the file
  list or rule preview. A normal single-row correction/decision updates from its
  response; a changed filter membership/removal refills only a bounded page.
- [ ] Choose page-only budget inclusion, then All matching rows across pages.
  Confirm skipped Excluded/linked/permission-protected counts, preserved corrections,
  and correct off-page inclusion. Cancel first; nothing changes. Apply next; no save
  or official transaction occurs until Save all corrections. Reverse a choice and
  verify unrelated edits remain. Saving returns changed approved rows to Pending.
- [ ] Remove the last matching row on page 2. The grid moves to the remaining page,
  statistics reconcile, and controls become usable again. Removing the final row
  in the whole import remains blocked. Exclusion/removal/category/description/rule
  changes update rule counts; Pending-to-Approved alone does not require a preview.
- [ ] Save and approve a corrected row that newly matches an existing transaction.
  The correction is saved, a duplicate warning is shown, and no approval is silently
  sent. Review and approve deliberately. A corrected invalid row cannot be approved.
- [ ] Simulate a rejected save, 409, lost response, failed page refresh and delayed
  old response. Corrections survive. Uncertain/conflicting writes require read-only
  reload/reconciliation before retry, without discarding edits or automatically
  replaying writes. Old file/household/page responses cannot overwrite new edits.
- [ ] Repeat permissions as shared-account Viewer and Viewer owning the selected
  personal account. Personal-only permitted changes remain usable; forbidden
  Household inclusion and another member's personal/import data remain unavailable.
  Complete once and verify official transactions are not duplicated by retry;
  completed rows stay readable and read-only. Test keyboard and narrow layouts.

### Import-review rendering and draft-cache regression (#213)

Use synthetic/disposable imports only. See
[profiling method and measured results](import-review-rendering-performance.md).
Automated results do not mark these manual cases as complete or replace #197.

- [ ] With 10,000 staged rows and 100 visible rows, type continuously in one row's
  description/amount, including after staging budget choices for the whole import.
  The caret, focus and input values remain stable. Unchanged rows do not continually
  rerender and text edits do not rescan all 10,000 budget-choice candidates. Profile
  with the same browser/data before and after; record commits, duration and long
  tasks separately from the functional checks, without timing-based pass gates.
- [ ] Edit text/date/amount, explicitly clear a category, and change budget choices.
  Page/filter away and back; every correction remains, including off-page edits.
  Apply each page-only/all-matching preset and confirm its changed/skipped/unchanged
  counts agree with the saved result. Existing corrections and explicit clears
  survive. Canceling Apply does not change rows or send a financial write.
- [ ] Save an individual correction, Save and approve, Save all, create a rule,
  apply existing rules, exclude/reset/remove, then complete a disposable import.
  Existing duplicate acknowledgments, permission checks and confirmations remain.
  Completed imports are read-only; no new automatic approval/write is introduced.
- [ ] Fail a save/refresh and retry deliberately; corrections remain intact and
  uncertain writes still require reconciliation. Delay a response, switch imports
  or households, and return to the original import; the old response cannot clear
  new corrections, change the selected context or steal focus. Cancel navigation
  with unsaved row/rule edits and verify both values and selection remain.
- [ ] Repeat using keyboard alone at desktop/narrow widths and 200% zoom: tab between
  row controls, open/close Details/rule editor, edit and save. Focus stays visible;
  protected Viewer controls stay disabled, while allowed personal-account controls
  remain usable. Another member's private import never becomes visible.

### Query-only navigation and filter history (#215)

Use Development/Scratch data only. The owner's full manual sweep remains deferred;
automated/browser-fixture results do not mark these manual cases as passed.
History rules are documented in [filter-history-navigation.md](filter-history-navigation.md).

- [ ] Open two annual drill-down links on `/transactions` with different periods,
  scopes, currencies and categories. Back/Forward restores all filters, page,
  original report context and matching totals. Export uses the restored query.
- [ ] Type a filter without applying: URL and results stay unchanged. Apply,
  Reset, restore report filters, apply a saved preset and page results. Back/Forward
  restores applied choices, including child/uncategorized and unavailable IDs,
  without broadening the search or changing transactions.
- [ ] Apply a rolling preset, revisit its URL on another day, and confirm history
  retains its applied dates. Reapplying recalculates the range; saving still stores
  rolling intent. Fixed dates/months and mixed-currency totals retain their meaning.
- [ ] Edit a transaction, then cancel Back and Forward between query entries.
  Correction, editor, focus and URL remain intact; no extra history entries or
  duplicate writes. Accept navigation and verify the destination query. Repeat
  with staged import corrections and a selected file outside the current list page.
- [ ] Change import file status, file selection and file-list page. Back/Forward
  restores the selection. Automatic first-file selection/page normalization adds
  no second history entry. Completed/private/Viewer imports retain existing permissions.
- [ ] Change annual year/scope, follow a drill-down, and return. The original
  report period/scope are restored. Changing current-household context retains
  visibility checks and never claims another household's report reconciles.
- [ ] Delay or fail an old query, navigate to another query, then release it.
  Old rows, totals, errors and save-refresh completion cannot overwrite the
  new view or clear a newer correction. Failed reads have safe retry behavior.
- [ ] At desktop/narrow layouts and 200% zoom, keep focus on a filter or scope
  control while using Back/Forward. No heading-focus jump or new-page announcement
  for same-path changes. Real page changes, Skip and Help topic focus still work.
- [ ] Open a malformed filter URL: show a correctable error; do not load/export
  unrestricted transactions. Reset or correct/apply filters to recover.

### Async read ownership and recovery (#214)

Use fictional Development/Scratch data or the read-only browser harness. The
owner's wider #197 manual sweep may remain deferred; do not mark these checks
passed solely because automated tests pass. No database migration is required.
See [read ownership rules and verification](async-read-ownership.md).

- [ ] Delay a session status read, then sign out or complete confirmation. Release
      the older response: it must not sign the user back in or undo confirmation.
      Repeat overlapping status checks returning in reverse order. Only the latest
      attempt finishes the current feedback; canceled reads do not show network errors.
- [ ] Delay membership refresh while changing users or confirmed-email eligibility.
      Former-user memberships, selection and errors must not appear in the new
      context or overwrite its saved selection. Same-user refresh retains a valid
      deliberate household selection; canceled switching still preserves edits.
- [ ] Refresh provider data with an open edited form. A same-context refresh/failure
      retains its values and explains retained/stale data. Controls are unavailable
      while the retained region is pending/stale; the retry remains usable outside
      it. Retry restores access without remounting/resetting the editor. Confirmed
      logout/access revocation removes private content, rather than retaining it.
- [ ] Test initial import-list/detail failure separately from a successful empty
      list. Fail a subsequent refresh of that empty list: no current “No imports
      yet” claim appears. Retained rows on a detail refresh failure are clearly
      stale and cannot be edited until a successful read-only retry.
- [ ] Delay import A's detail or list refresh; select/filter to B and correct a B
      row. Release A's response. B's selection, corrections, messages and rule
      preview remain intact. Repeat A → B → A and leaving the page during the read.
- [ ] Fail a rule-preview read. Its named retry reloads matches only, never applies
      rules or saves rows. Unknown/stale match counts cannot enable rule application.
- [ ] Fail a save; safe corrections remain for retry. Separately let a correction
      save or completion succeed, then fail its refresh: the page must explain the
      successful write. Retry only reads data and creates no duplicate transactions.
- [ ] Check keyboard/focus and narrow layout of new status/retry feedback, including
      retained inert forms and account settings without a household. Existing
      guards, private-account permissions, MFA and email-confirmation gates remain.

### Shared layout ownership (#218)

Use fictional Development/Scratch data. These layout slices need no database migration.
See [style ownership and verification](shared-layout-ownership.md) and
the read-only rendered harness in `tools/LayoutQa`.

- [ ] Navigate through Transactions, Import transactions, Review imports,
      Categorization rules and Import profiles. At the same width/sidebar state,
      tabs, headings and content share one left/right column without jumping.
      Upload forms remain narrower but left-aligned; compact review rows, column
      boundaries, Details and internal horizontal scrolling retain their appearance.
- [ ] Repeat with an expanded and collapsed desktop sidebar, 880px, 800px, 760px,
      narrow width and actual 200% browser zoom. Controls and focus rings remain
      readable/reachable without document-wide overflow on the migrated pages.
- [ ] Scroll with the narrow Menu closed and open. Household/profile context
      remains below the actual Menu/navigation height, not hidden underneath it.
      Wrapped household names, multiple-household selection and resized viewports
      retain their correct offset. Profile-menu Escape returns focus to its summary.
- [ ] Tab to Skip to main content. It closes transient narrow navigation and
      focuses the page heading without skipping past section tabs. Navigate to a
      different page and confirm title/focus/announcement; ordinary filters and
      canceled navigation do not steal focus. Check with a screen reader.
- [ ] Make an unsaved transaction correction, import correction, rule edit,
      profile mapping or file selection. Canceled navigation/household switching
      preserves it. Upload/approve/save behavior, budget inclusions, scope/privacy
      and existing keyboard/screen-reader labels remain unchanged.
- [ ] Start a Learn-only tutorial with collapsed/narrow navigation; stable targets
      still reveal and focus correctly. Retry/Back/Exit/Escape remain usable and
      blocked unrelated controls are not keyboard reachable. No financial writes.
- [ ] Switch between Monthly budget, Annual targets, Annual overview, Recurring
      expenses and Categories. Common columns, section tabs and headings remain
      aligned. At intermediate widths with the desktop sidebar expanded/collapsed,
      month/year/scope controls and annual-target rows wrap without overflowing
      the page. Annual tables retain their own labeled horizontal scrolling.
- [ ] Check a long monthly budget: footer clearance still
      follows its measured height, Back to top stays within actions, and calculators
      are not covered. Escape closes the calculator and returns focus. Opening
      another calculator or clicking outside dismisses without applying an amount.
      Repeat near the final row with unsaved text and at actual 200% zoom.
- [ ] Preserve an unsaved monthly amount, annual target/plan-period edit, category
      rename/new subcategory and recurring-expense edit when navigation or household
      switching is canceled. Failed saves retain edits, and successful saves retain
      the existing scope, fiscal-default, allocation and permission rules.
- [ ] Test an empty budget separately from an initial failed load, then a refresh
      failure with retained data. Retry stays visible and stale data cannot be edited.
      Verify Viewer restrictions and personal-account/expense permissions remain
      unchanged; the layout migration grants no additional access.
- [ ] Open Account settings with no household. Main content and profile controls
      remain accessible with no phantom sidebar or empty household context strip.
- [ ] Switch through Dashboard, Financial accounts, Household members/settings,
      Create another household, Change history, Account settings, Help and Tutorials.
      Their common page columns stay aligned; short forms/articles remain readable
      and left-aligned within that column. Repeat with long names and at narrow/zoom
      layouts. Public sign-in and initial household setup remain centered.
- [ ] Open Help while signed out, unverified and without a household. The visible
      return link sits in the title row and leads to sign-in, confirmation or setup
      as appropriate. Topic/deep-link and Back/Forward focus behavior still works.
- [ ] Cancel navigation/household switching with an unsaved account name, household
      setting or financial-account edit; values remain. Failed saves preserve safe
      values. Passwords are not persisted by this layout change. Check initial-load
      and stale-refresh feedback and read-only Household settings for a Viewer.
- [ ] As an authorized application operator, check Users, Account support and
      Administrator access at narrow widths/200% zoom and by keyboard. Check the
      blocked state as an ordinary user and an operator without the required MFA.
      Household roles do not grant operator access. Cancel leaving an unsaved support
      form without losing it. No real reset emails or administrative writes are needed
      for these layout checks; use disposable fixtures for separate action QA.

### Excel workbook import (#22, Part 2)

Use fictional Development/Scratch data only. Apply the new nullable-column migration
through the existing Development procedure and restart the server/client first.
Never use Production data or real email for these checks. Record workbook source
(Excel/version or another exporter), browser, viewport/zoom and role with results.
See [supported layouts and enforced limits](excel-import-foundation.md#enforced-resource-limits).

- [ ] Save a standard Date/Description/Amount/Category/Subcategory workbook as
      `.xlsx`. Preview it on Import transactions: selected worksheet and first five
      original source row numbers are clear. Upload stages drafts only. Review shows
      the worksheet name; row corrections, categories/subcategories, budget choices,
      approval/exclusion and completion still work. Restart/refresh retains provenance.
- [ ] Preview and stage the synthetic `BudgetApp/BudgetApp.Tests/Fixtures/Imports/testtemplate.xlsx`
      sample without resaving it. Its workbook type is declared by an extension default,
      not a part override. The Transactions sheet has two October 7, 2026 rows with
      TestDescXL / TestDescXL2 and amounts 100.51 / 100.52. Both stage as valid drafts;
      official transactions are not created until approval/completion. Macro declarations,
      unsupported explicit overrides and duplicate declarations still fail safely.
- [ ] Use two populated sheets plus blank/header-only sheets. Preview does not stage
      anything or silently merge sheets. Select each usable sheet deliberately and
      verify the preview and staged rows come only from that sheet. Blank or invalid
      headers/merged sheets have explained disabled choices or safe rejection.
- [ ] Hide a populated sheet. It is labeled hidden, never automatically selected,
      and can be deliberately chosen. A hidden-only workbook requires explicit choice.
- [ ] Include leading blank rows and gaps; a row originally at Excel row 9 remains
      row 9 in review/error messages and its official transaction source linkage.
- [ ] Reuse a CSV mapping in Excel and an Excel mapping in CSV. Native numeric and
      date cells, leading-zero text, exact four-decimal signed amounts, refunds and
      debit/credit layouts preserve their meaning. Original CSV defaults remain intact.
- [ ] Map unfamiliar headers, choose an explicit day-first text date and comma-decimal
      number format, save and reuse it. Edit/rename that profile without losing its
      parsing options. A failed save retains mapping choices and unsaved protection.
- [ ] Check 1900/1904 workbooks and native ISO dates. Time-only cells are not silently
      invented calendar dates; unsupported/locale-ambiguous date styles explain how
      to save unambiguous values. Financial totals reconcile after review/completion.
- [ ] Test a saved formula result, missing cache and Excel error in mapped cells.
      Preview warns about stale caches; nothing is calculated or fetched. Missing/error
      values become invalid, correctable drafts with worksheet/row context. An ignored
      formula column does not invalidate an otherwise valid row.
- [ ] Import the same workbook/sheet twice: explicit repeat confirmation is required.
      A different sheet in the same workbook is allowed. Complete equivalent CSV rows
      first, then stage Excel: normal possible-duplicate acknowledgement remains required.
      Completion retry creates no additional official transactions.
- [ ] Try `.xls`, `.xlsm`, encrypted/password-protected files, renamed non-workbooks,
      malformed XML, duplicate/missing headers and unsupported layouts. Errors provide
      recovery guidance and create no partial imports or official transactions.
- [ ] Use a disposable 10,000-row workbook; preview remains bounded to five rows and
      review/completion work. Exceed 10 MB/10,000 rows/cell-length limits and verify safe
      rejection. Automated package tests also cover expansion and metadata limits.
- [ ] Simulate read/upload failure: file, selected sheet, preview and safe edits remain
      available. If the mapping saved but staging failed, retry reuses the saved profile
      instead of creating it again. Rapid double-click/Enter does not send parallel writes.
- [ ] During a slow preview, controls cannot change upload context. Accepted household
      switching/navigation ignores late responses; canceled switching/navigation preserves
      the file/mapping. Replacing a file or changing accounts clears old worksheet context.
- [ ] Owner/Admin may import shared accounts. Viewer may inspect/stage/edit their own
      private account with a compatible existing profile, cannot save shared profiles or
      edit shared-account imports, and cannot discover another member's private workbook.
      Archived accounts reject both preview and staging.
- [ ] At narrow width and 200% zoom, worksheet/profile controls and upload/review actions
      remain reachable. Preview columns scroll inside their region without bleeding into
      adjacent controls. Keyboard/screen reader can identify the selected sheet, table
      headers/source rows, errors, retry and completion actions; focus remains visible.

Automated coverage exercises the neutral dispatcher, CSV parser, limits, input
ownership/cancellation, unsupported formats and staging/approval integration.
Live checklist items above remain manual sign-off, not inferred from test passes.
See [the two-part implementation notes](excel-import-foundation.md).

### Duplicate lookup and completion regression (#208)

Use disposable Development/Scratch data; never import large synthetic files into
the real local Production household.

- [ ] Seed an existing transaction, then import the same date/exact amount with
      leading/trailing whitespace and different description case. It is still a
      possible duplicate and requires acknowledgment; merely similar descriptions,
      different dates, opposite signs, or different four-decimal amounts do not match.
- [ ] Include valid, invalid/missing-field, unmatched, and duplicate rows in one
      file. Duplicate feedback and validation remain separate; rechecking resets
      prior decisions/acknowledgment as before.
- [ ] Approve some rows and exclude/remove others. Complete and verify exactly
      the approved rows, original source-row provenance, category, exact amount,
      and Personal/Household inclusion choices. Excluded rows create no transaction.
- [ ] Reopen/retry the completed import: counts/history stay correct and no extra
      transactions or approval audit events are created.
- [ ] Verify household Viewers cannot complete shared-account imports, but retain
      permitted actions on their own personal-account imports. Other members'
      private imports remain inaccessible.
- [ ] Stage/recheck/complete a larger synthetic file within the configured upload
      and row limits. Record row count and observed responsiveness; no browser
      millisecond threshold is a pass/fail requirement. See the opt-in CPU harness
      in tools/ImportPerformanceBenchmarks for 100/1,000/10,000-row measurements.
- [ ] In automated isolated tests, interrupt completion after a transaction insert
      with a database error and cancellation: official rows, draft links, import
      status, and audit all roll back. Retry succeeds once. Do not provoke failures
      or disconnect the real Production database to test this case.

### Import-file discovery and exact dashboard counts (#209)

- [ ] Review imports defaults to **Unfinished**. Use **Awaiting review**,
      **Completed**, and **All**: each filter operates across the full visible
      history, not just the latest 50 imports. Failed/processing imports are
      discoverable but cannot be approved or edited as ready rows.
- [ ] **Choose an uploaded file** groups **File status** and **Uploaded file**.
      **Review transactions in [filename]** identifies the open file; **Show
      transactions** filters only rows inside it. The file list and selected-file
      refresh controls stay with their respective sections.
- [ ] Changing **File status** opens the first matching file, or an explicit empty
      message such as **No completed files**. It does not keep an unrelated file
      open. Confirming the unsaved-change prompt discards corrections; canceling
      keeps the filter, selected file, corrections, and URL unchanged. A failed
      filter request shows retry guidance, not a claim that no matching files exist.
- [ ] With more than 50 matching files in disposable data, use **Next files**
      and **Previous files**. Each page contains at most 50 files; these controls
      are distinct from **Next rows** / **Previous rows** within one import.
      File paging is hidden when there is only one page, with a matching-file count
      still shown. Transaction-row paging is unaffected.
- [ ] Keep an older unfinished file alongside more than 50 newer completed files:
      it remains discoverable. Repeat with equal upload timestamps; page boundaries
      stay stable when records have not changed.
- [ ] Open an authorized older import by its saved review URL, even outside the
      selected list page/filter. The URL and open import are retained; its selector
      still shows its filename/account/status without technical paging notes. Invalid/inaccessible
      links show recovery guidance, never another user's private data.
- [ ] Edit a row, then cancel list paging, filter/selection changes, selected-import
      refresh, route navigation, and household switching. The selected import,
      correction, and URL remain intact. List-only refresh does not discard edits.
- [ ] Complete an import while viewing Unfinished: the completed file stays open
      read-only, the list count refreshes, and it is available under Completed.
      Discard an eligible staged file: the list refreshes and falls back to a valid
      page if its former last page is now empty.
- [ ] Dashboard **Imports awaiting review** matches every visible ReadyForReview
      import across months/accounts; failed/processing/completed files do not inflate
      that number. Its link opens the Awaiting review filter. Complete an import,
      return to/refresh the dashboard, and verify the count decreases by one.
- [ ] Household Viewers see shared files read-only but can review their own personal
      account imports. Another member's private imports are absent from list,
      counts, and direct lookup; other households remain isolated.
- [ ] In isolated automated checks, distinguish failed list/detail/category reads
      from successful zero results; retries work, stale data is explained, and late
      responses cannot replace the newer filter/import. Do not break Production
      connections to test this case.
- [ ] In isolated automated checks, let a row/bulk correction save succeed but
      fail its subsequent detail read. Corrections remain visible, write controls
      stay disabled, and guidance distinguishes a saved change from a failed refresh.
      Retrying loads the saved values without repeating the write.
- [ ] Keyboard-test filters, file selector, both pager types and retry controls.
      Review rows are compact and column-aligned: date, amount, description,
      categories, Personal/Household budget choices, status, and review actions.
      Visible vertical dividers align with each header and separate the same columns
      in every row, with clear spacing between Household and the review status.
      Alternating white and lightly tinted rows make adjacent transactions easy to
      distinguish without obscuring controls, warnings, or keyboard focus.
      Budget labels, validation/duplicate badges, and actions (including **Save and
      approve** on edited rows) stay inside their own columns at narrow widths and
      200% zoom; longer content wraps rather than overlapping a neighboring column.
      **Details** expands row save/reset, rule creation, removal, and privacy
      explanations without discarding edits. Invalid/duplicate warnings remain
      visible while Details is closed; read-only rows never expose write actions.
      At narrow widths and 200% zoom, focus and horizontally scroll the review
      region to reach every column; the rest of the page must not overflow.
      Check narrow widths and 200% zoom for wrapping, visible focus and readable
      labels. No broad visual redesign or sticky warning fix is included here (#201).

## Transactions and export

- [ ] Transactions load for all visible accounts.
- [ ] Date, account, description, category type, category, subcategory, and
      uncategorized filters work individually and together.
- [ ] Pagination retains the applied filters.
- [ ] Editing a transaction saves the intended date, amount, description, merchant,
      notes, category, and budget treatment.
- [ ] Cancelling an edit restores the saved values.
- [ ] Navigating away from an unsaved edit asks for confirmation.
- [ ] Choosing Stay preserves the edit; choosing Leave discards it.
- [ ] Excluded and voided/reversal behavior is represented correctly.
- [ ] Private personal transactions remain visible only to their account owner;
      explicitly Household-included transactions expose only the shared projection.
- [ ] CSV export contains only transactions matching the active search and filters.
- [ ] Export columns are human-readable and spreadsheet-safe.
- [ ] Export does not expose internal IDs or unrelated household/personal data.

## Monthly budgets

- [ ] Household and Personal scopes show only authorized data.
- [ ] A blank Draft budget can be created.
- [ ] A previous month can be copied into a new Draft.
- [ ] Annual targets can populate selected Draft months.
- [ ] Existing Draft replacement requires explicit confirmation.
- [ ] Active and Closed budgets are not silently overwritten by annual allocation.
- [ ] Overall-category and detailed-subcategory modes cannot conflict.
- [ ] Budget amounts save and remain correct after refresh.
- [ ] The calculator keypad performs `+`, `-`, `*`, `/`, decimal, and parenthesized
      calculations and applies the selected result only when requested.
- [ ] Invalid and negative calculations do not alter a budget field.
- [ ] Actual, remaining, uncategorized, and currency-mismatch values are plausible.
- [ ] Draft activation, return to Draft, closure, and reopening obey their rules.
- [ ] Deleting a Draft requires confirmation and does not delete transactions.

## Grouped monthly/historical/annual actuals (#210)

Use disposable Development/Scratch data, not Production. Automated fixtures and
SQL profiling: `tools/BudgetActualsBenchmarks/README.md`. This change has no new
controls, migration, financial write or average-calculation redesign.

- [ ] Compare Monthly budget Actual/Remaining, previous-month Actual, historical
      Average/month and Annual overview with pre-change figures and transaction
      drill-downs. Repeat both Personal/Household scopes and Owner/Viewer users.
- [ ] A shared personal-account expense selected for both budgets counts once in
      each selected budget. Another member's private-only expense (including a
      stale Personal selection after it is unshared) contributes nothing visible.
- [ ] Expense refunds retain their negative sign; positive income-category values
      do not become income or spending. Uncategorized +10 and -10 in one month
      remain +10 spending and +10 income annually, not net-zero cash-flow measures.
      Monthly uncategorized retains its existing signed net behavior.
- [ ] CAD/USD and mismatch **transaction** counts remain unchanged, even when many
      mismatches share one category. Test four-decimal values, inactive categories,
      direct parent and child amounts, excluded/voided rows, and year boundaries.
- [ ] Missing monthly/category budgets retain No budget/null Remaining; budgeted
      zero remains a real zero budget. Empty periods show zero actuals, not failed
      loading; no existing budget/transaction/inclusion is modified by viewing.
- [ ] Run disposable 1k/10k/100k SQL Server profiling. Exact old/new parity succeeds;
      returned row counts reflect category/month/currency groups rather than history
      size. Record logical reads, p50/p95, allocations and actual query plans; inspect
      spill/index use before proposing indexes. Do not use timing gates in unit tests.
- [ ] Loading/failure/retry, narrow/zoom layouts, drill-down links, and unsaved budget
      edits still behave as before. Automated parity is not live manual sign-off.

## Transaction budget inclusion (#182)

Use fictional CAD 1,200 rent in a personal account owned by User A. User B must
belong to the same household. Verify against a separate Household and Personal
monthly budget; the planned amounts do not need to match.

- [ ] Apply `AddTransactionBudgetInclusion` to Development/Scratch; verify existing
      Household/Personal totals and excluded transactions remain unchanged.
- [ ] Import rows initially use the source account's old default: Household only
      or the account owner's Personal only.
- [ ] During review, select Personal + Household; save individually and using
      Save all corrections; choices survive refresh, row filters, and pagination.
- [ ] Bulk budget inclusion supports Personal only, Household only, both, and
      neither. Verify current-page versus all-matching scope across more than
      100 rows, cancellation, preview counts, and keeping typed corrections.
      Apply stages changes; Save all corrections persists them. Excluded,
      linked, and permission-protected rows are skipped, and changed approved
      rows require review again. A failed bulk save keeps the staged choices.
- [ ] Category rules preserve inclusion choices. Approval/completion creates only
      one transaction; repeating completion or re-uploading does not bypass the
      existing duplicate safeguards.
- [ ] An approved row with neither budget selected still creates a ledger row.
      An excluded review row creates no transaction.
- [ ] The same CAD 1,200 counts once in A's Personal and once in Household actuals;
      no split amount or duplicate category line appears.
- [ ] Change inclusion later on Transactions; monthly, prior-month/history, and
      annual totals update; planned budgets, annual targets, and statuses do not.
- [ ] Repeat with Draft, Active, and Closed budgets. Closed actuals remain live,
      consistent with existing reporting behavior.
- [ ] User B sees only the shared date, amount, currency, category, description,
      source/status and generic private-account label. Private account ID/name,
      notes, merchant, posted date, account details, raw CSV/import are unavailable.
- [ ] B cannot change A's financial details or Household inclusion, even as Admin.
      B can add/remove the visible transaction from B's own Personal budget without
      changing A's Personal selection.
- [ ] A Viewer can choose their own Personal inclusion but cannot change Household
      inclusion, including on a personal account they own.
- [ ] Unsharing a private expense hides it from B and B's Personal reports; B's
      stored inclusion choice does not grant access to private data.
- [ ] A shared-account row selected for Personal belongs to the selecting reviewer,
      not whichever member completes the import. Other reviewers cannot reassign
      that choice; after completion they can independently add their own choice.
- [ ] Budget/currency/spending/date/category filters and annual drill-downs reconcile
      with the report. Expense refunds, income, uncategorized rows, voided rows,
      currency mismatches, and deactivated categories retain the existing rules.
- [ ] List pagination and CSV export contain one row per transaction; exports
      display inclusion and redact private source details.
- [ ] Changing account scope does not automatically rewrite saved inclusion.
- [ ] Failed saves retain edits; route/filter/page/household changes warn; Reset
      requires confirmation. Saving one row does not discard another row's choices.
- [ ] Two-tab saves return a reload conflict rather than overwriting newer choices.
- [ ] Household Activity contains safe shared change summaries; Personal choices
      and private notes/account information do not leak into household activity.
- [ ] Test checkbox, save, reset, and reload controls with keyboard and narrow layout.

See [transaction budget inclusion](transaction-budget-inclusion.md) for rollout
instructions and the privacy contract.

## Annual targets and annual overview

- [ ] A fiscal year and start month can be selected, including a non-January year.
- [ ] Household fiscal-year default affects new plans without rewriting saved plans.
- [ ] Overall-category and subcategory annual targets save without conflicts.
- [ ] Additional target lines can be saved after the initial save.
- [ ] Monthly and quarterly equivalents calculate correctly.
- [ ] The annual-target calculator applies results correctly.
- [ ] Creating selected monthly Drafts reports created, replaced, skipped, and
      protected months clearly.
- [ ] Changing a monthly budget does not change the stored annual target.
- [ ] Changing an annual target does not silently resynchronize existing months.
- [ ] Annual overview totals reconcile with the underlying monthly budgets.
- [ ] Actual totals reconcile with filtered transactions for the same period/scope.
- [ ] Months with no budget are distinguishable from months budgeted at zero.
- [ ] Draft, Active, and Closed month statuses display correctly.
- [ ] Links open the relevant monthly budget or filtered transaction view.
- [ ] Click annual total, parent category, subcategory, individual month, and
      uncategorized spending links in both Household and Personal scopes. Active
      filters preserve period, inclusion, currency, and category/spending rules.
- [ ] Use more than 100 matching transactions. Matched amount covers every page
      and reconciles with the clicked report amount; changing pages does not
      change that total. CSV export includes all matching rows exactly once.
- [ ] Include refunds, income, transfers, excluded/voided rows, deactivated
      categories, and mixed currencies. Drill-downs retain the report rules,
      and clearing currency shows separate totals rather than one combined sum.
- [ ] Edit filter controls without applying: results/export retain active filters
      and the page explains the pending change. Apply or Reset: the view is marked
      as changed. Restore report filters returns to the original matching set.
- [ ] Unsaved transaction/inclusion edits are protected when restoring report
      filters, changing pages, switching household, or returning to the report.
- [ ] Return to Annual overview preserves year and scope. A different household
      does not claim to match the original report. After another user edits saved
      transactions, reloading the report reconciles the latest totals.
- [ ] Empty results show a zero for the selected currency. A failed list/refresh
      hides unreliable totals and offers Retry without silently clearing filters
      or discarding another row's unsaved choices.
- [ ] A shared private-account row remains redacted for other members in list
      and export; private-only rows do not contribute to their matching totals.
- [ ] Empty-category, empty-budget, and empty-transaction years render safely.

## Annual financial accessibility regression (#179)

Use Development/Scratch fixtures and record the browser, screen reader/version,
viewport, and actual browser zoom. See
[the annual accessibility guide](annual-financial-accessibility.md). Automated
semantic tests do not replace live screen-reader or zoom sign-off.

- [ ] In both Household and Personal Annual overview, navigate the category table
      with a screen reader. Its caption identifies scope, year, and currency;
      every amount announces the correct category and Budgeted / Actual /
      Remaining / Average actual per month measure.
- [ ] Check root and subcategory rows without relying on color or indentation.
      Children identify their parent path, and root totals explain that they
      include subcategories. Duplicate names remain associated with the correct
      row. Deactivated and long category names remain understandable.
- [ ] Compare missing budgets with saved zero budgets: No budget is not a zero,
      and missing remaining is explained rather than an unexplained dash.
      Negative actual/average values have their sign and Negative amount text;
      negative remaining has its sign and Over budget text.
- [ ] Category links remain keyboard reachable and open transactions with the
      correct category, year, budget inclusion, currency, and household context.
      Report values still reconcile; the presentation does not alter calculations
      or combine overlapping Household and Personal totals.
- [ ] At approximately 390px width and at actual 200% browser zoom, the page stays
      within the viewport. Focus the named category-table region and scroll
      sideways with arrow keys to reach every column; focus remains visible,
      headers remain available, and long names do not overlap amounts. Tab and
      Shift-Tab can enter/leave the region and reach its category links.
- [ ] Empty category responses and future/partial-year average explanations remain
      clear. Existing loading, stale, failure, and Retry states still work.
- [ ] In Household settings, Default fiscal-year starting month has a visible label
      and announces its explanation. It is clearly distinct from Fiscal year
      begins for the current plan on Annual Targets. Editor/Viewer users cannot
      save the shared default, including through the compatibility endpoint.
- [ ] Change the household default with the keyboard, verify unsaved-change
      protection, then save once. New unsaved plans use it; the selected saved
      annual plan and existing monthly budgets do not change. No allocation or
      annual-target write occurs as a side effect.

## Dashboard and activity history

- [ ] Dashboard panels load, rearrange, and retain their saved layout.
- [ ] Dashboard values change appropriately after a transaction or budget update.
- [ ] Activity history shows successful important household actions.
- [ ] Personal activity is visible only to the person who owns it.
- [ ] Household activity is visible to authorized household members.
- [ ] Date, user, action, and entity filters work.
- [ ] Failed operations do not create misleading success events.
- [ ] Audit records cannot be edited or deleted through normal application actions.
- [ ] No passwords, tokens, full uploaded files, or unnecessary sensitive values
      appear in activity details.

### Lightweight dashboard summaries (#211)

Use fictional Development/Scratch data. No schema migration is required. Restart
the server/client after updating; do not use a Production database or real email
for this verification. Automated tests do not complete the live checks below.

- [ ] For the same month, Household/Personal scope and currency, compare dashboard
      Budgeted, Actual and Remaining with Monthly budget. Check Overall/Detailed
      categories, explicit zero, inactive categories with amounts, refunds and
      four-decimal values. Parent/child totals are not double-counted.
- [ ] Check no saved budget separately from a saved zero budget. No budget is
      labeled as such; transactions remain independent. Mixed-currency warnings
      retain exact transaction counts; no amounts are silently converted.
- [ ] Follow the monthly-spending and uncategorized links. Month/scope/currency
      filters survive; the uncategorized attention count matches the filtered
      transaction list. Positive uncategorized spending is counted for attention;
      the monthly uncategorized amount retains its existing signed-net meaning.
- [ ] More than 50 ready imports still give the exact awaiting-review count.
      As a Viewer, household imports remain read-only and own personal imports
      remain permitted. Other members' private imports are not counted.
- [ ] With Recent transactions hidden, inspect the Network panel: one
      dashboard-summary request, no budget-editor/account-list/import-summary or
      normal transaction-list requests from the dashboard. Layout/auth/tutorial
      requests are separate and expected. The response has recent=null.
- [ ] With a saved Recent transactions card, load the dashboard: the summary
      requests includeRecent=true and returns at most five minimal records, not
      100 rows or list totals. Recent records remain across periods/scopes and
      currencies, with date/ID ordering. Another member's explicitly shared
      expense masks the private account; unshared records remain invisible.
- [ ] Add/remove Recent transactions in Customize dashboard. It loads only when
      shown; changing columns/reordering alone does not reload the summary.
      Cancel, failed save, successful save and unsaved-navigation protection still
      retain the intended layout and keyboard focus.
- [ ] With Recent transactions hidden, getting-started guidance still distinguishes
      no visible transactions from existing visible transactions, and recognizes
      an active visible account without loading a full account list. Viewers do
      not gain editing/setup actions. Another member's private records do not
      suppress the current user's genuinely empty setup state.
- [ ] Fail the initial summary request: no false empty/no-budget claim; Retry
      loading works. Fail a refresh: retained data is explicitly stale. Switch
      household/month/scope while a request is delayed: old data disappears and
      the late response is ignored. A 401/403 removes retained financial data.
- [ ] Verify the summary response has Cache-Control: no-store and changing users
      or households never reuses another context's records. At narrow widths and
      200% zoom, cards/links retain their existing layout and keyboard usability.

Measurements and repeatable synthetic verification are documented in
[dashboard-summary-performance.md](dashboard-summary-performance.md).

### Guided CSV/Excel import task (#253)

Use disposable Development/Scratch files/accounts only; see [implementation and
resume boundaries](import-tutorial.md). These are human acceptance cases, not
checked automatically by the synthetic browser harness.

- [ ] Tutorials shows Import and review transactions as an available Guided
  financial task, without the duplicate CSV-only Coming soon card. Getting
  started and other planned tutorials remain usable/clearly unavailable.
- [ ] Start/Replay/Resume begins with a clear real-data warning and an explicit
  new-upload versus existing-import choice. No start/Next/Back/Retry action makes
  a financial/configuration write or chooses/restores a local file automatically.
- [ ] Confirm account/currency/scope, choose a CSV, stage deliberately and verify
  no official transactions exist yet. Next waits for successful staging, not a click.
- [ ] After upload, try both the page's Review this import link and the coach's
  Review staged import button. Both open the exact batch and move guidance to
  Confirm the selected import. Canceled navigation stays put without duplicate
  prompts; Ctrl/Cmd/new-tab clicks leave this tab's checkpoint unchanged. No extra
  upload, approval, save or transaction-creation request occurs.
- [ ] Preview a multi-sheet .xlsx, explicitly choose one worksheet, inspect saved
  cell results/profile/sign/date/number formats, then stage that worksheet only.
- [ ] Use an existing profile and an unknown structure requiring mapping. Save
  profile and upload explains the configuration/staging effects. Viewer cannot
  save shared mappings; their permitted Personal account flow still works.
- [ ] Inspect/correct rows, Details, filters and more than 100 rows. Dirty row or
  rule edits prevent Next until saved or deliberately discarded. Paging keeps edits;
  the guide never demands a meaningless edit to an already-correct record.
- [ ] Inspect Personal/Household/both/neither and bulk current-page versus all-
  matching choices. Full-amount overlap, sharing exposure, skipped counts and
  Exclude-versus-neither are explained before the relevant actions.
- [ ] Set budgets for multiple rows is visible inside the top Prepare rows
  workflow, with one row filter above it and Save all corrections directly below
  the choices. The tutorial highlights this group, explains scope/Apply/Save,
  waits for saved changes, and permits keeping existing choices. Test current
  page and filtered all-matching scopes across more than 100 rows; row edits and
  protected/excluded-row skips are preserved. Check desktop and narrow layouts.
- [ ] Duplicate/invalid/unchecked rows require deliberate review. Repeated-file
  allowance is not row acknowledgment. Every pending row needs a saved decision;
  approving alone still creates no official transactions.
- [ ] Final creation explains the file/account/count/effect before the normal
  explicit action. Next/Finish unlock only after fresh Completed status. Verify
  Transactions/Change history; excluded-only completion creates zero records.
- [ ] Slow/failed saves and a lost completion response never trigger tutorial
  retries. Read saved status to reconcile; confirmed Completed leads to verification,
  not another Create/upload. A failed refresh is not zero data or success.
- [ ] An unfinished import tutorial offers Start again (not Resume), with a short
  saved-work explanation. It starts at task selection without deleting saved
  imports. Getting started offers both genuine Resume and Start again.
- [ ] Restart reselects context. Already Completed skips to verification without
  writes; Reversed/Failed/Processing is not reopened. Change account/import/household,
  revoke permission and resolve old delayed requests: no silent retargeting or leaks.
- [ ] Dimmed spotlight and compact dark coach fit desktop/390/320px and real
  200% zoom. Prompts are short; More details starts closed on each step. Scroll
  space/Show me keeps bottom controls reachable without trapping them under the
  coach. Forms, errors, dialogs and below-fold targets remain usable.
- [ ] Scroll the page up/down across the fixed coach and horizontally within the
  row grid: the ring follows the full control, not a cropped or drifting box.
- [ ] Duplicate-file rejection and upload/save failures show the actual message
  in a persistent top floating notice, with keyboard focus and a Dismiss control.
  Dismiss retains the inline error; the next failure opens a new notice. No auto
  retry, duplicate acknowledgment, data loss or tutorial step advance occurs.
- [ ] While a visible page error exists, dimming lifts and Needs attention/Show
  error are available. Correct the problem with the normal controls; the guide
  continues on the same step once the error clears. Test read/row-validation
  errors too, and verify notices still work outside a tutorial.
- [ ] With keyboard/screen reader, each new step is announced/focused, Show me
  reaches the intended area, normal forms remain usable, and Escape/Exit
  returns focus appropriately. Missing/hidden targets allow retry/exit, never a
  skipped required outcome. Guarded canceled navigation never advances the task.
- [ ] Exit promptly during delayed/failed tutorial-progress saving and financial
  requests: saved work remains, requests are not replayed/canceled by the tutorial,
  dirty form warnings remain. Getting started retains its original inert/keyboard
  behavior and replay; no private data or files appear in progress metadata.

### Build your first budget: quick monthly guide (#260, slice 1)

Use disposable Development/Scratch plans. See [scope, workflow and recovery
contract](budget-tutorial.md). Annual-target guidance is a later slice, not a
completed path in this version. Do not mark these human checks passed from tests.

- [ ] Tutorials shows Build your first budget as an available Guided financial
  task. It opens the real Monthly budget page with short spotlight prompts and a
  real-data warning. Annual targets are clearly deferred; no example-only page.
- [ ] Choose household, month/year and scope deliberately. Owner/Admin can use
  permitted Draft/Active plans; Viewer cannot edit either scope. Closed is not
  reopened, missing categories are explained, and failed/stale reads are not
  treated as absent budgets. Starting/selecting/Next/Back never creates a plan.
- [ ] Absent month requires the normal Create blank budget button. Wait for a
  confirmed Draft before continuing. Existing Draft/Active continues without a
  duplicate create, forced edit or redundant save; replay preserves it.
- [ ] Enter Overall or Detailed plans, including blank and zero. Cancel a mode
  switch that would clear other amounts: keep all inputs. Confirm deliberately:
  only the intended mode's lines save. Calculators, category fields and Total
  remain usable. At least one confirmed planned amount, including zero, is
  needed to finish; blank is not zero and Actual is not a planned amount.
- [ ] Guide the category total, a real subcategory breakdown, then two further
  categories when available. The highlighted field shows its name. Detailed
  amounts sum into the parent total without adding an Overall amount on top.
  Changing modes does not move the guide to another category unexpectedly.
  Existing Detailed setups can be kept; missing subcategories/fewer categories
  are explained, not invented. Optional categories may remain unplanned.
- [ ] Next from planning to total review keeps dirty amounts without a discard
  prompt. Save budget is explicit; pending/failed saves cannot advance as success.
  Correct a validation rejection. Existing saved unchanged amounts need no save.
- [ ] Activation is explained before its page action. Keep as draft makes no
  status request. Clicking Activate waits for saved Active; existing Active
  does not activate again. Completion verifies the bound month/scope and saved status.
- [ ] At the last budget step, Continue budgeting marks the tutorial complete,
  removes the coach and leaves the same month/scope/amounts open and editable,
  with no budget reload or write. Return to tutorials also marks it complete but
  opens the tutorial list. Test both with Draft and Active budgets; dirty or
  uncertain state still blocks either completion choice. Exit remains unfinished.
- [ ] After Continue budgeting or Exit/Escape (including replay), scroll to the
  very bottom. The removal/replacement warning and its collapsed or expanded
  help sit fully above the fixed action bar. Repeat on desktop and narrow mobile,
  with Draft/Active budgets and wrapped buttons; the reserved space follows the
  current bar's height rather than the bar removed when the tutorial closed.
- [ ] The main prompt (not just More details) explains Draft = saved, still
  planning; Active = the plan being used. Both are editable and show actuals.
  Active is protected from annual-target replacement, not an amount lock or a
  transaction-creation action. Choosing status is a separate later step.
- [ ] Simulate lost create, save and activation responses after server success.
  Check saved budget reads current state before any new intended change; it never
  resends the command. Cancel a dirty-input reload prompt to keep inputs; confirm
  only when ready. A failed reconciliation stays blocked and does not mean zero
  records. Resolve a delayed response after changing household: no old data apply.
- [ ] Change period/scope/household or role mid-guide: advancement blocks until
  explicit reselection. Remove/change the budget or close it elsewhere and refresh:
  stale steps do not claim completion or automatically recreate/reopen anything.
- [ ] Exit/Escape during editing or delayed progress saving removes the guide
  immediately and preserves edits/saved work. Normal navigation prompts still
  protect dirty input. Start again/Replay begins with selection; no false Resume
  label, stored private financial context or replayed write.
- [ ] At desktop, 390/320px, short landscape and real 200% zoom, the coach/ring
  follows scroll, Show me reaches the input, and normal Save/Activate controls
  are not covered. During guidance the save bar is in page flow; after Exit its
  normal fixed placement/Back to top remains correct.
- [ ] Keyboard/screen reader: new steps focus/announce, real forms and confirmation
  controls work, Escape/Exit and focus return remain available. Hide a target and
  restore it: Retry/Exit recovers without skipping a required write outcome.
  Block progress saves: guide remains usable without financial retries.
- [ ] Getting started still follows its navigation targets/learn-only focus
  policy. Import tutorial still follows its real-page outcomes, errors and replay;
  shared companion support has not changed those workflows.

### Reverse an approved import (#113)

Use disposable Development/Scratch CSV and Excel imports, not Production data.
See [workflow, safety and audit contract](import-reversal.md).

- [ ] Complete a small CSV import and a selected-worksheet Excel import. On Review
  imports → Completed / undone → select file → Preview undo, verify account, currency,
  worksheet/source row, original values, eligible/blocked counts and the explicit
  explanation. Merely previewing changes no financial data, import state or activity.
- [ ] Cancel Undo import confirmation: nothing changes. Confirm it: all linked
  official transactions are voided together, import status becomes Reversed, and
  one activity event identifies the actor, time, source import and affected count.
  Original drafts/transaction IDs and worksheet/row history remain intact.
- [ ] Check transaction totals/export, dashboard cards, monthly budget and annual
  overview before/after. Only this batch disappears from active reads; manual
  transactions, other batches and ordinary void history remain unchanged.
- [ ] Double-click, refresh, and repeat the same command: no duplicate audit or
  second reversal. Simulate a lost response: refresh reads the saved status, never
  automatically resending undo. Reloaded Reversed imports remain read-only.
- [ ] Edit/void one transaction or revoke permission after preview but before
  confirmation. Nothing else is undone. Refresh explains the new blocker/status.
- [ ] Failed/canceled saves roll back voids, status and audit together. Exercise
  SQL Server concurrency/deadlock behavior on disposable data before using undo
  with important data; failed responses require status reconciliation.
- [ ] Re-upload the same CSV/Excel after undo: same-file warning requires explicit
  allowance, a new batch stages, voided originals are not active duplicate matches,
  and normal review/approval is required. Old imports cannot be reopened/completed/
  discarded. Other still-active duplicate transactions remain flagged.
- [ ] Edit one official transaction, change budget inclusion, or void it. Refresh
  the preview: that row blocks the whole batch. Another row's eligibility does not
  imply partial undo is allowed. An excluded-only batch has nothing to reverse.
- [ ] More than 100 approved rows have stable bounded preview pages. Check signed
  and four-decimal amounts, long descriptions and excluded rows; no unrelated or
  manual transactions appear. Retain original CSV/Excel source history.
- [ ] Household Viewers cannot preview household-account undo. A Viewer who owns
  a personal account can preview its import. Other members, including household
  admins, cannot preview/undo that private import via UI or direct URL/API. Its undo
  activity is private to the personal account owner, not household activity.
- [ ] Retry a failed read, close during loading, change household/file, and revoke
  access before refreshing. Stale responses cannot replace the new selection and
  access failures remove retained private data. No read issues an undo/write or
  activates the existing import completion command.
- [ ] At 320/390px, desktop, keyboard-only and real 200% zoom, table headers remain
  associated, overflow is local, and Preview, Close, Refresh/Retry and paging stay
  reachable without losing staged edits.
- [ ] Server diagnostics identify preview user/import and eligible/blocked counts
  or rejection type, but contain no descriptions, amounts, filenames, raw rows or
  secrets. No household activity entry falsely claims the preview reversed data.

### Refined interface (#201)

See [approved direction and implementation boundaries](ui-enhancement.md). These
are manual acceptance cases, not checked by synthetic screenshots or unit tests.

- [ ] Compare Dashboard, Transactions/Import review, Monthly budget, Annual targets,
  Annual overview, account/household settings and Help on desktop. Georgia headings
  with sans-serif lining/tabular money values, warm surfaces, green actions and panel
  shapes form one system. Page columns/tabs stay aligned when navigating.
- [ ] Expanded and collapsed sidebar retain all six main destinations, child pages,
  current-location cues and tutorial targets. Day to day/Manage/Support clarify
  grouping without losing account settings, household context or operator access.
- [ ] The usual three-card overview has a prominent financial summary. Existing
  customized card orders/columns, empty layouts, dragging, Earlier/Later, failed
  saves and Cancel still work without silently rewriting preferences. Amounts and
  report links retain their exact month/scope/currency meanings; no sample numbers
  or invented category breakdown appears in real data.
- [ ] Without a file, Upload for review remains disabled. Select a disposable file
  larger than 10 MB and try uploading from the bottom of the form; then try a
  disposable upload/save that fails. The explanation is brought into
  view below the sticky header when necessary, is keyboard reachable and remains
  available. Visible/unchanged errors do not repeatedly steal focus. Safe entered
  values remain; failure does not automatically retry or approve financial writes.
- [ ] Review 880/800/760px, real phones and 200% browser zoom. Menu, household
  switching, profile Escape, Skip, focus indicators, touch targets and on-screen
  keyboards remain usable. No document-wide horizontal scrolling; wide grids
  scroll within themselves and labels never bleed between columns.
- [ ] At the end of monthly and annual editing pages, Save, Activate/Delete where
  permitted, calculator and Back to top remain separate and reachable. Buttons
  wrap without clipping/overlap, and measured footer clearance protects the final
  editable row. Cancel navigation and verify dirty data survives.
- [ ] On a phone and in landscape, open Menu: the page does not jump, all six
  groups/children are reachable by scrolling within the menu, and it paints above
  fixed budget actions. Escape returns focus to Menu; outside tap, keyboard focus
  leaving the menu, Skip and successful navigation dismiss it. Canceled dirty
  navigation keeps the menu and edits intact. Tutorial navigation still works.
- [ ] On narrow budgeting/import/settings pages, section tabs form a single local
  scroll lane. Current tabs are visible on direct URLs and after rotation. Tab
  through offscreen links; no link is lost and the page does not scroll sideways.
- [ ] Dashboard Budgeted/Actual sit side by side and Remaining stays clearly
  labeled below. Try negative and long amounts, custom card orders, setup/tour/MFA
  prompts, stale data and Viewer access. No financial/scope information is hidden.
- [ ] Mobile monthly footer totals/actions and Back to top do not overlap, including
  after opening the on-screen keyboard and rotating. Last-row fields/calculator
  remain reachable above the footer. Import review still exposes every column,
  budget inclusion, status, Details, Approve and Exclude through local scrolling.
- [ ] Record mobile-specific design feedback separately before calling the new
  mobile experience finished. Repeat with Viewer/private-account permissions,
  no household, empty/zero/negative totals and failed/stale reads.

### UI cleanup and mixed dashboard (#200)

Use the [navigation and dashboard guide](ui-cleanup.md) for the exact summary
meanings. Run with fictional Development/Scratch data, including another member,
a Viewer, a personal account, two households and multiple currencies.

- [ ] Six main destinations are visible: Dashboard, Transactions, Budgeting,
      Financial accounts, Household and Help. Expand each group and reach every
      related page; its page section menu exposes the same destinations.
- [ ] Current child pages expose exact current-page state, while their main group
      identifies the section. Account settings/sign-out are in the profile menu;
      application administration appears only for authorized application operators.
- [ ] Open the profile menu using Enter/Space, Tab through its links, then Escape:
      it closes and returns focus. Account settings still work without a household.
- [ ] Desktop sidebar collapse preserves its per-user preference. At 390px,
      800px and 880px, Menu/section toggles and scrolling reach every destination.
      Accepted navigation closes the narrow menu; canceled dirty navigation keeps
      both the current page and edits. Check long household/display names.
- [ ] Replay Getting started with collapsed navigation: Financial accounts,
      Budgeting and the hidden Import transactions link are revealed and usable.
      Tutorial steps still advance, and no financial/configuration write occurs.
- [ ] Page headings, section menus, primary actions, forms and feedback have
      consistent spacing. No repeated logo/Return to dashboard bar in the full
      shell; standalone/public workflows retain useful return navigation.
- [ ] At wide desktop and narrow widths, switch through Transactions, Import,
      Review imports, Rules and CSV profiles: content edges, tab-row position and
      heading position do not jump. Repeat for Budgeting, Household and Help tabs.
      Different descriptions, help, loading and error states do not displace tabs.
- [ ] Dashboard, Financial accounts, Account settings, Household settings, Help,
      Tutorials and all other app pages share the same outer content lane. Narrow
      forms/cards remain left-aligned inside it. Context header and budget save
      bars align with that lane, including with the sidebar collapsed.
- [ ] Open Monthly budget directly and wait for its data, then scroll down:
      Back to top appears inside the action bar, never underneath Save budget.
      Reach the final category rows and removal guidance without the bar covering
      them. Repeat with wrapped actions at 390px/800px and 200% zoom, collapsed
      sidebar, unsaved changes, and a viewer/read-only budget. Back to top works;
      leaving the page restores the ordinary floating button on other pages.
- [ ] From a long/scrolled page, select another page via the sidebar or section tabs: the next page starts
      at the shared top with its tabs visible and its heading focused. Short and
      tall pages do not shift sideways when their scrollbar requirements differ.
- [ ] New/default dashboard shows Financial overview, Needs attention and Quick
      actions. An existing custom layout keeps its old cards, order and columns.
      Reset to default adopts the three-card layout only when deliberately chosen.
- [ ] Add/remove/reorder cards with both drag and Earlier/Later, change columns,
      save and reload. Add optional Recent transactions. Layouts remain private
      to the current user/household; another member's choices do not change.
- [ ] Dirty layout edits warn on page navigation, refresh, sign-out and household
      switching. Cancel keeps edits. Failed saving preserves the draft; successful
      saving clears protection. Summary month/scope changes do not erase layout edits.
- [ ] Compare Budgeted/Actual/Remaining with the same monthly budget. Include
      parent/child lines, budgeted zero, negative remaining and uncategorized
      spending. No double-counting, hidden currency conversion or bank-balance claim.
- [ ] Switch Household/Personal scope and summary month. The card labels and
      financial values follow the selection. Transactions counted in both scopes
      are not duplicated or summed across two budgets.
- [ ] Follow View spending/Uncategorized spending: the transaction filters keep
      the exact month boundaries, selected budget inclusion and currency. Include
      leap February and a household time-zone month boundary.
- [ ] Imports awaiting review matches all visible ReadyForReview imports, including
      imports outside the selected month. Completed imports do not count. Other
      members' inaccessible personal imports/transactions never appear.
- [ ] Recent transactions shows at most five visible records with their own
      currencies, not a combined monthly total. Quick actions only navigate;
      viewing/refreshing the dashboard does not create budgets or transactions.
- [ ] After successful empty reads, setup guidance links to accounts, import/review
      and monthly planning. An existing account is indicated. No saved budget is
      not displayed as a saved zero budget. Viewers get no edit/setup prompts.
- [ ] Delay/fail the initial summary and layout reads separately: loading stops on
      failure and Retry loading appears, with no false zero/empty/setup claims.
      Retry repeats reads only. Quick navigation remains usable where appropriate.
- [ ] Fail a summary refresh: retained values are clearly stale. Revoke access:
      retained financial values disappear. Change month/scope/household while a
      request is delayed: old context vanishes and late responses are ignored.
- [ ] Test keyboard, screen-reader announcements/labels and actual 200% browser
      zoom. Headings and amounts remain meaningful; cards, profile menu, section
      controls and focus rings are reachable without horizontal page overflow.

## Persistence, errors, and recovery

### Page-load feedback — Annual overview, Annual targets, Monthly budget, Household

Repeat these checks on each of the four pages. Use a disposable Development
household and browser request blocking/offline controls; do not use Production
or real invitation recipients for failure injection.

- [ ] Delay the initial read: Loading is announced; unknown counts/totals are not
      presented as zero, and no unknown-budget creation/replacement is offered.
- [ ] Fail the initial read: Loading stops, "Could not load" appears with Retry
      loading, and the page does not also claim no budgets/targets/members exist.
- [ ] Restore connectivity and Retry: the current selection loads without any
      save, email, draft-creation, allocation, or deletion request being repeated.
- [ ] Load a genuinely empty response: appropriate empty/zero states appear and
      creation is offered only where the successful response permits it.
- [ ] After a successful load, fail Refresh data: retained information is marked
      as potentially out of date; editing/write actions are unavailable; Retry
      restores fresh data. Repeat with a previously empty response.
- [ ] On monthly budgets and annual targets, enter changes before Refresh:
      canceling the discard prompt preserves values; failed saves preserve values
      and navigation protection. Household email/role survive read refreshes.
- [ ] Fail the existing-budget list on annual targets: no "Will create Draft"
      preview or replacement action is available based on the unknown list.
- [ ] Allow an invitation, allocation, or draft deletion to succeed, then fail its
      refresh: acknowledged success is clear; retry issues reads, not another write.
- [ ] Allow leaving/deleting a disposable household to succeed, then fail the
      membership-list refresh: retry the list without repeating the exit operation.
- [ ] Delay an old month/year/scope/household read, change selection, and let the
      newer read finish first: the delayed response does not replace current data.
- [ ] Revoke access while data is displayed: a denied refresh hides the records,
      rather than retaining a stale authorized-looking view.
- [ ] Test status/error announcements and retry buttons with keyboard and screen
      reader. Repeat at narrow width; no broad layout changes are expected.

### Windows encryption-key lifecycle (#150)

Use a disposable installation with fictional data and a NEW ring, never delete,
corrupt, revoke, or broaden permissions on the live Production ring for a test.
Follow [Windows key storage and recovery](production-key-storage.md).

- [ ] Record the launching Windows account; initialization uses that account and
      a new directory outside publish/Git. Cancellation and repeat initialization
      never overwrite existing keys or change financial data.
- [ ] Key directory and dedicated private-key file permit only that identity,
      SYSTEM, and trusted local Administrators. A different ordinary Windows
      account cannot read/write key XML or decrypt it. Web app administrator
      grants do not grant Windows secret access.
- [ ] As a non-elevated Windows user, owned disposable directories/private-file
      fixtures with Modify access but without WRITE_OWNER can be restricted;
      ownership stays unchanged and only the three intended access grants remain.
      For a confirmed pre-certificate folder-permission failure, the documented
      retry preserves the empty incomplete folder and refuses a nonempty target.
- [ ] Sign in, obtain an antiforgery token, confirmation/reset/change-email link,
      and pending email-MFA challenge. Restart/redeploy into another release
      directory with the same ring/configuration; each remains valid until its
      original expiry/security-stamp rules say otherwise.
- [ ] Generate a protected backup, keep its password separately, and restore
      into a NEW isolated directory. The pre-backup probe verifies. Repeat under
      another trusted Windows identity/machine without already installed private
      certificates to prove portable recovery.
- [ ] Failed/canceled backup or restore is not labeled verified; partial new
      artifacts are clearly inspected, not promoted. Existing destinations are
      rejected and the live ring/startup/DB remain unchanged.
- [ ] On a disposable copy: missing/empty ring, deleted key/manifest, wrong
      certificate, corrupt key XML, wrong name, broad ACL, and denied write access
      stop startup/checks without creating substitute keys. No key XML, codes,
      certificate password, or token values are pasted into logs/issues.
- [ ] Ordinary key rotation retains old keys and original cookie/link expiry;
      wrapping-certificate rotation retains old private certificates. Back up
      ALL retained certificates and verify old and new probes after restore.
- [ ] Inherited Production path/certificate settings do not redirect Development
      or Scratch to real keys. Default Testing keys leave no filesystem material.
- [ ] First adoption and pre-#150 code rollback require fresh login/Identity links
      deliberately; user records, budgets, transactions, and MFA recovery hashes
      are preserved. Hosted-provider QA remains #204 before internet exposure.

### General persistence and recovery

- [ ] Saved changes survive browser refresh.
- [ ] Saved changes survive application restart.
- [ ] Switching households and returning does not leak or lose state.
- [ ] A temporary API failure produces a useful error and leaves saved data intact.
- [ ] Retrying a failed action does not create duplicate records.
- [ ] Concurrency conflicts ask the user to reload rather than silently overwriting
      another user's change.
- [ ] Empty states provide a relevant next action.
- [ ] Server logs contain enough context to diagnose failures without exposing
      secrets.

## Browser and responsive regression

At minimum, test the supported desktop browser and one narrow/mobile layout.

- [ ] Desktop layout at approximately 1920×1080.
- [ ] Smaller desktop/laptop layout at approximately 1366×768.
- [ ] Narrow/mobile layout at approximately 390×844.
- [ ] No important controls are clipped or inaccessible at 200% browser zoom.
- [ ] Long category, account, household, and file names wrap or truncate safely.
- [ ] Tables and wide budget/overview sections remain usable without breaking the
      page layout.
- [ ] Confirmation dialogs, calculator popovers, and tutorial overlays remain
      visible within the viewport.

## Exit and sign-off

- [ ] Every required check is marked Pass, Fail, or Not applicable.
- [ ] Every failure has a GitHub issue with reproduction steps and severity.
- [ ] Skipped checks and their reason are recorded.
- [ ] No unexplained browser console, server error, or fatal log entries remain.
- [ ] Database contents remain internally consistent after the test run.
- [ ] Temporary test uploads and sensitive test artifacts have been removed.
- [ ] The tester recorded the branch/commit and final result.
- [ ] The release is approved, rejected, or explicitly accepted with known issues.

## Adding future regression checks

### Planned tutorials: Annual Overview (#263)

- [ ] Start Read the Annual Overview as Owner and Viewer with an empty or populated
  year. Select year/scope, confirm period/currency labels and distinguish annual
  reporting from Annual Targets. No budget is created to fill an empty year.
- [ ] Walk Budgeted/Actual/Remaining/Income/Net cash flow, a missing versus zero
  month, category/subcategory averages, uncategorized and other-currency warnings.
  Do not add overlapping Personal and Household totals.
- [ ] Open the highlighted spending total. The transaction URL keeps the actual
  selected year/scope/currency/household. Next returns to that same report selection,
  not the current year/default scope. The tour cannot edit rows or save presets.
- [ ] Delay/fail/retry the report or transaction read; stale data cannot advance as
  a successful empty result. Change household/role, Exit/Escape, replay, Back and
  both completion destinations. Only tutorial metadata is written.
- [ ] Use keyboard, 320/390px layouts and 200% zoom: spotlight and dock remain
  reachable. Only explicitly named read controls operate; neighboring Save/Delete
  controls and implicit financial form submissions stay unavailable.

### Planned tutorials: Change history (#268)

- [ ] As Owner/Viewer, start with empty and populated permitted history. Explain
  shared versus own personal activity without displaying another member's private
  events. Choose dates/person/action/type; Apply and Reset are reads only.
- [ ] Open available entry details and page matching results without losing
  filters. Events with no details and empty matches are valid. No entry is invented.
- [ ] Delay/fail a request, retry, or change household/filter before it returns.
  Old responses cannot replace current results; failure is not “no activity”.
- [ ] Finish via Continue reviewing and Return to tutorials, replay and Escape.
  The guide explains that reading history does not undo its action. No financial,
  configuration or audit writes occur except tutorial progress metadata.

### Planned tutorials: Export (#269)

- [ ] Choose/read/apply account/date/category/description/currency/inclusion
  filters. Draft filter edits cannot be confused with the active export filters.
  Matching results include all pages, retain signs and separate currencies.
- [ ] The privacy prompt precedes the optional export action. Complete once
  without downloading (zero export requests), then once with a deliberate click
  (one file request). Starting, replaying or advancing never downloads anything.
- [ ] Inspect empty results, shared/private projection, excluded/voided filter
  rules and undone imports. Private account names/notes are not revealed. Use only
  disposable data; the guide does not create example financial records.
- [ ] Delay/fail the export. Pending download blocks Next; failure is visible.
  Retry search reloads records, not the download; any new download is intentional.
  Completion does not falsely claim that the browser saved a file successfully.
- [ ] Keyboard/mobile/zoom can reach filters, optional export, normal
  Next, Exit/Escape and both completion destinations without enabling row edits or
  preset saves. All non-metadata mutations remain absent.

### Planned tutorials: Dashboard customization (#267)

- [ ] As Owner/Viewer, keep the existing layout unchanged; also test an empty
  layout. Open Customize, inspect cards/order/columns, Cancel, finish and replay.
  No financial write or automatic reset/save occurs.
- [ ] Add/remove a card, use keyboard Earlier/Later, change desktop columns and
  explicitly Save. Mobile stacks normally; there is no claim of arbitrary resizing.
- [ ] Delay/fail initial layout reads and lose a save reply. Check saved layout
  reads the result before another Save/Reset; it never repeats the command.
- [ ] Exit/Escape preserves dirty choices; normal leaving/discard guards remain.
  Changed household/role, both completion destinations, keyboard, zoom and narrow
  screen coach/error visibility are checked without modifying other users' layouts.

### Planned tutorials: Recurring expenses (#261)

- [ ] Select an existing expectation, open Edit, inspect scope/placement/dates,
  Cancel unchanged and finish without a write. Replay selects the existing item
  rather than forcing another Add. Viewer can use their own Personal item but
  cannot edit Household items or build a monthly budget.
- [ ] Use disposable data to add an expectation with a real chosen name/amount,
  active expense subcategory and compatible optional account. The guide never
  clicks Add/Save or posts transactions. Detailed/Overall, date range and optional
  expected day are explained without forcing artificial changes.
- [ ] Optionally choose a same-scope month and explicitly Build from recurring
  expenses. All applicable expectations contribute to a new Draft. Existing
  budgets are kept, never replaced/activated. No applicable items, inactive
  categories, mixed placement modes and normal validation errors recover safely.
- [ ] Delay/fail reads, fail the post-save refresh, and lose a create/update reply.
  A confirmed save is not offered as another Add; an unknown result requires a
  list check and deliberate saved-item selection rather than guessing identity.
- [ ] Changed item/scope/period/household/role blocks an unrelated outcome. Back,
  Restart, dirty Exit/Escape, both completion destinations, keyboard/mobile/zoom
  preserve normal guards and keep controls/errors reachable.

### Planned tutorials: Spending-total evidence checklist (#264)

- [ ] Choose an Annual Overview year/scope, compare the household/period/currency,
  and distinguish a missing monthly budget, explicit zero and independent Annual
  Targets. Check overlapping Personal/Household scopes without adding them.
- [ ] Follow its actual spending link. Read applied filters/count/all-page currency
  totals; inspect inclusion, refunds/signs, excluded/voided rows and uncategorized
  spending. Applying another read view is not represented as the same report total.
- [ ] Inspect visible Unfinished/Awaiting review/Completed-undone imports and
  relevant history/details. Empty or privacy-limited evidence is not a diagnosis.
  No upload, approval, correction, reversal, deletion or export occurs.
- [ ] Delay/fail report/transaction/import/history reads and retry them; unavailable
  is never called zero or absent. Pre-existing dirty import corrections must be
  resolved outside the read-only guide, not silently discarded.
- [ ] Return to the original report context, both completion choices, replay,
  changed household/role, Escape and keyboard/mobile/zoom work. The conclusion
  states evidence may be insufficient and never starts a financial correction.

### Planned tutorials: Reusable import profiles (#257)

- [ ] Use an existing profile unchanged, create a needed new one, and edit a
  disposable existing one. Check exact/unique headers, ignored/optional columns,
  single signed amount versus debit/credit, localized text dates/numbers and
  leading-zero text guidance. No forced save or duplicate is required on replay.
- [ ] Viewer can inspect Mapping details and choose an active profile but cannot
  change shared configuration. Only accessible account names appear; a preferred
  private account never grants access or reveals its name to another member.
- [ ] Save explicitly, then select that mapping on the CSV/Excel import page.
  No file/inspection/upload/approval is required to finish. Download a template
  only if requested; Start import tutorial is a separate explicit handoff.
- [ ] Delay/fail reads, fail the post-save refresh and lose a create/update reply.
  Check the saved list and deliberately select the saved mapping after restart;
  no second Create is offered as a recovery shortcut. Save and Cancel remain
  reachable together at 320px and keyboard/zoom.
- [ ] Dirty Exit/Escape preserves edits; normal discard guards remain. Change
  household/role/selected profile, Back, replay and both completion destinations.
  Exiting/replaying while an optional handoff is delayed must not start it later.

### Planned tutorials: Finance setup (#265)

- [ ] Choose Accounts, Categories, and Both separately. Existing setup can be kept
  without a write. Account/category lists distinguish unavailable from empty.
  A selected saved account remains selected when returning from Categories.
- [ ] Add only a needed disposable account with chosen type/currency/scope. Check
  privacy wording before saving; Viewer can create/manage their own Personal
  account but not shared Household accounts. Currency is not converted and
  transaction budget inclusion does not change automatically with account scope.
- [ ] Keep or explicitly add a needed shared category/subcategory. Explain types,
  parent organization and Rename everywhere's displayed-label effect without
  changing amounts, forcing reordering or restructuring historical records.
  Viewer has no shared configuration controls; empty setup is described honestly.
- [ ] Fail/delay reads and post-save refresh, lose create/update/reorder replies,
  check the saved list before any retry, and resolve unsaved drafts explicitly.
  A pre-write list is not accepted as confirmation; no automatic duplicate is made.
- [ ] Exercise Back, replay, changed household/role/account, dirty Exit/Escape,
  ordinary discard cancellation and both completion destinations. At 320/390px,
  keyboard and zoom, all long-form controls can be reached above the coach without
  forced clicks or silent discard. No importing/budgeting starts automatically.

### Planned tutorials: Household invitations (#266)

- [ ] Inspect existing members and Pending/Expired/Revoked/Accepted invitations
  before choosing New. Replay can retain a member/invitation without sending.
  Viewer can review access with no inaccessible management requirement.
- [ ] Owner can choose Admin/Editor/Viewer; Admin only Editor/Viewer. Explain
  shared access versus private accounts/notes/files, own Personal-account actions,
  and household Admin versus application administration. No role is changed by
  tutorial navigation and existing owner/lifecycle safeguards remain.
- [ ] Use a disposable fake recipient and recorded delivery only. Check email/
  role, explicitly Send once, wait for a saved list and inspect Pending status.
  No Next/Back/Exit/Replay sends, resends, revokes or accepts an invitation.
- [ ] Test email-delivery failure, known save plus failed refresh, lost response,
  duplicate/member conflict and read failures. Saved/delivered/accepted stay
  distinct. Post-error list check precedes explicit recovery selection; an old
  pre-send list is not confirmation. A deliberate Resend is a separate message.
- [ ] Finish honestly with Pending, undelivered, expired, revoked or accepted
  status without waiting for another person. Check changed household/role/record,
  dirty Exit/Escape, both completion destinations, keyboard/mobile/zoom and error
  reachability. No tokens/recipient addresses/message content enter progress.

When a feature is added or a defect is fixed:

1. Add at least one successful-path check to the relevant section.
2. Add the permission/privacy check when household or personal data is involved.
3. Add a failure or boundary check when validation is involved.
4. Add a persistence check when data is written.
5. Add the exact former failure as a permanent regression check for a defect.
6. Add or update automated tests where the behavior can be verified reliably in
   code.

### Reusable interface QA for new or changed pages

Apply this gate to every new or materially changed page, including Household
settings (#138) and Account settings (#156). Record browser/assistive technology,
viewport/zoom, role/scope, result, and a defect link for failures.

- [ ] The registry label/browser title and main h1 make the page's purpose clear.
      There is one visible main landmark; Skip reaches it and Tab then continues
      into meaningful content.
- [ ] Current-page state is exposed in sidebar/section navigation; accepted page
      transitions focus/announce predictably, but local filters/saves do not steal
      focus. Loading, failure, successful empty, and stale states are distinct.
- [ ] Inputs have associated labels; icon-only controls have names. Keyboard and
      screen-reader users can identify values, instructions, errors, and actions.
- [ ] Focus remains visible at 200% zoom/narrow width. No essential action is
      clipped or trapped; temporary interfaces have reachable dismissal and
      deliberate focus return.
- [ ] Dirty edits, cancellation, household switching, and Household/Personal
      permissions preserve the right context and do not expose another user's data.
- [ ] Test successful use, rejected/failed writes, retry, refresh, and at least one
      keyboard/screen-reader path; add permanent automated/manual regression cases.

Use this template for a new manual case:

```text
- [ ] [Workflow] Starting from [precondition], when [action] is performed,
      [expected result] occurs and remains correct after [refresh/restart if relevant].
```
# Transaction search/correction tutorial (#259)

- [ ] Start with a filtered search; check all-page count, signed refunds and
  separately labelled currencies. Pending filter edits must be applied first.
- [ ] Choose the exact row, inspect parent/subcategory, keep correct data
  unchanged, or deliberately Save one correction. Budget inclusion saves
  separately. Other rows' pending inclusion choices must not be discarded.
- [ ] Try read-only shared projections, Viewer-owned permitted records, empty
  results and another result page. Private fields/other members' accounts stay
  protected. No sample transaction or forced edit is needed to finish.
- [ ] Verify confirmed Save + failed refresh, record falling outside filters,
  uncertain reply + cancelled/failed/successful saved-state check. Never repeat
  the write automatically; reload is not proof the original request succeeded.
- [ ] Change household/role/selected ID/query and use Back/restart. No silent
  retarget. Exit/Escape keeps drafts and normal navigation warnings. Continue
  stays at original filtered results; Return to tutorials opens the library.
- [ ] Test desktop, narrow phone, keyboard, actual 200% zoom and screen reader;
  page controls, recovery, Save/Cancel and coach remain reachable while scrolling.

# Category and import-recovery guides (#258/#255)

- [ ] Categorization: take both posted and staged paths, choose parent/child,
  keep correct rows unchanged or explicitly save. Staged saves return changed
  approved rows to Pending. Never auto-approve, create transactions or save rules.
- [ ] Inspect an existing active rule before considering New. Verify method,
  text, restriction and priority. Save only deliberately. Rule creation alone
  must not recategorize posted transactions. Cancel and confirm Reapply; compare
  current Fill/Reapply counts, zero matches, and replacement warnings.
- [ ] Check Viewer/read-only paths, private imports, stale reads, lost create
  replies, selection/household/role changes, Back to the known saved rule, and
  normal dirty-row/rule navigation protection. No duplicate create on replay.
- [ ] Recovery: distinguish staged correction from permanent staged discard.
  Cancel discard, keep unchanged, then on disposable data explicitly discard.
  Confirm status/list evidence; absence alone must not be called success.
- [ ] Completed imports: explicitly open read-only Undo preview. Try eligible,
  edited/referenced/voided/missing/blocked rows and post-preview changes. Whole-
  batch blockers must remain enforced; no deletion fallback or partial Undo.
- [ ] Confirm a disposable eligible Undo, inspect retained history and relevant
  totals; test lost reply and failed preview/reload without another command.
  Replay an already-undone batch; never run Undo automatically. Optional corrected
  upload starts a NEW staged import with normal warnings/review/approval.
- [ ] For both guides test phone/desktop, scroll, keyboard, actual 200% zoom,
  screen reader, Exit/Escape/focus return, Continue and Return to tutorials.

# Import problems guide (#256)

- [ ] Choose upload/layout, existing staged rows, or No current problem. Do not
  manufacture an invalid file. CSV and Excel preview/worksheet selection, header
  profiles, signed/four-decimal values and date/number culture remain normal.
- [ ] Try wrong/blank worksheet, unsupported file type/layout, invalid row amount/
  date and missing fields. Row validation is visible and inspectable as the task;
  request errors still pause the coach. Save only intended corrections and check
  source row/worksheet context. Invalid rows cannot be called resolved.
- [ ] Get a known repeated-file 409 rejection. Allowance must stay unchecked
  until deliberately chosen. A possible row duplicate is a separate decision;
  compare available Transactions evidence, Exclude an existing duplicate, or
  intentionally Approve/acknowledge a legitimate same-value transaction. No
  tutorial action checks allowance, acknowledges, approves all or completes.
- [ ] Lose upload and profile-create replies. Repeated writes stay locked while
  saved imports/profiles are inspected; no filename-based success inference or
  automatic replay. Check both coach and actual Review this import link handoffs.
- [ ] Test changed file/account/scope/role, failed reads, Viewer-owned Personal
  imports and inaccessible private imports, Back/restart/Exit/Escape/dirty guards.
  Check phone/desktop, scroll, keyboard, actual zoom and screen reader.

# Budget state and annual-target guides (#262/#260)

- [ ] Lifecycle: independently try Copy, Reopen and Return to Draft with disposable
  plans. Check selected month/scope/status, a different copy source, an existing
  destination, already editable/Draft plans and Keep unchanged. No forced reset,
  duplicate copy, delete or status change is needed to finish.
- [ ] For the original returned Draft only, optionally choose a saved annual plan
  containing that month in the same scope. Select only that month and explicitly
  enable replacement. Cancel, then deliberately confirm; compare saved planned
  amounts and unchanged transactions/annual targets. Active/Closed stay protected.
  Back/replay must never reallocate automatically; old replaced values are not
  promised recoverable. Exit is not Undo.
- [ ] Annual path: use the alternate launch on Build your first budget. Check
  fiscal year/start month including a year-crossing fiscal plan, Personal/Household
  scope, Overall/Detailed confirmation, blank targets and explicit zero. Save
  intended targets only; already correct saved plans need no practice edit.
- [ ] Keep Draft replacement off. Inspect individual allocation impacts, create
  only chosen missing Drafts, or keep existing months. Cancel the normal creation
  confirmation. Finish with annual targets alone if no monthly plan is needed.
- [ ] Open a month using both the actual page link and coach. Verify cancellation
  of dirty navigation leaves the same step. Check the actual selected month,
  scope, currency, independent plan amounts and transaction actuals. Save intended
  adjustments, keep Draft or optionally activate; inspect Closed without reopening.
  Annual saves, allocation and activation must not create ledger transactions.
- [ ] Test failed reads, lost Copy/allocation/save replies and explicit saved-state
  inspection. No repeated write or stale state may certify success. Change
  household/role/context, use Back/restart, and inspect Viewer/private boundaries.
- [ ] Check Continue budgeting/annual targets and Return to tutorials, Exit/Escape,
  focus return, phone/desktop scrolling, keyboard, actual 200% zoom and screen
  reader. Each chapter starts at the top of its coach; primary endings remain
  reachable without clipping. Retest the original import and Quick monthly guides.

# Additional MFA: authenticator apps, passkeys and trusted browsers (#136/#194)

Use disposable Development accounts and test mail delivery. Apply the passkey-only
migration to Development first; never test lockouts/recovery using real account
secrets. These human/device cases remain unchecked until actually performed.

- [ ] Confirm an existing email-only enrollment still signs in and changes settings
  as before, and unenrolled accounts stay unenrolled. Open the methods panel on
  demand; failed reads are not an empty method list and block its writes.
- [ ] Set up an authenticator with QR and manual entry on actual phone apps. Showing
  or scanning the key must not enroll it; explicitly confirm the current code.
  Try wrong/expired/reused codes and ten-minute expiry. Wait for the next code
  after enrollment. Observe the once-only recovery codes and navigation warning.
- [ ] Add another method with current password and fresh purpose-bound verification.
  Prefer/switch Email, Authenticator and Passkey without automatic resends or reset
  attempt budgets. Try recovery-code fallback, old/reused codes and lost key-ring
  decryption. No weaker method may be silently restored or automatically enabled.
- [ ] Remove one of several factors, cancel removal, and attempt final-factor
  removal. Only explicit whole-MFA disable can remove the last factor, and it must
  preserve the last-eligible-installation-owner rule. Replace recovery codes and
  change password/email using each applicable method; stale proofs must fail.
- [ ] Enroll and name a real Windows Hello/phone passkey and a supported security
  key with user verification. Test browser cancellation/timeout, unsupported
  browser, maximum ten keys, rename/removal, session-bound enrollment and replay.
  Login remains password first, then the selected passkey, not passwordless.
- [ ] Verify the intended HTTPS origin/RP on the eventual host. Credentials from
  localhost/another domain must not authenticate there. Wrong origin, wrong
  account, wrong ceremony, old assertion, missing device verification, stale stamp
  and cloned/reused nonzero signature counters must fail closed.
- [ ] Explicitly trust a private browser at successful MFA login; leave unchecked
  by default. On the next login it still requires password but may skip the factor.
  A different browser is not trusted. Verify 30-day expiry, individual/all revoke,
  eviction after ten live trust records, stamp/password/security changes and
  immediate rejection of revoked trusted sessions. Fresh-MFA sessions are separate.
- [ ] A trusted session cannot change factors, replace codes, change password/email
  or execute privileged administration without fresh action-bound proof. An operator
  email recovery request must reject an account without an enrolled email method;
  it never removes an authenticator/passkey or bypasses lost-factor recovery policy.
- [ ] Simulate a lost success reply for enrollment, removal, preference, trust and
  recovery-code replacement. No automatic repeat. Explicitly read saved state or
  sign in again after stamp invalidation, then inspect actual methods. Once-only
  codes cannot be retrieved. Leaving/changing identity clears UI secrets and late
  responses cannot publish into another account; dirty navigation stays protected.
- [ ] Security notifications go only to the affected account and delivery failure
  does not undo an authorized change. Private history is bounded to 50/90 days,
  contains controlled actions/timestamps, and is absent from household activity.
  Inspect logs/browser storage for absence of keys, codes, passwords/assertions.
- [ ] Check desktop, 390/320px phones, keyboard, actual 200% zoom and screen reader.
  Test native credential UI, paste/autofill single-flight login, explicit settings
  submission, expired-session restart, error focus and recovery/code display.
- [ ] On an isolated SQL Server copy, race the same OTP/recovery/passkey proof
  across processes and race method removal, disable/owner changes and trust revoke.
  Consumption must be at most once, attempt counts must not reset, the last factor/
  eligible owner must remain protected, and no database lock spans email delivery.
# Additional MFA: application-administrator support

Use disposable Development accounts and intercepted/file email. Do not disable
your sole real installation owner's MFA, revoke real users' sessions, or send real
recovery messages for this test. The additional-MFA migration must already be
applied to the disposable test database.

- [ ] As a support administrator and as an installation owner signed in with MFA,
  open Application administration → MFA support. Confirm installation-wide counts
  against more than 20 synthetic users; list paging/filtering must not cap counts.
- [ ] Open an account link outside the current list page. Compare email-only,
  authenticator-only, mixed-method and MFA-off accounts. Preferred method, passkey
  count, current trusted-browser count and recovery availability match Account
  settings. No secrets, QR keys, credential/device names or private personal
  security events appear. Refresh after expiry or a method/security-stamp change.
- [ ] Email recovery is offered only for a verified non-admin account with enrolled
  email MFA. A support link only selects the action; nothing is emailed or changed
  until password, fresh MFA, reason and explicit confirmation are completed. Other
  factors remain enrolled after recipient recovery. Admin accounts are protected.
- [ ] On Account support and Administrators, select each enrolled operator method.
  Switching clears old proof; authenticator/passkey does not send email. Completing
  a device prompt never executes the action automatically. Try cancel, timeout,
  expired challenge, wrong code, recovery code, action/version change and replay.
- [ ] Revoke a disposable account's sessions: its trusted-browser count becomes
  zero and old trusted sessions stop working; methods remain enrolled. Verify the
  private administrative audit and notification outcome, not household activity.
- [ ] Test failed reads, failed refresh, lost write response and access revocation.
  Unavailable data is not displayed as MFA off; stale details have no action links.
  Rapid account/filter/page switches cannot publish another account's late result.
  A lost write offers recorded-result lookup and never automatically retries.
- [ ] Ordinary/household-admin, anonymous and password-only operator sessions cannot
  access either MFA admin endpoint or page data. Removing an operator grant hides
  retained data on the next denied read. Test same-browser account changes.
- [ ] At 320/390 px, 200% zoom, keyboard-only and screen-reader use, verify labels,
  loading/errors, focus, method selection, confirmation and navigation without
  clipped text, horizontal page overflow or hidden actions. Use a real disposable
  authenticator/passkey in addition to the automated virtual-device coverage.

## Optional local AI column mapping (#21)

Use disposable data only; never send a real bank file to this test.
See [local AI mapping](local-ai-column-mapping.md)
for endpoint/configuration details. Apply the AI-switch migration described below.

- [ ] With AI saved off (or `Ai:Enabled=false` before any saved choice), verify ordinary CSV/Excel inspection, saved profiles,
  manual mapping and staging without Ollama running. AI requests return a clear
  disabled response; no provider/model connection occurs.
- [ ] With explicitly enabled local AI, send synthetic headers to the mapping API
  for a permitted account. Verify typed mapping, always-required confirmation,
  no saved profile/import/transaction, no financial audit write and no-store headers.
- [ ] Test household Viewer own personal account versus household/other personal
  accounts, outsider/anonymous/unconfirmed users, archived account and permissions
  revoked while inference is running. Status is application-admin/MFA only.
- [ ] Test missing and ambiguous columns, combined amount versus split debit/credit,
  balance columns, duplicate/oversize headers and header-embedded instructions.
  A complete or well-formed mapping is never treated as authorization to save.
- [ ] Stop Ollama, select a missing configured model, cancel an inference and exceed
  rate/concurrency bounds. Error/timeout must leave normal inspection and staging
  available, without an automatic retry or cloud fallback.
- [ ] Verify no raw headers, prompts, model responses, sample rows or secrets appear
  in application logs. Confirm the local-only service configuration before using
  any real data.
- [ ] On new-structure CSV and Excel files, confirm mapping is offered normally.
  No AI request happens during account/file selection, inspection, sheet selection,
  existing-profile use or a standard upload. Click Suggest mapping with AI once;
  network payload contains account ID and column names, never row values/file bytes.
- [ ] Edit an incomplete suggestion (including ambiguous dates), switch combined
  versus debit/credit amounts and try balance/duplicate columns. Only valid choices
  can be copied. Source preview uses original row numbers and is clearly raw, not
  parsed. Check localized date/number formats and refunds after ordinary staging.
- [ ] Change manual fields while inference runs. The reply never overwrites them.
  Use these mappings changes only five core fields; profile name, categories,
  default account, amount signs and date/decimal formats remain intact. No profile,
  import or official transaction exists until its ordinary explicit action.
- [ ] Cancel pending AI, discard a finished proposal, navigate away, change file,
  account, worksheet, household and signed-in user. Late results cannot appear in
  the new context. Manual fields and unsaved-change protection still work. After
  a failed/cancelled suggestion, save a manually mapped disposable import normally.
- [ ] With AI off/Ollama stopped, model missing, timeout and request limits reached,
  verify short local feedback, no background retry/cloud fallback, and no disabled
  manual controls. Existing Viewer/profile-save restrictions remain unchanged.
- [ ] Open Application administration → Local AI with and without application-admin
  MFA access. Off means installation was not checked, not model missing. Refresh
  while unavailable; stale status is labelled. A denied read removes old status;
  changing user cannot reveal the prior user's late result.
- [ ] At 320/390 px and 200% zoom, use keyboard/screen reader for Suggest, Cancel,
  warning expansion, editing and acceptance. Preview scrolls within its region,
  columns do not bleed, focus returns to manual Date on acceptance, and all actions
  remain reachable. Complete this human check and run the new/full frontend tests
  outside the sandbox before merge; automated UI execution is not yet verified.

### Installation AI on/off control

Apply `20261017203000_AddLocalAiSwitch` only to a backed-up disposable database for
verification. The nullable initial setting preserves `Ai:Enabled` until first saved.

- [ ] As support administrator and installation owner signed in with MFA, open
  Application administration → Local AI. Turn on, then off using password, fresh
  MFA, a non-sensitive reason and explicit confirmation. Preparing or entering a
  code alone never changes the setting. Try email, authenticator and passkey proof.
- [ ] Restart the backend and read from a second backend process sharing the test
  database. The saved choice persists without a settings cache. Normal mapping and
  imports remain usable when off. No official transactions, household activity,
  user/security-stamp changes or notification emails result from the switch.
- [ ] Check private audit actor/action/reason/outcome/operation ID. Replay a completed
  operation after a later opposite change: it returns its recorded result without
  applying the old choice again. Lost-response UI blocks new writes and offers
  recorded-result lookup. Never use real email during development verification.
- [ ] Verify anonymous, ordinary/household administrators and password-only operator
  sessions cannot read settings or prepare/complete changes. Test missing CSRF,
  wrong password/proof, expired or changed method, action/reason/version tampering,
  revoked administrator grant and a request targeting another user's ID.
- [ ] Two admins load the same version. After one saves, the other's old operation
  fails with a conflict and cannot overwrite the new choice. Refresh, cancel the
  stale form and explicitly start again. No mutation automatically retries.
- [ ] Stop Ollama while AI is on. Model status fails independently; Turn AI off
  remains usable. Confirm off even with an invalid model setting. Invalid settings
  prevent enabling with clear guidance, not leaked provider details.
- [ ] Set `Ai:ForceDisabled=true` on test hosts and restart: even a saved on choice
  is effectively off. UI cannot override this block but can save off. After the
  first saved choice, changing `Ai:Enabled` is only a default and does not replace it.
- [ ] Disable during a slow suggestion, then also try off→on before it completes.
  Old replies are discarded in both cases; new requests while off never reach the
  provider. Ollama itself may still finish already-running computation.
- [ ] Keyboard/mobile/zoom: controls, reasons, MFA, confirmation and errors fit;
  cancelling clears credentials, changing user drops late results, and accidental
  navigation is guarded. Do not call this merge-ready until affected/full backend
  and frontend tests, migration/model checks and this human QA have been run.

### Transactions: separate AI search and regular signed-amount filters

Use disposable transactions and a locally installed model. See
[AI transaction search](local-ai-transaction-search.md). Apply the admin-switch
migration to the disposable database first. No additional search migration exists.

- [ ] Regular search remains fully usable with AI off/Ollama stopped. Set signed
  min/max limits with ≥/> and ≤/<. Compare `50`, `50.0001`, negative refunds and equal
  inclusive bounds. Reject empty/reversed ranges, too much precision and strict
  limits without amounts. No rounding or currency conversion is introduced.
- [ ] Seed more than 100 matches and another member's private transaction. Reconcile
  page counts, exact per-currency totals, export and saved filters across inclusive/
  strict boundaries. Mixed currencies remain separate, private rows stay invisible,
  and amount changes break an annual-report reconciliation until original filters
  are restored. Test URL paste, reload, Back/Forward and page changes.
- [ ] Select CAD in regular controls. Ask “Groceries over $50 last month.” No request
  occurs while typing. Preview resolves to the previous calendar month in household
  time, correct category and strict `> 50`, without an extra Groceries-description
  condition. Results do not change until Use these filters is clicked.
- [ ] Accept: regular date/category/description/amount controls and URL update, page
  resets to one, and the same list/totals/export show matching records. Account,
  budget inclusion, currency and Spending only remain unchanged. Edit/reset those
  regular filters afterward; no hidden second search is active. The AI prompt itself
  is not saved, but ordinary description filters can appear in URL/history/presets.
- [ ] Test “exactly -50.0001 on October 1, 2026,” ambiguous categories, unclear dates,
  a missing currency for amount searches, OR/fiscal/grouping requests and requests
  to edit/delete/share records. Unsupported or ambiguous requests must not silently
  become broader searches. AI can be wrong; confirm the displayed proposal.
- [ ] Ask “over $1,000 last month” and compare the preview with regular `> 1000`.
  It must never become `> 1`. Try signed/four-decimal grouped amounts, “over 50 and
  more than 100,” and inclusive/strict duplicate endpoints. Malformed `1,50`, `1k`,
  `1 000`, excessive precision, negated comparisons and contradictory ranges give
  nearby guidance, without a model call or a partial search.
- [ ] Ask `description contains "over 50 last month"`, then add `and over 1000
  this month` outside the quotes. Quoted text stays a description, while outside
  filters remain checked. Unclosed quotes give a short correction message.
- [ ] Use duplicate subcategory names under different parents: the preview shows
  the full path. Check its retained account name, budget inclusion, currency and
  transaction type. Asking for Income with Spending only selected explains the
  conflict and blocks acceptance until the regular control is changed and a new
  preview is requested. Unmentioned date/category/description/amount filters clear
  on acceptance; retained restrictions never change implicitly.
- [ ] In admin → Local AI, expand What AI can access. The explanation includes
  typed search text, category metadata, currency and reference date, distinguishes
  those from existing transaction rows, and says the local model is on the app
  server. Do not enter secrets into the request or use real financial data for QA.
- [ ] Cancel or discard; decline the unsaved-edit navigation warning on acceptance.
  Both the edit and preview remain. Change manual filters, household, role, signed-in
  user or route during inference. Old results cannot appear/apply in the new context.
- [ ] Disable AI during a slow request (also off→on), revoke view permission or change
  categories. Late proposals are discarded. Try timeout, busy, rate limits, malformed
  replies and stopped model. Short feedback stays beside the AI bar; regular inputs
  remain usable. No automatic retry or financial write is performed.
- [ ] Network/model payload contains only request/category metadata/date/currency,
  never transactions, account details or private notes. Test 320/390 px, keyboard,
  screen reader and 200% zoom: all amount operators, preview details and buttons are
  reachable without bleeding columns or page-wide overflow. Retest transactions
  tutorials and unsaved corrections. Human acceptance remains unchecked.

### MFA proof routing and audit-boundary regression (PR #290)

Use disposable accounts, fake email and test authenticator/passkey credentials.
Do not disable CI/security checks or enter real recovery secrets into logs/issues.

- [ ] On an authenticator challenge, submit its valid current TOTP with recovery
  mode selected: no sign-in occurs. Submit invalid recovery text: still no sign-in.
  Switch back to the enrolled factor and intentionally submit the valid TOTP; it
  succeeds, demonstrating no fallback and no accidental TOTP consumption.
- [ ] Submit a real disposable recovery code in normal-factor mode: it fails and
  does not consume that code. Explicitly select recovery and submit it: success.
  Starting another challenge and replaying the consumed recovery code fails.
- [ ] Verify email and real WebAuthn flows, wrong origins/accounts, missing user
  verification, cross-purpose/context proofs, expired/replaced challenges, and
  account-wide attempt limits still behave as documented. Recovery cannot enable
  MFA without the enrollment proof or bypass privileged-action requirements.
- [ ] Submit an unknown or CRLF-injected method/action using a disposable API test.
  It is rejected without echoing the injected label, changing settings, creating a
  forged audit event or consuming the intended valid proof. The normal action
  subsequently records its expected canonical security-history label.
- [ ] Reject a password-change MFA proof and inspect test service logs/token values:
  no old/new password, submitted proof, authenticator secret/manual key or arbitrary
  request label appears. Failure logs retain only the user ID; successful private
  history remains useful. Never copy production secrets to perform this check.
- [ ] Restore the client from the lockfile and run the unchanged high-severity audit,
  client tests/build and Node 22/24 CI. Confirm that CodeQL and dependency/security
  checks pass without suppression, dismissal or reduced audit coverage. Automated
  evidence does not mark the browser/MFA acceptance items above as passed.
