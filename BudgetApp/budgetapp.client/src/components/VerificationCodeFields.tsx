import { useEffect, useId, useLayoutEffect, useRef, useState } from 'react'
import type { VerificationChallenge, VerificationProof } from '../auth/loginVerificationApi'
import { EmailCodeInput } from './EmailCodeInput'
import { verifyPasskey } from '../auth/passkeys'
import { getErrorMessages } from '../auth/errorMessages'

export function VerificationCodeFields({ challenge, proof, onChange, disabled, allowRecovery = true, canRestartExpired = false, resendDisabled = false, onResend }: {
  challenge: VerificationChallenge; proof: VerificationProof; onChange: (value: VerificationProof) => void
  disabled: boolean; allowRecovery?: boolean; canRestartExpired?: boolean; resendDisabled?: boolean; onResend: () => void
}) {
  const id = useId()
  const input = useRef<HTMLInputElement>(null)
  const previousRecovery = useRef(proof.useRecoveryCode)
  useLayoutEffect(() => {
    if (previousRecovery.current !== proof.useRecoveryCode) input.current?.focus()
    previousRecovery.current = proof.useRecoveryCode
  }, [proof.useRecoveryCode])
  const [now, setNow] = useState(Date.now)
  const [passkeyState, setPasskeyState] = useState({ challengeId: challenge.challengeId, busy: false, error: '' })
  const passkeyBusy = passkeyState.challengeId === challenge.challengeId && passkeyState.busy
  const passkeyError = passkeyState.challengeId === challenge.challengeId ? passkeyState.error : ''
  const live = useRef(true)
  const passkeyPending = useRef(false), passkeyAbort = useRef<AbortController | null>(null)
  const currentChallenge = useRef(challenge.challengeId)
  useLayoutEffect(() => {
    currentChallenge.current = challenge.challengeId
    passkeyAbort.current?.abort(); passkeyPending.current = false
    return () => { passkeyAbort.current?.abort() }
  }, [challenge.challengeId])
  useEffect(() => { live.current = true; return () => { live.current = false } }, [])
  useEffect(() => { const timer = window.setInterval(() => setNow(Date.now()), 1000); return () => window.clearInterval(timer) }, [])
  const wait = Math.max(0, Math.ceil((Date.parse(challenge.resendAtUtc) - now) / 1000))
  const expired = now >= Date.parse(challenge.expiresAtUtc)
  const sessionExpired = now >= Date.parse(challenge.challengeExpiresAtUtc)
  const method = challenge.method ?? 'Email'
  return <div className="verification-code-fields">
    {method !== 'Email' && <p className="field-help">{method === 'Authenticator' ? 'Open your authenticator app and enter its current six-digit code.' : 'Use your enrolled passkey or security key. Your device may ask for its PIN or biometric unlock.'}</p>}
    {method === 'Email' &&
    <p className={challenge.delivered ? 'field-help' : 'notice-card'} role="status">
      {challenge.delivered ? 'A code was sent to your confirmed email. Check your inbox and spam folder.' :
        allowRecovery ? 'The verification email could not be delivered. Your security settings have not been bypassed. Try resending, or use a saved recovery code if available.' :
          'The verification email could not be delivered. MFA remains off. Try resending before enabling MFA.'}
    </p>}
    {allowRecovery && <label className="checkbox-row"><input type="checkbox" checked={proof.useRecoveryCode} disabled={disabled || passkeyBusy}
      onChange={event => onChange({ ...proof, code: '', credentialJson: undefined, useRecoveryCode: event.target.checked })} />
      <span>Use a recovery code instead</span></label>}
    {(proof.useRecoveryCode || method !== 'Passkey') && <label htmlFor={`${id}-code`}>{proof.useRecoveryCode ? 'Recovery code' : method === 'Authenticator' ? 'Authenticator code' : 'Email verification code'}</label>}
    {proof.useRecoveryCode ? <input ref={input} id={`${id}-code`} type="text" autoComplete="off"
      maxLength={100} required value={proof.code} disabled={disabled}
      aria-describedby={`${id}-help`} onChange={event => onChange({ ...proof, code: event.target.value })} /> :
      method !== 'Passkey' ? <EmailCodeInput id={`${id}-code`} inputRef={input} value={proof.code} disabled={disabled}
        describedBy={`${id}-help`} onChange={code => onChange({ ...proof, code })} /> : <>
        <button type="button" className="secondary-button" disabled={disabled || passkeyBusy || sessionExpired} onClick={() => {
          if (passkeyPending.current) return
          const captured = challenge.challengeId, controller = new AbortController()
          passkeyPending.current = true; passkeyAbort.current = controller
          onChange({ ...proof, code: '', credentialJson: undefined })
          setPasskeyState({ challengeId: captured, busy: true, error: '' })
          void verifyPasskey(challenge, controller.signal).then(credentialJson => { if (live.current && currentChallenge.current === captured && !controller.signal.aborted) onChange({ challengeId: captured, code: 'passkey', useRecoveryCode: false, credentialJson }) })
            .catch(error => { if (live.current && currentChallenge.current === captured && !controller.signal.aborted) setPasskeyState({ challengeId: captured, busy: true, error:
              error instanceof DOMException && error.name === 'NotAllowedError' ? 'Passkey verification was cancelled or timed out. Try again or use another enrolled method.' : getErrorMessages(error).join(' ') }) })
            .finally(() => { if (live.current && currentChallenge.current === captured && !controller.signal.aborted) { passkeyPending.current = false; setPasskeyState(current => ({ ...current, busy: false })) } })
        }}>{passkeyBusy ? 'Waiting for your device…' : 'Use passkey or security key'}</button>
        {passkeyError && <p role="alert">{passkeyError}</p>}
      </>}
    <p id={`${id}-help`} className="field-help">{sessionExpired ? (canRestartExpired ?
      method === 'Email' ? 'This code session has expired. Select Resend code to receive a new code for this action.' : 'This verification session has expired. Request fresh verification for this action.' :
      challenge.purpose && challenge.purpose !== 'Login' ? 'This verification session has expired. Cancel and restart this security action.' : 'This code session has expired. Return to password sign-in to receive a new code.') :
      proof.useRecoveryCode ? 'Each recovery code works once. Using it does not turn verification off.' :
      method !== 'Email' ? 'Verification expires after ten minutes. Authenticator codes work once; wait for a new code if you just used one.' :
      expired ? 'This email code has expired. Resend for a new code; the overall verification session lasts ten minutes.' :
        `Enter or paste all six digits, including leading zeros. The code expires at ${new Date(challenge.expiresAtUtc).toLocaleTimeString()}.`}</p>
    {method === 'Email' && <button type="button" className="text-button" disabled={disabled || resendDisabled || wait > 0 || (sessionExpired && !canRestartExpired)} onClick={onResend}>
      {wait > 0 ? `Resend code in ${wait}s` : 'Resend code'}
    </button>}
    {method !== 'Email' && sessionExpired && canRestartExpired && <button type="button" className="text-button" disabled={disabled || resendDisabled} onClick={onResend}>Request fresh verification</button>}
  </div>
}
