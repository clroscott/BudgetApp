# Optional email multi-factor authentication (MFA) (#135)

## Test it in Development

The original email feature uses existing Identity user/token tables. The
additional-methods update adds `20261017165727_AddMfaPasskeyCredentials` for native
Identity passkey storage. Apply it to Development before running the updated app;
no migration was applied by this work. Existing accounts stay unenrolled unless
they already enabled email MFA. Restart the app after building.

1. Sign in with an account whose current email address is confirmed.
2. Open **Account settings → Multi-factor authentication (MFA) → Set up MFA**.
3. Enter the current password and request a code. This does not enable verification yet.
4. Enter or paste the six-digit code from the existing configured email delivery
   system into the six-box field and select **Enable MFA**. Leading zeros are kept.
5. Save the ten recovery codes offline before acknowledging the once-only display.
6. Sign out and sign in again. The password step must stay on the verification
   screen; the account/settings/household APIs remain unauthorized until an email
   or recovery code succeeds. Reloading this screen resumes the pending session
   without automatically resending or requesting the password again.
7. Try one recovery code. It works once and does not disable verification.
8. In Account settings, try replacing codes or disabling verification. These
   actions require the password and fresh proof for that specific action.
9. Once disabled, password-only sign-in returns and the dashboard reminder appears.

Use a disposable test account and the Development database. Do not intentionally
exhaust real-account recovery codes or simulate failures on production email.

## Behavior and boundaries

- Optional per account; separate from required email-ownership confirmation.
- Email is one optional enrolled method. Authenticator apps and passkeys can be
  enrolled and chosen separately. Recovery codes are a fallback, not an automatic
  security reset. See [additional MFA](additional-mfa-plan.md).
- Six-digit cryptographically random email codes expire after five minutes;
  challenges expire after ten minutes, including after resend. Resending replaces
  the old code and requires a one-minute cooldown across verification emails for
  the account. This can also apply immediately after enrollment/security changes.
- The six boxes share one accessible input: type, paste a full code, select/replace
  digits, or use ordinary keyboard editing/autofill. Spaces/hyphens in pasted codes
  are ignored, but longer or nonnumeric codes are not silently truncated. Recovery
  codes retain their separate, full-length text field and unchanged entropy.
- On the login screen only, completing a six-digit email code automatically runs
  the same server verification as **Verify and sign in**. Partial/invalid or locally
  expired codes do not trigger an automatic request. In-flight requests cannot be
  duplicated; renders/countdown updates never submit. Failed requests clear the
  field and return focus; re-entering the last automatically attempted code does
  not retry it automatically, but the button/Enter remain available for explicit
  retry. A different code or a successful explicit resend allows a new automatic
  attempt. The last attempted value exists only in the mounted challenge's memory
  and clears on success/exit. Recovery codes and security settings remain manual.
- **Resend code** is the single resend action. In settings, an expired or unavailable
  challenge can be replaced on explicit retry using the current password; no save
  happens automatically. An expired login session requires password sign-in again.
  Existing eight-digit challenges issued before this update must be resent (or
  allowed to expire); no database migration or re-enrollment is required.
- Five failed code attempts in a fifteen-minute account-wide window cause a
  fifteen-minute login lockout. Starting another password step or resending does
  not reset that attempt budget. Request endpoints also have the existing IP
  authentication rate limiter. Password lockout still applies.
- Delivery failures never enable verification or complete sign-in. The pending
  challenge provides explicit resend/recovery; an undelivered email code cannot
  authenticate even if exposed by a failing test transport.
- Recovery codes contain 128 bits of random entropy, are stored only as hashes,
  and are consumed atomically. Plain codes are returned only on successful
  enrollment/replacement. They are not stored in browser persistence or retrievable
  from settings. A lost success response may require fresh proof to replace codes.
- Password changes and requesting replacement email require purpose-bound fresh
  proof when verification is on. Current email stays in use until its replacement
  is confirmed. Email replacement preserves verification and redirects future
  codes to the newly confirmed address. Password reset does not disable verification
  or create an authenticated session.
- Enrollment, disabling, and code replacement rotate the Identity security stamp,
  invalidate older pending challenges and other application sessions, and attempt
  a private security-notification email. Notification delivery failure is logged
  safely and does not roll back a successfully authorized security change.
- Security settings never enter shared household activity or mutate financial data.

## Storage/session details

`AspNetUsers.TwoFactorEnabled` records enrollment. `AspNetUserTokens`, under the
`BudgetApp.LoginVerification` provider, holds separate purpose-bound challenges,
saved recovery-code hashes, and durable counters. SQL Server user-row locks plus
serializable transactions coordinate writes/consumption across application processes.
No in-memory-only rate/consumption state is used.

Email codes are protected with the application's ASP.NET Data Protection key ring
(not stored as plaintext or as easily brute-forced numeric-code hashes). Challenge
state is bound to user, purpose, normalized current email, security stamp, and expiry.
Keep the existing production Data Protection key-storage/recovery plan; this feature
does not implement that separate hosting/security issue. Recovery hashes do not
depend on decrypting an email code.

The secure, HttpOnly, host-only, SameSite Strict verification cookie uses a distinct
Identity scheme. It contains only temporary challenge context and cannot authorize
normal app APIs. Completed sessions carry proof of successful verification; Identity
principal refresh preserves proof from the validated cookie, never from an account
flag. Old password-only sessions cannot acquire that proof by refreshing.

## Deferred work

Phone/SMS, application-admin method policies, mandatory verification, passwordless
passkey sign-in and a general notification centre remain deferred. Authenticator
apps, multiple methods, second-factor passkeys and trusted browsers are implemented
in the additional-methods update. Losing every enrolled factor and every recovery
code has no self-service bypass. Household Owner/Admin roles cannot reset another
person's account verification.

The limited #130 operator-assisted **email** recovery path is described in
`docs/application-administration.md`. It still requires the registered mailbox and
current password, keeps MFA on, and does not implement lost-email/no-code recovery.

## Verification

Automated integration coverage uses isolated SQLite and recording/failing email
transports, not the user's database or Gmail. UI tests cover pending-session resume,
failure/retry, recovery, once-only display, navigation guards, and sensitive forms.
See the permanent manual checklist for real SMTP, SQL Server concurrent requests,
narrow layout, keyboard, and screen-reader sign-off before deployment.

Design references: [OWASP MFA guidance](https://cheatsheetseries.owasp.org/cheatsheets/Multifactor_Authentication_Cheat_Sheet.html)
and [ASP.NET Core Identity MFA](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/mfa?view=aspnetcore-10.0).
Email verification is a pragmatic additional login check, not phishing-resistant
authentication or a claim of standards-level MFA assurance.
