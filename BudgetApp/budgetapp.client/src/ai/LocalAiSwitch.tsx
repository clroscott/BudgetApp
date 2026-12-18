import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { completeAdministrativeAction, getAdministrativeResult, prepareAdministrativeAction, resendAdministrativeCode, type AdministrativeRequest } from '../administration/administrationApi'
import { ApiError } from '../api/apiClient'
import { getErrorMessages } from '../auth/errorMessages'
import type { MfaMethod, VerificationChallenge, VerificationProof } from '../auth/loginVerificationApi'
import { AdministrativeVerificationFields } from '../components/AdministrativeVerificationFields'
import { ErrorSummary } from '../components/ErrorSummary'
import { useUnsavedChangesGuard } from '../routing/useUnsavedChangesGuard'
import type { LocalAiSettings } from './aiApi'

export function LocalAiSwitch({ settings, userId, fresh, onChanged }: {
  settings: LocalAiSettings, userId: string, fresh: boolean, onChanged: () => Promise<void>,
}) {
  const id = useId()
  const [editing, setEditing] = useState<{ enabled: boolean, version: string } | null>(null)
  const [reason, setReason] = useState('')
  const [password, setPassword] = useState('')
  const [operation, setOperation] = useState<AdministrativeRequest | null>(null)
  const [challenge, setChallenge] = useState<VerificationChallenge | null>(null)
  const [proof, setProof] = useState<VerificationProof>()
  const [unknown, setUnknown] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const [errors, setErrors] = useState<string[]>([])
  const [notice, setNotice] = useState('')
  const pending = useRef(false)
  const active = useRef(true)
  useEffect(() => { active.current = true; return () => { active.current = false } }, [])
  const confirmLeave = useUnsavedChangesGuard(Boolean(reason || password || operation || unknown || busy),
    'Leave the unfinished AI setting change? A submitted request may still finish. Check the administrative audit before repeating it.')
  const turningOn = operation ? operation.action === 'EnableLocalAi' : editing?.enabled ?? !settings.requestedEnabled
  const formVersion = operation?.version ?? editing?.version
  const conflict = Boolean(formVersion && formVersion !== settings.version)
  const canAct = fresh && !conflict && !busy && !unknown && (!turningOn || !settings.serverBlocked)
  const reset = () => { setEditing(null); setPassword(''); setReason(''); setOperation(null); setChallenge(null); setProof(undefined) }
  const verify = async (resend = false, method?: MfaMethod) => {
    if (pending.current || !canAct || !password || reason.trim().length < 5) return
    const next: AdministrativeRequest = operation ? { ...operation, ...(method ? { verificationMethod: method } : {}) } : {
      operationId: crypto.randomUUID(), targetUserId: userId, action: turningOn ? 'EnableLocalAi' : 'DisableLocalAi',
      reason: reason.trim(), version: formVersion ?? settings.version, currentPassword: password, ...(method ? { verificationMethod: method } : {}),
    }
    pending.current = true; setBusy(true); setErrors([]); setNotice(''); setProof(undefined)
    try {
      const result = resend && challenge ? await resendAdministrativeCode(next, challenge.challengeId) : await prepareAdministrativeAction(next)
      if (active.current) { setOperation(next); setChallenge(result); setProof({ challengeId: result.challengeId, code: '', useRecoveryCode: false }) }
    } catch (error) {
      if (active.current) { setErrors(getErrorMessages(error)); reset() }
    } finally { pending.current = false; if (active.current) setBusy(false) }
  }
  const execute = async (event: FormEvent) => {
    event.preventDefault()
    if (pending.current || !canAct || !operation || !proof?.code) return
    if (!window.confirm(`Turn AI suggestions ${turningOn ? 'on' : 'off'} for everyone? Manual mapping stays available. This change is privately audited.`)) return
    pending.current = true; setBusy(true); setErrors([]); setUnknown(operation.operationId)
    try {
      const result = await completeAdministrativeAction(operation, proof)
      if (!active.current) return
      setUnknown(null); setNotice(result.message); reset(); await onChanged()
    } catch (error) {
      if (active.current) {
        const rejected = error instanceof ApiError && [400, 401, 403, 404, 409, 429].includes(error.status)
        setErrors(getErrorMessages(error)); reset()
        if (rejected) setUnknown(null)
        setNotice(rejected ? 'The change was rejected. Refresh settings before trying again.' :
          'The result is unknown. Check the recorded result before another change. Nothing will retry automatically.')
      }
    } finally { pending.current = false; if (active.current) setBusy(false) }
  }
  const checkResult = async () => {
    if (pending.current || !unknown) return
    pending.current = true; setBusy(true); setErrors([])
    try {
      const result = await getAdministrativeResult(unknown)
      if (active.current) { setUnknown(null); setNotice(result.message); reset(); await onChanged() }
    } catch (error) { if (active.current) setErrors(getErrorMessages(error)) }
    finally { pending.current = false; if (active.current) setBusy(false) }
  }
  return <div className="local-ai-switch">
    <p>AI suggestions: <strong>{settings.enabled ? 'On' : 'Off'}</strong> · applies to everyone</p>
    {settings.serverBlocked && <p role="status">Blocked by server configuration. An administrator cannot override this block.</p>}
    <ErrorSummary errors={errors} />
    {notice && <p role="status">{notice}</p>}
    {busy && <p role="status">Processing AI setting change…</p>}
    {unknown && <section className="notice-card" aria-label="Unconfirmed AI setting change"><p>Operation: <code>{unknown}</code></p>
      <button type="button" disabled={busy} onClick={() => void checkResult()}>Check recorded result</button></section>}
    {!editing && !unknown && <button className="secondary-button" type="button" disabled={!canAct} onClick={() => { setEditing({ enabled: !settings.requestedEnabled, version: settings.version }); setNotice(''); setErrors([]) }}>
      Turn AI {settings.requestedEnabled ? 'off' : 'on'}</button>}
    {editing && <form aria-label="Change AI setting" onSubmit={event => void execute(event)}>
      <h3>Turn AI {turningOn ? 'on' : 'off'}</h3>
      {conflict && <p role="alert">AI settings changed elsewhere. Cancel this change and review the current setting.</p>}
      <label htmlFor={`${id}-reason`}>Reason</label><textarea id={`${id}-reason`} value={reason} minLength={5} maxLength={500} required
        disabled={!canAct || Boolean(challenge)} onChange={event => setReason(event.target.value)} />
      <p className="field-help">Privately audited. Do not include financial details or secrets.</p>
      <label htmlFor={`${id}-password`}>Your current password</label><input id={`${id}-password`} type="password" autoComplete="current-password" value={password} required maxLength={128}
        disabled={!canAct || Boolean(challenge)} onChange={event => setPassword(event.target.value)} />
      {challenge && proof ? <AdministrativeVerificationFields challenge={challenge} proof={proof} onChange={setProof} disabled={!canAct}
        onMethodChange={method => void verify(false, method)}
        onResend={() => void verify((challenge.method ?? 'Email') === 'Email' && Date.now() < Date.parse(challenge.challengeExpiresAtUtc))} /> :
        <button type="button" disabled={!canAct || !password || reason.trim().length < 5} onClick={() => void verify()}>Verify AI setting change</button>}
      <div className="household-settings-actions"><button className="primary-button" type="submit" disabled={!canAct || !proof?.code}>Confirm AI {turningOn ? 'on' : 'off'}</button>
        <button className="text-button" type="button" disabled={busy} onClick={() => { if (confirmLeave()) { reset(); setErrors([]) } }}>Cancel change</button></div>
    </form>}
  </div>
}
