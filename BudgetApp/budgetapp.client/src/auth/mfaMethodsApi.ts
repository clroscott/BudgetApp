import { apiGet, apiPost } from '../api/apiClient'
import type { VerificationProof, VerificationResult, VerificationStatus, MfaMethod } from './loginVerificationApi'
import type { CurrentUser } from './authApi'
export interface MfaDetails {
  user?: CurrentUser
  status: VerificationStatus
  passkeys: { id: string; name: string; createdAtUtc: string }[]
  browsers: { id: string; name: string; createdAtUtc: string; expiresAtUtc: string }[]
  events: { id: string; action: string; occurredAtUtc: string }[]
  passkeysAvailable: boolean
}
export interface AuthenticatorSetup { enrollmentId: string; manualKey: string; uri: string; expiresAtUtc: string }
export const getMfaDetails = (signal?: AbortSignal) => apiGet<MfaDetails>('/api/auth/mfa', signal)
export const beginAuthenticator = (currentPassword: string, proof?: VerificationProof) => apiPost<AuthenticatorSetup>('/api/auth/mfa/authenticator/setup', { currentPassword, proof })
export const confirmAuthenticator = (enrollmentId: string, code: string) => apiPost<VerificationResult>('/api/auth/mfa/authenticator/confirm', { enrollmentId, code })
export const beginPasskey = (currentPassword: string, proof?: VerificationProof) => apiPost<{ enrollmentId: string; optionsJson: string }>('/api/auth/mfa/passkeys/setup', { currentPassword, proof })
export const confirmPasskey = (enrollmentId: string, name: string, credentialJson: string) => apiPost<VerificationResult>('/api/auth/mfa/passkeys/confirm', { enrollmentId, name, credentialJson })
export const changeMfaMethod = (currentPassword: string, proof: VerificationProof, action: 'Prefer' | 'Remove' | 'AddEmail' | 'Rename', method: MfaMethod, credentialId?: string, name?: string) =>
  apiPost<VerificationResult>('/api/auth/mfa/method', { currentPassword, proof, action, method, credentialId, name })
export const revokeBrowsers = (browserId: string | null) => apiPost<void>('/api/auth/mfa/browsers/revoke', { browserId })
