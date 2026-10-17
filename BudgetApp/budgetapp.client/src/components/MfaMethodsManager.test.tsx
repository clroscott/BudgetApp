import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/apiClient'
import { RouterProvider } from '../routing/RouterProvider'
import { AuthContext } from '../auth/authContext'
import { authFixture } from '../test/fixtures'
import * as api from '../auth/mfaMethodsApi'
import { requestSecurityCode } from '../auth/loginVerificationApi'
import type { VerificationStatus } from '../auth/loginVerificationApi'
import { createPasskey } from '../auth/passkeys'
import { MfaMethodsManager } from './MfaMethodsManager'

vi.mock('../auth/mfaMethodsApi', () => ({ getMfaDetails: vi.fn(), beginAuthenticator: vi.fn(), confirmAuthenticator: vi.fn(), beginPasskey: vi.fn(), confirmPasskey: vi.fn(), changeMfaMethod: vi.fn(), revokeBrowsers: vi.fn() }))
vi.mock('../auth/passkeys', () => ({ passkeysSupported: () => true, createPasskey: vi.fn(), verifyPasskey: vi.fn() }))
vi.mock('../auth/loginVerificationApi', () => ({ requestSecurityCode: vi.fn(), resendSecurityCode: vi.fn() }))
vi.mock('qrcode', () => ({ default: { toDataURL: vi.fn(async () => 'data:image/png;base64,synthetic') } }))
const off: VerificationStatus = { emailEnabled: false, enabled: false, recoveryCodesRemaining: 0, methods: [] }
const on: VerificationStatus = { emailEnabled: true, enabled: true, authenticatorEnabled: true, recoveryCodesRemaining: 10, methods: ['Email', 'Authenticator'], preferredMethod: 'Authenticator' }
const details = (status = off): api.MfaDetails => ({ status, passkeys: [], browsers: [], events: [], passkeysAvailable: true })
const setup: api.AuthenticatorSetup = { enrollmentId: 'setup-one', manualKey: 'SYNTHETICSETUPKEY', uri: 'otpauth://totp/synthetic?secret=TEST', expiresAtUtc: new Date(Date.now() + 600000).toISOString() }
const result = { user: { id: 'user-one', email: 'synthetic@example.test', displayName: 'Synthetic', emailConfirmed: true, loginVerificationEnabled: true }, verification: on, recoveryCodes: null }
beforeEach(() => {
  vi.resetAllMocks(); vi.spyOn(window, 'confirm').mockReturnValue(true)
  vi.mocked(api.getMfaDetails).mockResolvedValue(details())
  vi.mocked(api.beginAuthenticator).mockResolvedValue(setup)
  vi.mocked(api.confirmAuthenticator).mockResolvedValue(result)
  vi.mocked(api.beginPasskey).mockResolvedValue({ enrollmentId: 'key-one', optionsJson: '{}' })
  vi.mocked(createPasskey).mockResolvedValue('{"synthetic":true}')
  vi.mocked(api.confirmPasskey).mockResolvedValue(result)
  vi.mocked(api.changeMfaMethod).mockResolvedValue(result)
  vi.mocked(api.revokeBrowsers).mockResolvedValue(undefined)
  vi.mocked(requestSecurityCode).mockResolvedValue({ challengeId: 'fresh-proof', delivered: true, method: 'Authenticator', purpose: 'ManageMethods',
    expiresAtUtc: new Date(Date.now() + 600000).toISOString(), challengeExpiresAtUtc: new Date(Date.now() + 600000).toISOString(), resendAtUtc: new Date().toISOString() })
})
function show(status = off) {
  const onSaved = vi.fn(async () => {}), onBusy = vi.fn()
  const view = render(<RouterProvider><MfaMethodsManager status={status} disabled={false} onSaved={onSaved} onBusy={onBusy} /></RouterProvider>)
  return { ...view, onSaved, onBusy }
}
async function open() {
  fireEvent.click(screen.getByRole('button', { name: 'Manage sign-in methods and trusted browsers' }))
  await screen.findByRole('heading', { name: 'Sign-in methods' })
}
async function prepare() {
  fireEvent.change(screen.getByLabelText('Current password for method changes'), { target: { value: 'synthetic current password' } })
  if (screen.queryByRole('button', { name: 'Request verification code' })) {
    fireEvent.click(screen.getByRole('button', { name: 'Request verification code' }))
    fireEvent.change(await screen.findByLabelText('Authenticator code'), { target: { value: '001234' } })
  }
}
describe('explicit MFA method management', () => {
  it('does not read more details or start enrollment until requested', async () => {
    show(); expect(api.getMfaDetails).not.toHaveBeenCalled(); await open()
    expect(api.beginAuthenticator).not.toHaveBeenCalled(); expect(api.confirmAuthenticator).not.toHaveBeenCalled()
    expect(api.beginPasskey).not.toHaveBeenCalled(); expect(api.changeMfaMethod).not.toHaveBeenCalled()
  })
  it('shows a local once-only setup key and requires an explicit app-code confirmation', async () => {
    const view = show(); await open(); fireEvent.click(screen.getByRole('button', { name: 'Set up authenticator app' })); await prepare()
    fireEvent.click(screen.getByRole('button', { name: 'Show setup key' }))
    await screen.findByText(setup.manualKey); await screen.findByRole('img', { name: 'QR code for this authenticator enrollment' })
    expect(api.beginAuthenticator).toHaveBeenCalledExactlyOnceWith('synthetic current password', undefined)
    expect(localStorage.length).toBe(0); expect(sessionStorage.length).toBe(0)
    fireEvent.change(screen.getByLabelText('New authenticator code'), { target: { value: '001234' } })
    expect(api.confirmAuthenticator).not.toHaveBeenCalled()
    vi.mocked(api.getMfaDetails).mockResolvedValue(details(on))
    fireEvent.click(screen.getByRole('button', { name: 'Enable authenticator app' }))
    await waitFor(() => expect(view.onSaved).toHaveBeenCalledWith(result)); expect(api.confirmAuthenticator).toHaveBeenCalledExactlyOnceWith('setup-one', '001234')
    await waitFor(() => expect(screen.queryByText(setup.manualKey)).toBeNull())
  })
  it('keeps a known invalid enrollment code retry explicit without starting a second enrollment', async () => {
    vi.mocked(api.confirmAuthenticator).mockRejectedValue(new ApiError('Incorrect code', 400))
    show(); await open(); fireEvent.click(screen.getByRole('button', { name: 'Set up authenticator app' })); await prepare()
    fireEvent.click(screen.getByRole('button', { name: 'Show setup key' })); await screen.findByLabelText('New authenticator code')
    fireEvent.change(screen.getByLabelText('New authenticator code'), { target: { value: '001234' } }); fireEvent.click(screen.getByRole('button', { name: 'Enable authenticator app' }))
    await screen.findByText('Incorrect code'); expect(api.beginAuthenticator).toHaveBeenCalledOnce(); expect(screen.getByText(setup.manualKey)).toBeTruthy()
    expect((screen.getByLabelText('New authenticator code') as HTMLInputElement).value).toBe('')
  })
  it('locks an uncertain confirmation, clears the secret and reads saved state instead of replaying', async () => {
    vi.mocked(api.confirmAuthenticator).mockRejectedValue(new ApiError('Reply lost', 0))
    const view = show(); await open(); fireEvent.click(screen.getByRole('button', { name: 'Set up authenticator app' })); await prepare()
    fireEvent.click(screen.getByRole('button', { name: 'Show setup key' })); await screen.findByLabelText('New authenticator code')
    fireEvent.change(screen.getByLabelText('New authenticator code'), { target: { value: '001234' } }); fireEvent.click(screen.getByRole('button', { name: 'Enable authenticator app' }))
    await screen.findByText(/The result is uncertain/); expect(screen.queryByText(setup.manualKey)).toBeNull()
    expect((screen.getByRole('button', { name: 'Show setup key' }) as HTMLButtonElement).disabled).toBe(true)
    vi.mocked(api.getMfaDetails).mockResolvedValue({ ...details(on), user: result.user }); fireEvent.click(screen.getByRole('button', { name: 'Check saved MFA settings' }))
    await screen.findByRole('heading', { name: 'Sign-in methods' }); expect(api.confirmAuthenticator).toHaveBeenCalledOnce(); expect(api.beginAuthenticator).toHaveBeenCalledOnce()
    expect(view.onSaved).toHaveBeenCalledWith({ user: result.user, verification: on, recoveryCodes: null })
  })
  it('does not offer removal of the final enrolled factor', async () => {
    const onlyApp = { ...on, emailEnabled: false, methods: ['Authenticator'] as const }
    const status: VerificationStatus = { ...onlyApp, methods: [...onlyApp.methods] }
    vi.mocked(api.getMfaDetails).mockResolvedValue(details(status)); show(status); await open()
    expect((screen.getByRole('button', { name: 'Remove Authenticator app' }) as HTMLButtonElement).disabled).toBe(true)
    expect(screen.getByText(/Keep at least one method/)).toBeTruthy()
  })
  it('requires a fresh proof before preferring another enrolled method', async () => {
    vi.mocked(api.getMfaDetails).mockResolvedValue(details(on)); const view = show(on); await open()
    fireEvent.click(screen.getByRole('button', { name: 'Make Email code preferred' })); await prepare()
    expect(api.changeMfaMethod).not.toHaveBeenCalled(); fireEvent.click(screen.getByRole('button', { name: 'Confirm method change' }))
    await waitFor(() => expect(view.onSaved).toHaveBeenCalled()); expect(api.changeMfaMethod).toHaveBeenCalledWith('synthetic current password',
      { challengeId: 'fresh-proof', code: '001234', useRecoveryCode: false }, 'Prefer', 'Email', undefined, undefined)
  })
  it('does not remove a method when the explicit confirmation is cancelled', async () => {
    vi.mocked(api.getMfaDetails).mockResolvedValue(details(on)); show(on); await open()
    fireEvent.click(screen.getByRole('button', { name: 'Remove Email code' })); await prepare(); vi.mocked(window.confirm).mockReturnValue(false)
    fireEvent.click(screen.getByRole('button', { name: 'Confirm method change' })); expect(api.changeMfaMethod).not.toHaveBeenCalled()
  })
  it('adds a passkey only after explicit page and device actions', async () => {
    vi.mocked(api.getMfaDetails).mockResolvedValue(details(on)); const view = show(on); await open()
    fireEvent.click(screen.getByRole('button', { name: 'Add passkey / security key' })); await prepare()
    fireEvent.change(screen.getByLabelText('Passkey name'), { target: { value: 'My disposable key' } })
    expect(createPasskey).not.toHaveBeenCalled(); fireEvent.click(screen.getByRole('button', { name: 'Continue on my device' }))
    await waitFor(() => expect(view.onSaved).toHaveBeenCalled()); expect(createPasskey).toHaveBeenCalledExactlyOnceWith('{}')
    expect(api.confirmPasskey).toHaveBeenCalledExactlyOnceWith('key-one', 'My disposable key', '{"synthetic":true}')
  })
  it('does not claim enrollment when the native passkey dialog is cancelled', async () => {
    vi.mocked(api.getMfaDetails).mockResolvedValue(details(on)); vi.mocked(createPasskey).mockRejectedValue(new DOMException('Device cancelled', 'NotAllowedError'))
    const view = show(on); await open(); fireEvent.click(screen.getByRole('button', { name: 'Add passkey / security key' })); await prepare()
    fireEvent.change(screen.getByLabelText('Passkey name'), { target: { value: 'Cancelled key' } }); fireEvent.click(screen.getByRole('button', { name: 'Continue on my device' }))
    await screen.findByText(/Passkey setup was cancelled or timed out/); expect(api.confirmPasskey).not.toHaveBeenCalled(); expect(view.onSaved).not.toHaveBeenCalled()
  })
  it('revokes browser trust only after confirmation and a fresh read', async () => {
    vi.mocked(api.getMfaDetails).mockResolvedValue({ ...details(on), browsers: [{ id: 'browser-one', name: 'My laptop', createdAtUtc: new Date().toISOString(), expiresAtUtc: new Date().toISOString() }] })
    show(on); await open(); vi.mocked(window.confirm).mockReturnValue(false)
    fireEvent.click(screen.getByRole('button', { name: 'Revoke My laptop' })); expect(api.revokeBrowsers).not.toHaveBeenCalled()
    vi.mocked(window.confirm).mockReturnValue(true); vi.mocked(api.getMfaDetails).mockResolvedValue(details(on)); fireEvent.click(screen.getByRole('button', { name: 'Revoke My laptop' }))
    await screen.findByText('No trusted browsers.'); expect(api.revokeBrowsers).toHaveBeenCalledExactlyOnceWith('browser-one')
  })
  it('does not publish a late enrollment response after leaving', async () => {
    let finish!: (value: api.AuthenticatorSetup) => void
    vi.mocked(api.beginAuthenticator).mockReturnValue(new Promise(resolve => { finish = resolve }))
    const view = show(); await open(); fireEvent.click(screen.getByRole('button', { name: 'Set up authenticator app' })); await prepare(); fireEvent.click(screen.getByRole('button', { name: 'Show setup key' }))
    view.unmount(); await act(async () => { finish(setup) }); expect(view.onSaved).not.toHaveBeenCalled(); expect(api.confirmAuthenticator).not.toHaveBeenCalled()
  })
  it('clears the old account context and rejects a late setup result after identity changes', async () => {
    let finish!: (value: api.AuthenticatorSetup) => void
    vi.mocked(api.beginAuthenticator).mockReturnValue(new Promise(resolve => { finish = resolve }))
    const onSaved = vi.fn(async () => {}), onBusy = vi.fn()
    const content = (id: string) => <RouterProvider><AuthContext.Provider value={{ ...authFixture(), user: { id, email: `${id}@example.test`, displayName: id, emailConfirmed: true, loginVerificationEnabled: false } }}>
      <MfaMethodsManager status={off} disabled={false} onSaved={onSaved} onBusy={onBusy} /></AuthContext.Provider></RouterProvider>
    const view = render(content('first')); await open(); fireEvent.click(screen.getByRole('button', { name: 'Set up authenticator app' })); await prepare(); fireEvent.click(screen.getByRole('button', { name: 'Show setup key' }))
    view.rerender(content('second')); await act(async () => { finish(setup) })
    expect(screen.queryByText(setup.manualKey)).toBeNull(); expect(screen.queryByLabelText('New authenticator code')).toBeNull(); expect(onSaved).not.toHaveBeenCalled()
  })
})
