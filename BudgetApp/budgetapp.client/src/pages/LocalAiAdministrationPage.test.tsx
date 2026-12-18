import { act, fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { getAiSettings, getAiStatus, type AiModelStatus } from '../ai/aiApi'
import { ApiError } from '../api/apiClient'
import { AuthContext } from '../auth/authContext'
import { RouterProvider } from '../routing/RouterProvider'
import { authFixture } from '../test/fixtures'
import { LocalAiAdministrationPage } from './LocalAiAdministrationPage'

vi.mock('../ai/aiApi', () => ({ getAiStatus: vi.fn(), getAiSettings: vi.fn() }))
const off: AiModelStatus = { enabled: false, provider: 'Ollama', model: 'qwen3.5:4b', installed: null }
function show(admin = true, mfa = true) {
  window.history.replaceState(null, '', '/admin/ai')
  const auth = authFixture(); auth.user = { ...auth.user!, isApplicationAdministrator: admin, loginVerificationEnabled: mfa }
  const tree = (id = auth.user!.id) => <RouterProvider><AuthContext.Provider value={{ ...auth, user: { ...auth.user!, id } }}><LocalAiAdministrationPage /></AuthContext.Provider></RouterProvider>
  return { ...render(tree()), tree }
}
beforeEach(() => {
  vi.resetAllMocks(); vi.mocked(getAiStatus).mockResolvedValue(off)
  vi.mocked(getAiSettings).mockResolvedValue({ enabled: false, requestedEnabled: false, serverBlocked: false, model: 'qwen3.5:4b', version: 'initial' })
})
const statusPanel = () => within(screen.getByRole('region', { name: 'Local AI status' }))
describe('local AI administration', () => {
  it.each([[false, true], [true, false]])('does not read privileged data without admin and MFA (%s / %s)', (admin, mfa) => {
    show(admin, mfa); expect(screen.getByRole('alert').textContent).toContain('required')
    expect(getAiStatus).not.toHaveBeenCalled()
    expect(getAiSettings).not.toHaveBeenCalled()
  })
  it('shows off without claiming the model is missing and offers a separate guarded control', async () => {
    show(); await statusPanel().findByText('Off')
    expect(screen.getByText('Not checked while AI is off')).toBeTruthy()
    expect(await screen.findByRole('button', { name: 'Turn AI on' })).toBeTruthy()
    expect(screen.getByRole('link', { name: 'Local AI' }).getAttribute('aria-current')).toBe('page')
    expect(screen.queryByRole('switch')).toBeNull()
    expect(getAiStatus).toHaveBeenCalledExactlyOnceWith(expect.any(AbortSignal))
  })
  it('can refresh installation status and never runs inference', async () => {
    vi.mocked(getAiStatus).mockResolvedValueOnce(off).mockResolvedValue({ ...off, enabled: true, installed: true })
    show(); fireEvent.click(await statusPanel().findByRole('button', { name: 'Refresh data' }))
    await screen.findByText('Enabled'); expect(screen.getByText('Yes')).toBeTruthy()
    expect(getAiStatus).toHaveBeenCalledTimes(2)
  })
  it('explains both AI payloads and identifies the app server as the local host', async () => {
    show(); await statusPanel().findByText('Off')
    fireEvent.click(screen.getByText('What AI can access'))
    expect(screen.getByText(/Search sends the request you type/).textContent).toContain('category names/IDs/types, selected currency and reference date')
    expect(screen.getByText(/Anything typed into the search request is sent/)).toBeTruthy()
    expect(screen.getByText(/not automatically on each user's computer/)).toBeTruthy()
    expect(screen.queryByText(/Only column names are sent/)).toBeNull()
  })
  it('marks stale data on a failed refresh and removes it when access is revoked', async () => {
    show(); await statusPanel().findByText('Off')
    vi.mocked(getAiStatus).mockRejectedValueOnce(new ApiError('AI unavailable', 503))
    fireEvent.click(statusPanel().getByRole('button', { name: 'Refresh data' }))
    await screen.findByText('AI unavailable'); expect(statusPanel().getByText('Off')).toBeTruthy()
    vi.mocked(getAiStatus).mockRejectedValueOnce(new ApiError('Access revoked', 403))
    fireEvent.click(screen.getByRole('button', { name: 'Retry loading' }))
    await screen.findByText('Access revoked'); expect(statusPanel().queryByText('Off')).toBeNull()
  })
  it('does not reuse privileged status after changing user', async () => {
    let resolve!: (status: AiModelStatus) => void
    vi.mocked(getAiStatus).mockReturnValueOnce(new Promise(yes => { resolve = yes }))
    const view = show(); const signal = vi.mocked(getAiStatus).mock.calls[0][0]!
    view.rerender(view.tree('new-user')); expect(signal.aborted).toBe(true)
    await act(async () => resolve({ ...off, model: 'OLD-MODEL' }))
    await statusPanel().findByText('qwen3.5:4b'); expect(screen.queryByText('OLD-MODEL')).toBeNull()
  })
  it('keeps the off control usable when the model probe fails', async () => {
    vi.mocked(getAiStatus).mockRejectedValue(new ApiError('Ollama unavailable', 503))
    vi.mocked(getAiSettings).mockResolvedValue({ enabled: true, requestedEnabled: true, serverBlocked: false, model: 'qwen3.5:4b', version: 'v2' })
    show(); await screen.findByText('Ollama unavailable')
    expect((await screen.findByRole('button', { name: 'Turn AI off' }) as HTMLButtonElement).disabled).toBe(false)
  })
})
