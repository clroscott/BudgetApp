import { useContext, useEffect, useId, useRef, useState, type FormEvent } from 'react'
import QRCode from 'qrcode'
import { ApiError } from '../api/apiClient'
import { getErrorMessages } from '../auth/errorMessages'
import { AuthContext } from '../auth/authContext'
import { createPasskey, passkeysSupported } from '../auth/passkeys'
import { beginAuthenticator, beginPasskey, changeMfaMethod, confirmAuthenticator, confirmPasskey, getMfaDetails, revokeBrowsers, type AuthenticatorSetup, type MfaDetails } from '../auth/mfaMethodsApi'
import type { MfaMethod, VerificationProof, VerificationResult, VerificationStatus } from '../auth/loginVerificationApi'
import { useUnsavedChangesGuard } from '../routing/useUnsavedChangesGuard'
import { SecurityVerificationFields } from './SecurityVerificationFields'
import { EmailCodeInput } from './EmailCodeInput'
import { ErrorSummary } from './ErrorSummary'

type Action = { kind: 'Authenticator' | 'Passkey' | 'Prefer' | 'Remove' | 'AddEmail' | 'Rename'; method?: MfaMethod; id?: string; name?: string }
const methodLabel = (method: string) => method === 'Authenticator' ? 'Authenticator app' : method === 'Passkey' ? 'Passkey / security key' : 'Email code'
const eventLabel = (action: string) => ({ AuthenticatorAdded: 'Authenticator app added', PasskeyAdded: 'Passkey added', BrowserTrusted: 'Browser trusted',
  BrowserRevoked: 'Browser trust revoked', AllBrowsersRevoked: 'All browser trust revoked', RecoveryCodes: 'Recovery codes replaced', Enable: 'Email MFA enabled', Disable: 'MFA disabled', PasskeyRename: 'Passkey renamed' })[action] ?? action.replace(/(Email|Authenticator|Passkey)(Prefer|Remove|AddEmail)/, (_, method, kind) => `${methodLabel(method)} ${kind === 'Prefer' ? 'made preferred' : kind === 'Remove' ? 'removed' : 'enabled'}`)

type ManagerProps = {
  status: VerificationStatus; disabled: boolean; onSaved: (value: VerificationResult) => Promise<void>; onBusy: (value: boolean) => void
}
export function MfaMethodsManager(props: ManagerProps) {
  const owner = useContext(AuthContext)?.user?.id ?? 'current-account'
  return <AccountMfaMethods key={owner} {...props} />
}
function AccountMfaMethods({ status, disabled, onSaved, onBusy }: ManagerProps) {
  const id = useId()
  const [open, setOpen] = useState(false), [details, setDetails] = useState<MfaDetails | null>(null)
  const [fresh, setFresh] = useState(false), [busy, setBusy] = useState(false), [uncertain, setUncertain] = useState(false)
  const [action, setAction] = useState<Action | null>(null), [password, setPassword] = useState(''), [proof, setProof] = useState<VerificationProof>()
  const [setup, setSetup] = useState<AuthenticatorSetup | null>(null), [qr, setQr] = useState(''), [code, setCode] = useState(''), [name, setName] = useState('')
  const [errors, setErrors] = useState<string[]>([]), [notice, setNotice] = useState(''), [proofVersion, setProofVersion] = useState(0)
  const active = useRef(true), pending = useRef(false), revision = useRef(0)
  const codeInput = useRef<HTMLInputElement>(null)
  const busyCallback = useRef(onBusy); useEffect(() => { busyCallback.current = onBusy }, [onBusy])
  useEffect(() => { const notify = busyCallback.current; notify(Boolean(busy || action || uncertain)); return () => notify(false) }, [busy, action, uncertain])
  useEffect(() => { active.current = true; return () => { active.current = false; revision.current++ } }, [])
  useEffect(() => {
    if (!setup) return
    let cancelled = false
    void QRCode.toDataURL(setup.uri, { width: 240, margin: 2 }).then(value => { if (!cancelled) setQr(value) })
      .catch(() => { if (!cancelled) setQr('') })
    return () => { cancelled = true }
  }, [setup])
  useUnsavedChangesGuard(Boolean(password || setup || proof || busy || uncertain), 'An MFA security action is unfinished. Leave? Saved security changes are not undone. Enrollment keys are not saved in your browser.')
  const enabled = details?.status.enabled ?? status.enabled ?? status.emailEnabled
  const reset = () => { setAction(null); setPassword(''); setProof(undefined); setSetup(null); setCode(''); setQr(''); setName(''); setProofVersion(value => value + 1) }
  const load = async () => {
    if (pending.current) return
    pending.current = true; setBusy(true); setErrors([]); const current = ++revision.current, reconciling = uncertain
    try {
      const result = await getMfaDetails()
      if (active.current && current === revision.current && reconciling && result.user) {
        await onSaved({ user: result.user, verification: result.status, recoveryCodes: null })
        if (active.current && current === revision.current) setNotice('Saved security settings reloaded. Check the current methods before another action. A read does not prove which request succeeded.')
      }
      if (active.current && current === revision.current) { setDetails(result); setFresh(true); setUncertain(false); reset() }
    } catch (error) { if (active.current && current === revision.current) { setErrors(getErrorMessages(error)); setFresh(false) } }
    finally { if (active.current && current === revision.current) { pending.current = false; setBusy(false) } }
  }
  const choose = (value: Action) => { reset(); setAction(value); setName(value.name ?? ''); setErrors([]); setNotice('') }
  const run = async (work: (owned: () => boolean) => Promise<void>) => {
    if (pending.current || disabled || !fresh || uncertain) return
    pending.current = true; setBusy(true); setErrors([]); const current = ++revision.current
    try { await work(() => active.current && current === revision.current) }
    catch (error) {
      if (active.current && current === revision.current) {
        setErrors(error instanceof DOMException && (error.name === 'NotAllowedError' || error.name === 'AbortError')
          ? ['Passkey setup was cancelled or timed out. No passkey was added. Request fresh verification to try again.'] : getErrorMessages(error))
        if (error instanceof ApiError && (error.status === 0 || error.status >= 500)) { setUncertain(true); setFresh(false); setSetup(null); setQr('') }
      }
    } finally {
      if (active.current && current === revision.current) { pending.current = false; setBusy(false); setPassword(''); setProof(undefined); setCode(''); setProofVersion(value => value + 1) }
    }
  }
  const saved = async (result: VerificationResult, owned: () => boolean) => {
    if (!owned()) return
    reset(); setFresh(false); setNotice('Security settings saved. Other sessions and trusted browsers were invalidated.')
    await onSaved(result)
    if (!owned()) return
    const next = await getMfaDetails(); if (owned()) { setDetails(next); setFresh(true) }
  }
  const submit = (event: FormEvent) => {
    event.preventDefault(); if (!action || pending.current || !fresh || uncertain) return
    if (action.kind === 'Remove' && !window.confirm(`Remove ${action.name ?? methodLabel(action.method!)}? Use another enrolled method for future sign-ins.`)) return
    void run(async owned => {
      if (action.kind === 'Authenticator') {
        if (setup) await saved(await confirmAuthenticator(setup.enrollmentId, code), owned)
        else { const result = await beginAuthenticator(password, proof); if (owned()) setSetup(result) }
      } else if (action.kind === 'Passkey') {
        const result = await beginPasskey(password, proof)
        if (!owned()) return
        const credential = await createPasskey(result.optionsJson)
        if (owned()) await saved(await confirmPasskey(result.enrollmentId, name.trim(), credential), owned)
      } else if (proof) await saved(await changeMfaMethod(password, proof, action.kind, action.method!, action.id, action.kind === 'Rename' ? name.trim() : undefined), owned)
    })
  }
  const revoke = (browserId: string | null) => {
    if (!window.confirm(browserId ? 'Revoke trust for this browser? Its trusted sessions will stop working.' : 'Revoke all trusted browsers? Their trusted sessions will stop working.')) return
    void run(async owned => {
      await revokeBrowsers(browserId)
      if (owned()) { setNotice('Browser trust revoked.'); setFresh(false); const next = await getMfaDetails(); if (owned()) { setDetails(next); setFresh(true) } }
    })
  }
  return <div className="mfa-method-manager">
    <button type="button" className="secondary-button" disabled={disabled || busy || Boolean(action) || uncertain} aria-expanded={open} onClick={() => {
      if (open) setOpen(false); else { setOpen(true); void load() }
    }}>Manage sign-in methods and trusted browsers</button>
    {open && <div>
      <ErrorSummary errors={errors} />
      {notice && <p className="success-summary" role="status">{notice}</p>}
      {busy && <p role="status">Working on account security…</p>}
      {uncertain && <p className="notice-card">The result is uncertain. Do not repeat the action. Check saved settings first; sign in again if your session was invalidated. Lost recovery-code displays cannot be retrieved.</p>}
      {(!fresh || uncertain) && <button type="button" className="secondary-button" disabled={busy} onClick={() => void load()}>Check saved MFA settings</button>}
      {action ? <form onSubmit={submit} aria-label="Manage sign-in method">
        <h3>{action.kind === 'Authenticator' ? 'Set up authenticator app' : action.kind === 'Passkey' ? 'Add passkey or security key' : `${action.kind === 'Prefer' ? 'Prefer' : action.kind === 'Remove' ? 'Remove' : action.kind === 'Rename' ? 'Rename' : 'Enable'} ${action.name ?? methodLabel(action.method!)}`}</h3>
        {setup ? <>
          <p>Scan this code in your authenticator app. Keep the setup key private. Then enter the app’s current code to enable it.</p>
          {qr && <img className="mfa-enrollment-qr" src={qr} width={240} height={240} alt="QR code for this authenticator enrollment" />}
          <details><summary>Enter setup key manually</summary><code className="mfa-manual-key">{setup.manualKey}</code></details>
          <p className="field-help" id={`${id}-setup-help`}>Setup expires at {new Date(setup.expiresAtUtc).toLocaleTimeString()}. Cancelling does not enroll this app.</p>
          <label htmlFor={`${id}-code`}>New authenticator code</label><EmailCodeInput id={`${id}-code`} inputRef={codeInput} describedBy={`${id}-setup-help`} value={code} disabled={disabled || busy || uncertain} onChange={setCode} />
        </> : <>
          <p>Use your current password{enabled ? ' and fresh verification from an enrolled method' : ''}. No method changes until you confirm.</p>
          <label>Current password for method changes<input type="password" autoComplete="current-password" required maxLength={128} value={password} disabled={disabled || busy || uncertain} onChange={event => setPassword(event.target.value)} /></label>
          {enabled && <SecurityVerificationFields key={proofVersion} purpose="ManageMethods" password={password} proof={proof} onChange={setProof} disabled={disabled || busy || uncertain} />}
          {(action.kind === 'Passkey' || action.kind === 'Rename') && <><label>Passkey name<input required maxLength={80} value={name} disabled={busy || uncertain} onChange={event => setName(event.target.value)} /></label>
            <p className="field-help">Your device handles its PIN or biometric unlock. MC Budget never receives your fingerprint or face data. Passkeys work only for this site/domain.</p></>}
        </>}
        <div className="household-settings-actions"><button type="submit" className="primary-button" disabled={disabled || busy || !fresh || uncertain || (setup ? code.length !== 6 : !password || enabled && !proof?.code || (action.kind === 'Passkey' || action.kind === 'Rename') && !name.trim())}>
          {setup ? 'Enable authenticator app' : action.kind === 'Authenticator' ? 'Show setup key' : action.kind === 'Passkey' ? 'Continue on my device' : 'Confirm method change'}</button>
          <button type="button" className="secondary-button" disabled={busy || uncertain} onClick={reset}>Cancel method action</button></div>
      </form> : details && <>
        <h3>Sign-in methods</h3>
        <p>Preferred: {methodLabel(details.status.preferredMethod ?? 'Email')}. Choose another enrolled method at sign-in when needed.</p>
        {enabled && (details.status.methods?.length ?? 0) === 1 && <p className="field-help">Keep at least one method, or use Turn off MFA above.</p>}
        <ul className="mfa-method-list">{(details.status.methods ?? []).map(method => <li key={method}><strong>{methodLabel(method)}</strong>
          <div className="household-settings-actions">
            {details.status.preferredMethod !== method && <button type="button" className="text-button" disabled={disabled || busy || !fresh || uncertain} onClick={() => choose({ kind: 'Prefer', method })}>Make {methodLabel(method)} preferred</button>}
            {method !== 'Passkey' && <button type="button" className="text-button danger-text" disabled={disabled || busy || !fresh || uncertain || (details.status.methods?.length ?? 0) <= 1} onClick={() => choose({ kind: 'Remove', method })}>Remove {methodLabel(method)}</button>}
          </div></li>)}</ul>
        {details.passkeys.map(key => <div key={key.id} className="notice-card"><strong>{key.name}</strong> · Added {new Date(key.createdAtUtc).toLocaleDateString()}
          <button type="button" className="text-button" disabled={disabled || busy || !fresh || uncertain} onClick={() => choose({ kind: 'Rename', method: 'Passkey', id: key.id, name: key.name })}>Rename {key.name}</button>
          <button type="button" className="text-button danger-text" disabled={disabled || busy || !fresh || uncertain || (details.status.methods?.length ?? 0) <= 1 && details.passkeys.length <= 1} onClick={() => choose({ kind: 'Remove', method: 'Passkey', id: key.id, name: key.name })}>Remove {key.name}</button></div>)}
        <div className="household-settings-actions">
          {!details.status.authenticatorEnabled && <button type="button" className="secondary-button" disabled={disabled || busy || !fresh || uncertain} onClick={() => choose({ kind: 'Authenticator' })}>Set up authenticator app</button>}
          {enabled && !details.status.emailEnabled && <button type="button" className="secondary-button" disabled={disabled || busy || !fresh || uncertain} onClick={() => choose({ kind: 'AddEmail', method: 'Email' })}>Enable email method</button>}
          <button type="button" className="secondary-button" disabled={disabled || busy || !fresh || uncertain || !enabled || !details.passkeysAvailable || !passkeysSupported()} onClick={() => choose({ kind: 'Passkey' })}>Add passkey / security key</button>
        </div>
        {!enabled && <p className="field-help">Enable email or authenticator MFA first, and save recovery codes before adding a passkey.</p>}
        {(!details.passkeysAvailable || !passkeysSupported()) && <p className="field-help">Passkeys need a supported browser and an approved secure site address. Other MFA methods remain available.</p>}
        <h3>Trusted browsers</h3><p>Trust lasts 30 days. Your password and fresh verification for security actions are still required. Only trust devices you control.</p>
        {details.browsers.length === 0 ? <p>No trusted browsers.</p> : <><ul>{details.browsers.map(browser => <li key={browser.id}>{browser.name} · Expires {new Date(browser.expiresAtUtc).toLocaleDateString()}
          <button type="button" className="text-button" disabled={disabled || busy || !fresh || uncertain} onClick={() => revoke(browser.id)}>Revoke {browser.name}</button></li>)}</ul>
          <button type="button" className="secondary-button" disabled={disabled || busy || !fresh || uncertain} onClick={() => revoke(null)}>Revoke all trusted browsers</button></>}
        <details><summary>Private security history</summary><p className="field-help">Up to 50 recent security changes from the last 90 days. Never shared with your household.</p>
          {details.events.length ? <ul>{details.events.map(event => <li key={event.id}>{eventLabel(event.action)} · {new Date(event.occurredAtUtc).toLocaleString()}</li>)}</ul> : <p>No recent recorded changes.</p>}</details>
      </>}
    </div>}
  </div>
}
