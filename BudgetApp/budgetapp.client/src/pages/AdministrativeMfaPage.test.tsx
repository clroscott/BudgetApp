import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/apiClient'
import * as api from '../administration/administrationApi'
import { AuthContext } from '../auth/authContext'
import { authFixture } from '../test/fixtures'
import { RouterProvider } from '../routing/RouterProvider'
import { AdministrativeMfaPage } from './AdministrativeMfaPage'

vi.mock('../administration/administrationApi', () => ({ getAdministrativeMfaSummary: vi.fn(), getApplicationUsers: vi.fn(), getAdministrativeMfaAccount: vi.fn() }))
const account: api.AdministrativeAccount = { id: 'target', displayName: 'Example user', email: 'target@example.test', emailConfirmed: true,
  mfaEnabled: true, lockedUntilUtc: null, version: 'v1', isApplicationAdministrator: false }
const details: api.AdministrativeMfaAccount = { account, statusAvailable: true, methods: ['Email', 'Authenticator', 'Passkey'], preferredMethod: 'Passkey',
  passkeyCount: 2, trustedBrowserCount: 1, recoveryCodesAvailable: true, canSendRecoveryEmail: true }
beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(api.getAdministrativeMfaSummary).mockResolvedValue({ totalAccounts: 123, enabledAccounts: 80, administratorAccounts: 3, enabledAdministratorAccounts: 3 })
  vi.mocked(api.getApplicationUsers).mockResolvedValue({ items: [account], totalCount: 123, page: 1, pageSize: 20 })
  vi.mocked(api.getAdministrativeMfaAccount).mockResolvedValue(details)
})
function show({ admin = true, mfa = true, url = '/admin/mfa', id = 'operator' } = {}) {
  window.history.replaceState(null, '', url)
  const auth = authFixture(); auth.user = { ...auth.user!, id, isApplicationAdministrator: admin, loginVerificationEnabled: mfa }
  const tree = (value = auth) => <RouterProvider><AuthContext.Provider value={value}><AdministrativeMfaPage /></AuthContext.Provider></RouterProvider>
  return { ...render(tree()), auth, tree }
}
const detailPanel = () => screen.getByRole('region', { name: 'Account MFA details' })
describe('MFA support', () => {
  it.each([{ admin: false }, { mfa: false }])('does not fetch privileged data without required access: %j', options => {
    show(options)
    expect(screen.getByRole('alert').textContent).toMatch(/required/)
    expect(api.getApplicationUsers).not.toHaveBeenCalled(); expect(api.getAdministrativeMfaSummary).not.toHaveBeenCalled(); expect(api.getAdministrativeMfaAccount).not.toHaveBeenCalled()
  })
  it('shows server totals separately from the bounded directory and does not fetch account detail until selected', async () => {
    show()
    await screen.findByText('80'); expect(screen.getByText('43')).toBeTruthy(); expect(screen.getByText('3 / 3')).toBeTruthy()
    await screen.findByRole('button', { name: 'View MFA for target@example.test' })
    expect(api.getApplicationUsers).toHaveBeenCalledExactlyOnceWith(1, '', expect.any(AbortSignal))
    expect(api.getAdministrativeMfaAccount).not.toHaveBeenCalled()
    expect(screen.getByRole('link', { name: 'MFA support' }).getAttribute('aria-current')).toBe('page')
  })
  it('opens a directly linked account outside the list and links to recovery without starting a write', async () => {
    vi.mocked(api.getApplicationUsers).mockResolvedValue({ items: [], totalCount: 0, page: 1, pageSize: 20 })
    show({ url: '/admin/mfa?account=target' })
    const link = await screen.findByRole('link', { name: 'Open account support' })
    expect(api.getAdministrativeMfaAccount).toHaveBeenCalledExactlyOnceWith('target', expect.any(AbortSignal))
    expect(link.getAttribute('href')).toBe('/admin?account=target&action=MfaRecoveryEmail')
    expect(within(detailPanel()).getByText('Email code, Authenticator app, Passkey / security key')).toBeTruthy()
    expect(within(detailPanel()).getByText('Available (never shown here)')).toBeTruthy()
    expect(screen.queryByRole('button', { name: /Send.*email/ })).toBeNull()
  })
  it('filters explicitly and pages without losing the selected account', async () => {
    show(); fireEvent.click(await screen.findByRole('button', { name: 'View MFA for target@example.test' }))
    await screen.findByRole('link', { name: 'Open account support' })
    fireEvent.change(screen.getByLabelText('Name or email (optional)'), { target: { value: '  other  ' } })
    expect(api.getApplicationUsers).toHaveBeenCalledTimes(1)
    fireEvent.click(screen.getByRole('button', { name: 'Apply filter' }))
    await waitFor(() => expect(api.getApplicationUsers).toHaveBeenCalledWith(1, 'other', expect.any(AbortSignal)))
    await waitFor(() => expect((screen.getByRole('button', { name: 'Next accounts' }) as HTMLButtonElement).disabled).toBe(false))
    fireEvent.click(screen.getByRole('button', { name: 'Next accounts' }))
    await waitFor(() => expect(api.getApplicationUsers).toHaveBeenCalledWith(2, 'other', expect.any(AbortSignal)))
    expect(within(detailPanel()).getByText(account.email)).toBeTruthy()
    expect(api.getAdministrativeMfaAccount).toHaveBeenCalledTimes(1)
  })
  it('never suggests email recovery for an authenticator-only account', async () => {
    vi.mocked(api.getAdministrativeMfaAccount).mockResolvedValue({ ...details, methods: ['Authenticator'], preferredMethod: 'Authenticator', canSendRecoveryEmail: false })
    show({ url: '/admin/mfa?account=target' })
    expect((await screen.findByRole('link', { name: 'Open account support' })).getAttribute('href')).toBe('/admin?account=target&action=RevokeSessions')
    expect(screen.getByText(/Email MFA recovery is unavailable/)).toBeTruthy()
  })
  it('protects designated admins and links the operator to their own account settings', async () => {
    vi.mocked(api.getAdministrativeMfaAccount).mockResolvedValue({ ...details, account: { ...account, isApplicationAdministrator: true }, canSendRecoveryEmail: false })
    show({ url: '/admin/mfa?account=target', id: 'target' })
    await screen.findByRole('link', { name: 'Manage your own MFA' })
    expect(screen.queryByRole('link', { name: 'Open account support' })).toBeNull()
    expect(screen.getByText(/Support actions cannot change administrator accounts/)).toBeTruthy()
  })
  it('shows failed reads as unavailable, never as MFA off, and permits an explicit GET retry', async () => {
    vi.mocked(api.getAdministrativeMfaAccount).mockRejectedValueOnce(new Error('Read failed')).mockResolvedValueOnce(details)
    show({ url: '/admin/mfa?account=target' })
    await screen.findByText('Read failed')
    expect(within(detailPanel()).queryByText('Off')).toBeNull()
    fireEvent.click(within(detailPanel()).getByRole('button', { name: 'Retry loading' }))
    await screen.findByRole('link', { name: 'Open account support' })
    expect(api.getAdministrativeMfaAccount).toHaveBeenCalledTimes(2)
  })
  it('hides retained details after access is revoked and disables stale action links on a failed refresh', async () => {
    vi.mocked(api.getAdministrativeMfaAccount).mockResolvedValueOnce(details).mockRejectedValueOnce(new Error('Refresh failed')).mockRejectedValueOnce(new ApiError('Access removed', 403))
    show({ url: '/admin/mfa?account=target' })
    await screen.findByRole('link', { name: 'Open account support' })
    fireEvent.click(within(detailPanel()).getByRole('button', { name: 'Refresh data' }))
    await screen.findByText('Refresh failed')
    expect(within(detailPanel()).getByText(account.email)).toBeTruthy()
    expect(screen.queryByRole('link', { name: 'Open account support' })).toBeNull()
    fireEvent.click(within(detailPanel()).getByRole('button', { name: 'Retry loading' }))
    await screen.findByText('Access removed')
    expect(within(detailPanel()).queryByText(account.email)).toBeNull()
  })
  it('does not publish a late selected-account response after switching accounts', async () => {
    let resolve!: (value: api.AdministrativeMfaAccount) => void
    vi.mocked(api.getAdministrativeMfaAccount).mockImplementationOnce(() => new Promise(done => { resolve = done })).mockResolvedValueOnce({ ...details, account: { ...account, id: 'other', email: 'other@example.test' } })
    vi.mocked(api.getApplicationUsers).mockResolvedValue({ items: [account, { ...account, id: 'other', email: 'other@example.test' }], totalCount: 2, page: 1, pageSize: 20 })
    show({ url: '/admin/mfa?account=target' })
    fireEvent.click(await screen.findByRole('button', { name: 'View MFA for other@example.test' }))
    await waitFor(() => expect(within(detailPanel()).getByText('other@example.test')).toBeTruthy())
    resolve(details)
    await waitFor(() => expect(within(detailPanel()).queryByText(account.email)).toBeNull())
  })
  it('distinguishes corrupt method state from no enrolled methods', async () => {
    vi.mocked(api.getAdministrativeMfaAccount).mockResolvedValue({ ...details, statusAvailable: false, methods: [], preferredMethod: null, canSendRecoveryEmail: false })
    show({ url: '/admin/mfa?account=target' })
    await screen.findByText(/Method status could not be read safely/)
    expect(within(detailPanel()).getAllByText('Unavailable').length).toBe(5)
  })
})
