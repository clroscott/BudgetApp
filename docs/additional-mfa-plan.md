# Additional MFA — `more-mfa`

Approved scope: authenticator apps, multiple enrolled methods and a preferred
method, passkeys/security keys, revocable trusted browsers, and protected method
management/recovery/private security records. No SMS, mandatory-MFA policy or
lost-email/no-recovery-code bypass. No production migration or deployment here.

## Delivery order and security contract

1. Generalize the existing durable, purpose-bound challenges without weakening
   email delivery checks, account-wide attempt limits, atomic recovery consumption,
   stamp revocation, or application-owner protections. Existing email enrollments
   stay enrolled; accounts are never enrolled automatically.
2. Authenticator setup shows a local QR/manual secret once, verifies a real code
   before enrollment, encrypts the stored secret, and rejects reused time steps.
   Adding/removing/preferencing methods requires password and fresh proof of an
   already enrolled factor when MFA is on. Recovery codes work across methods.
3. Passkeys use .NET 10's WebAuthn verifier, required user verification, bounded
   enrollment, exact origin/RP checks, and server-owned expiring single-use state.
   Initial scope is a second factor after the existing password step, not an
   unreviewed passwordless account/recovery redesign. Display names are editable;
   secrets/credentials never enter household audit or logs. A final public domain
   needs explicit RP/origin configuration; laptop credentials do not migrate domains.
4. Trusted browsers are explicitly opted into after successful MFA, expire after
   30 days, and can be individually/all revoked. Use random secure HttpOnly cookies
   with only hashes stored server-side and stamp binding. They skip only the login
   second step, never password or fresh security/admin authorization. No fingerprinting.
5. Removing the final factor uses explicit whole-MFA disable with the existing
   eligible-owner safeguard. Security changes revoke old sessions/trust, notify
   privately, and record safe event metadata. Recovery never silently removes a
   stronger factor. No automatic retry of uncertain security writes.

## Verification

Use disposable accounts, a controllable clock, recording/failing email transports,
and virtual WebAuthn authenticators. Cover invalid/replayed/concurrent/wrong-purpose
proofs, late responses, lockout, CSRF, cookie properties, last-method/owner rules,
trust expiry/revocation, existing email flows and private-event boundaries. Iterate
with affected tests, then full backend/frontend tests, lint/build and desktop/phone
browser checks. Human device/assistive-technology QA remains a separate sign-off.

References: [OWASP MFA](https://cheatsheetseries.owasp.org/cheatsheets/Multifactor_Authentication_Cheat_Sheet.html),
[ASP.NET Core passkeys](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/passkeys/?view=aspnetcore-10.0).

## Using it

Open **Settings → Account settings → Multi-factor authentication → Manage sign-in
methods and trusted browsers**. Email enrollment and recovery-code replacement
remain on the main MFA card. The additional panel loads on demand, not on every
visit to Account settings.

- **Authenticator:** choose Set up authenticator app, enter the current password
  and (if MFA is already on) fresh proof. Show setup key, scan the locally rendered
  QR or enter its manual key, then explicitly confirm a current six-digit code.
  Setup expires in ten minutes. Merely showing/scanning a key does not enroll it.
  Initial enrollment displays ten recovery codes once. The enrollment code cannot
  be reused immediately at login; wait for the next app code.
- **Methods:** choose a preferred method or a different enrolled method on the
  pending login screen. Email switching sends only on explicit choice and keeps
  the existing cooldown/attempt budget. Removing a final method is blocked in UI
  and server; whole-MFA disable remains separate, removes all enrolled factors,
  and preserves the last-eligible-application-owner safeguard.
- **Passkeys:** enable an initial MFA method and save its recovery codes first.
  Add a passkey with fresh proof, choose a display name, then approve the native
  device dialog. Up to ten passkeys can be named, renamed and individually removed.
  Windows Hello/Face ID/security-key PINs and private keys stay with the device.
  Browser cancellation adds nothing. A browser lacking WebAuthn JSON conversion
  uses another method; no insecure emulation/fallback is attempted.
- **Trusted browsers:** opt in before completing the login factor. Trust expires
  after 30 days and never skips the password. Revoke one/all in the panel. Revoking
  invalidates sessions that used that trust, not separate fresh-MFA sessions. It
  is not a general list of all signed-in devices. Security-stamp changes invalidate
  all trust. A stolen trusted cookie is a bearer credential: avoid shared devices.
- **Unknown results:** no security write retries automatically. Check saved MFA
  settings (or sign in again after stamp invalidation), inspect the actual methods,
  and only then choose another action. Reload cannot prove the earlier command's
  outcome. Lost once-only recovery codes cannot be retrieved; replace them using
  a working method and fresh proof.

## Storage, limits and deployment

The passkey-only migration adds `AspNetUserPasskeys` and its user index, retaining
existing Identity column sizes. Its credential primary key is non-clustered to
support the native 1024-byte bound on SQL Server. Data remains under the account's
existing database protections; this is not financial/backup encryption.
Do not revert to old email-only binaries or drop the passkey table after enrolling
new methods without a separately planned transition. Older code cannot honor
authenticator/passkey-only choices, and Down deletes stored passkey credentials.

Authenticator secrets use a dedicated Data Protection purpose. Restoring its key
ring is necessary to use those encrypted secrets. TOTP follows the standard
SHA-1/six-digit/30-second app profile with a ±1-step drift window and a durable
single-use watermark shared across purposes. Setup verification and failed
password/MFA attempts are rate/lockout protected. Enrollment state is expiring,
server-side, stamp-bound and tied to an HttpOnly browser nonce. No keys, codes,
passwords or passkey assertions enter browser persistence, logs or household audit.

Trusted-browser cookies are host-only `Secure`, `HttpOnly`, `SameSite=Strict`,
path `/`, with 256-bit random credentials; only hashes are stored. Up to ten live
browser records are retained. Trust is checked against stamp/expiry/revocation at
password login and on every trusted-session request. Security changes and trust
add/revoke attempt private email notification after commit, never during DB locks.
Delivery failure is safely logged and does not undo the authorized change.

Private security history is bounded to 50 changes from the last 90 days. It
contains controlled action names and timestamps only, not financial data or
proofs. Only the authenticated account can read its panel. It is not a
tamper-evident external audit archive or a general notification centre.

Localhost/loopback passkeys work in Development/Testing. On other environments,
set **`Passkeys:Origin`** (environment variable **`Passkeys__Origin`**) to the exact
HTTPS origin, for example `https://budget.example.com`, with no path/query. The RP
domain is derived from that configured origin; origin verification is exact, not
a wildcard/subdomain allowance. Configure trusted proxy headers/host validation
normally. Do not pick a public domain just for this branch: credentials enrolled
for a laptop hostname do not transfer to another domain, and hardware/phone QA
is required for the eventual topology. No public hosting changes were made.

The passkey is a second factor after password, not passwordless sign-in. Weaker
methods left enrolled remain valid alternatives, so this is not an account-wide
phishing-resistance guarantee. Optional trust is a convenience/assurance tradeoff.
The existing operator email-recovery route only works while email is enrolled;
it does not remove stronger methods or supply a lost-factor bypass.

## Verification record — 2026-10-17

- Full backend: **742 passed**. The 19 additional-method cases include RFC 6238
  vectors, real P-256/CBOR WebAuthn enrollment/assertion verification, replay,
  malformed payloads, wrong origins/accounts, user-verification/signature-counter
  checks, password lockout, corrupt-state downgrade rejection, setup cookie
  ownership, single-use recovery and trust expiry/revocation. Existing owner,
  administration, privacy and financial regressions remain passing.
- Full frontend: **912 passed in 78 files**. Covered explicit enrollment/save,
  cancelled native dialogs, last-factor UI, unknown-write reconciliation, no
  persisted secrets, identity/unmount ownership, method switching, opt-in trust,
  auto-submit single flight and explicit non-email expired-challenge recovery.
- Client build/lint pass; existing lint warnings remain. QR dependency audit
  reported no known vulnerabilities at installation. The encoder is bundled
  locally, not a remote QR-generation service.
- **15 intercepted browser cases** pass at 1440/390/320px. A CDP virtual
  authenticator exercises native browser create/get and JSON conversion. QR/app
  enrollment, once-only codes, lost replies, failed reads, trust revocation and
  narrow overflow checks use synthetic data only. No real message/device/database.
- EF reports no pending model changes after the passkey-only migration. It has
  **not been applied** to a user's Development or Production database.

Physical phone/security-key/Windows Hello, real SMTP, actual zoom/screen reader
and SQL Server multi-process races remain manual QA, not claimed by these tests.
No commit, merge, board closure, deployment or public-host configuration was made.
