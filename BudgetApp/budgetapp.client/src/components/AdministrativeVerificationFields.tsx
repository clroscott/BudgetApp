import { useId } from 'react'
import type { MfaMethod, VerificationChallenge, VerificationProof } from '../auth/loginVerificationApi'
import { VerificationCodeFields } from './VerificationCodeFields'

const labels = { Email: 'Email code', Authenticator: 'Authenticator app', Passkey: 'Passkey / security key' }

export function AdministrativeVerificationFields({ challenge, proof, onChange, onMethodChange, onResend, disabled }: {
  challenge: VerificationChallenge; proof: VerificationProof; onChange: (value: VerificationProof) => void
  onMethodChange: (method: MfaMethod) => void; onResend: () => void; disabled: boolean
}) {
  const id = useId()
  return <>
    {(challenge.methods?.length ?? 0) > 1 && <>
      <label htmlFor={id}>Your verification method</label>
      <select id={id} value={challenge.method ?? 'Email'} disabled={disabled} onChange={event => onMethodChange(event.target.value as MfaMethod)}>
        {challenge.methods!.map(method => <option key={method} value={method}>{labels[method]}</option>)}
      </select>
    </>}
    <VerificationCodeFields challenge={challenge} proof={proof} onChange={onChange} disabled={disabled} canRestartExpired onResend={onResend} />
  </>
}
