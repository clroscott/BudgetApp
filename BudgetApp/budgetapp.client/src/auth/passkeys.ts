import { apiPost } from '../api/apiClient'
import type { VerificationChallenge } from './loginVerificationApi'

// Use the browser's native WebAuthn JSON conversion. Never send secrets to a QR,
// biometric or passkey service; the OS/authenticator owns private keys/biometrics.
export function passkeysSupported() {
  return window.isSecureContext && typeof PublicKeyCredential !== 'undefined' &&
    typeof PublicKeyCredential.parseCreationOptionsFromJSON === 'function' &&
    typeof PublicKeyCredential.parseRequestOptionsFromJSON === 'function'
}
export async function createPasskey(optionsJson: string, signal?: AbortSignal): Promise<string> {
  if (!passkeysSupported()) throw new Error('Passkeys require a supported browser and secure connection. Use another enrolled method.')
  const publicKey = PublicKeyCredential.parseCreationOptionsFromJSON(JSON.parse(optionsJson))
  const credential = await navigator.credentials.create({ publicKey, signal }) as PublicKeyCredential | null
  if (!credential) throw new Error('Passkey setup was cancelled. No passkey was added.')
  return JSON.stringify(credential.toJSON())
}
export async function verifyPasskey(challenge: VerificationChallenge, signal?: AbortSignal): Promise<string> {
  if (!passkeysSupported()) throw new Error('Passkeys are unavailable in this browser. Choose another enrolled method or a recovery code.')
  const options = await apiPost<PublicKeyCredentialRequestOptionsJSON>('/api/auth/verification/passkey-options', {
    challengeId: challenge.challengeId, purpose: challenge.purpose ?? 'Login',
  })
  if (signal?.aborted) throw new DOMException('Verification was cancelled.', 'AbortError')
  const credential = await navigator.credentials.get({ publicKey: PublicKeyCredential.parseRequestOptionsFromJSON(options), signal }) as PublicKeyCredential | null
  if (!credential) throw new Error('Passkey verification was cancelled.')
  return JSON.stringify(credential.toJSON())
}
