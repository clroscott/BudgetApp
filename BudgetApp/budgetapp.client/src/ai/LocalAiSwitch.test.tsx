import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import * as api from '../administration/administrationApi'
import { ApiError } from '../api/apiClient'
import { RouterProvider } from '../routing/RouterProvider'
import type { VerificationChallenge } from '../auth/loginVerificationApi'
import { LocalAiSwitch } from './LocalAiSwitch'
import type { LocalAiSettings } from './aiApi'

vi.mock('../administration/administrationApi', () => ({ prepareAdministrativeAction: vi.fn(), resendAdministrativeCode: vi.fn(),
  completeAdministrativeAction: vi.fn(), getAdministrativeResult: vi.fn() }))
const off: LocalAiSettings = { enabled: false, requestedEnabled: false, serverBlocked: false, model: 'qwen3.5:4b', version: 'v1' }
const challenge: VerificationChallenge = { challengeId: 'challenge', delivered: true, method: 'Email', methods: ['Email', 'Authenticator'],
  expiresAtUtc: new Date(Date.now() + 300000).toISOString(), resendAtUtc: new Date(Date.now() - 1000).toISOString(), challengeExpiresAtUtc: new Date(Date.now() + 600000).toISOString() }
function show(settings = off, fresh = true) {
  const onChanged = vi.fn().mockResolvedValue(undefined)
  const tree = (current = settings, isFresh = fresh, key = 'operator') => <RouterProvider><LocalAiSwitch key={key} settings={current} userId="operator" fresh={isFresh} onChanged={onChanged} /></RouterProvider>
  return { ...render(tree()), onChanged, tree }
}
async function verify(turningOn = true) {
  fireEvent.click(screen.getByRole('button', { name: `Turn AI ${turningOn ? 'on' : 'off'}` }))
  fireEvent.change(screen.getByLabelText('Reason'), { target: { value: 'Optional assistance requested.' } })
  fireEvent.change(screen.getByLabelText('Your current password'), { target: { value: 'operator-password' } })
  fireEvent.click(screen.getByRole('button', { name: 'Verify AI setting change' }))
  await screen.findByLabelText('Email verification code')
}
beforeEach(() => {
  vi.resetAllMocks()
  vi.mocked(window.confirm).mockReturnValue(false)
  vi.mocked(api.prepareAdministrativeAction).mockResolvedValue(challenge)
  vi.mocked(api.resendAdministrativeCode).mockResolvedValue(challenge)
  vi.mocked(api.completeAdministrativeAction).mockResolvedValue({ operationId: 'op', outcome: 'Succeeded', message: 'AI setting saved.' })
  vi.mocked(api.getAdministrativeResult).mockResolvedValue({ operationId: 'op', outcome: 'Succeeded', message: 'Recorded AI setting saved.' })
})

describe('installation AI switch', () => {
  it.each([false, true])('requires password, fresh MFA, then explicit confirmation to set enabled=%s', async enabled => {
    const { onChanged } = show({ ...off, enabled: !enabled, requestedEnabled: !enabled })
    await verify(enabled)
    expect(api.prepareAdministrativeAction).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ targetUserId: 'operator',
      action: enabled ? 'EnableLocalAi' : 'DisableLocalAi', version: 'v1', reason: 'Optional assistance requested.', currentPassword: 'operator-password' }))
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
    fireEvent.change(screen.getByLabelText('Email verification code'), { target: { value: '123456' } })
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: `Confirm AI ${enabled ? 'on' : 'off'}` }))
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled() // confirmation declined
    vi.mocked(window.confirm).mockReturnValue(true)
    fireEvent.click(screen.getByRole('button', { name: `Confirm AI ${enabled ? 'on' : 'off'}` }))
    await screen.findByText('AI setting saved.')
    expect(api.completeAdministrativeAction).toHaveBeenCalledExactlyOnceWith(vi.mocked(api.prepareAdministrativeAction).mock.calls[0][0],
      expect.objectContaining({ challengeId: 'challenge', code: '123456' }))
    expect(onChanged).toHaveBeenCalledOnce()
    expect(screen.queryByLabelText('Your current password')).toBeNull()
  })
  it('blocks enabling by server policy but still allows clearing a previously saved on choice', async () => {
    const view = show({ ...off, serverBlocked: true })
    expect((screen.getByRole('button', { name: 'Turn AI on' }) as HTMLButtonElement).disabled).toBe(true)
    view.rerender(view.tree({ ...off, serverBlocked: true, requestedEnabled: true }))
    expect((screen.getByRole('button', { name: 'Turn AI off' }) as HTMLButtonElement).disabled).toBe(false)
  })
  it('disables changes on a stale read and never prepares until the operator asks', () => {
    show(off, false)
    expect((screen.getByRole('button', { name: 'Turn AI on' }) as HTMLButtonElement).disabled).toBe(true)
    expect(api.prepareAdministrativeAction).not.toHaveBeenCalled()
  })
  it('binds method changes to the same setting operation and clears previous proof', async () => {
    show(); await verify()
    const original = vi.mocked(api.prepareAdministrativeAction).mock.calls[0][0]
    vi.mocked(api.prepareAdministrativeAction).mockResolvedValue({ ...challenge, challengeId: 'authenticator', method: 'Authenticator' })
    fireEvent.change(screen.getByLabelText('Email verification code'), { target: { value: '123456' } })
    fireEvent.change(screen.getByLabelText('Your verification method'), { target: { value: 'Authenticator' } })
    await screen.findByLabelText('Authenticator code')
    expect(api.prepareAdministrativeAction).toHaveBeenLastCalledWith({ ...original, verificationMethod: 'Authenticator' })
    expect((screen.getByLabelText('Authenticator code') as HTMLInputElement).value).toBe('')
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
  })
  it('prevents confirming a challenge after another administrator changes the setting', async () => {
    const view = show(); await verify()
    view.rerender(view.tree({ ...off, version: 'changed', requestedEnabled: true, enabled: true }))
    expect(screen.getByRole('alert').textContent).toContain('changed elsewhere')
    expect((screen.getByRole('button', { name: 'Confirm AI on' }) as HTMLButtonElement).disabled).toBe(true)
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
  })
  it('does not silently flip the chosen direction when settings refresh before verification', () => {
    const view = show(); fireEvent.click(screen.getByRole('button', { name: 'Turn AI on' }))
    view.rerender(view.tree({ ...off, enabled: true, requestedEnabled: true, version: 'changed' }))
    expect(screen.getByRole('heading', { name: 'Turn AI on' })).toBeTruthy()
    expect(screen.getByRole('alert').textContent).toContain('changed elsewhere')
    expect((screen.getByRole('button', { name: 'Verify AI setting change' }) as HTMLButtonElement).disabled).toBe(true)
    expect(api.prepareAdministrativeAction).not.toHaveBeenCalled()
  })
  it('retains an uncertain operation and looks up its result without replaying the mutation', async () => {
    vi.mocked(api.completeAdministrativeAction).mockRejectedValue(new ApiError('Connection lost'))
    const { onChanged } = show(); await verify()
    fireEvent.change(screen.getByLabelText('Email verification code'), { target: { value: '123456' } })
    vi.mocked(window.confirm).mockReturnValue(true)
    fireEvent.click(screen.getByRole('button', { name: 'Confirm AI on' }))
    const lookup = await screen.findByRole('button', { name: 'Check recorded result' })
    expect(screen.queryByRole('button', { name: 'Turn AI on' })).toBeNull()
    const operation = vi.mocked(api.prepareAdministrativeAction).mock.calls[0][0].operationId
    fireEvent.click(lookup)
    await screen.findByText('Recorded AI setting saved.')
    expect(api.getAdministrativeResult).toHaveBeenCalledExactlyOnceWith(operation)
    expect(api.completeAdministrativeAction).toHaveBeenCalledTimes(1)
    expect(onChanged).toHaveBeenCalledTimes(1)
  })
  it('does not allow parallel verification or apply a late challenge in a different user context', async () => {
    let resolve!: (value: VerificationChallenge) => void
    vi.mocked(api.prepareAdministrativeAction).mockReturnValue(new Promise(yes => { resolve = yes }))
    const view = show()
    fireEvent.click(screen.getByRole('button', { name: 'Turn AI on' }))
    fireEvent.change(screen.getByLabelText('Reason'), { target: { value: 'Testing local inference.' } })
    fireEvent.change(screen.getByLabelText('Your current password'), { target: { value: 'secret' } })
    const button = screen.getByRole('button', { name: 'Verify AI setting change' })
    fireEvent.click(button); fireEvent.click(button)
    expect(api.prepareAdministrativeAction).toHaveBeenCalledTimes(1)
    view.rerender(view.tree(off, true, 'other-user'))
    await act(async () => resolve(challenge))
    expect(screen.queryByLabelText('Email verification code')).toBeNull()
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
  })
  it('rejects a failed verification cleanly without a mutation or retained password', async () => {
    vi.mocked(api.prepareAdministrativeAction).mockRejectedValue(new ApiError('Password not accepted', 400))
    show()
    fireEvent.click(screen.getByRole('button', { name: 'Turn AI on' }))
    fireEvent.change(screen.getByLabelText('Reason'), { target: { value: 'Testing local inference.' } })
    fireEvent.change(screen.getByLabelText('Your current password'), { target: { value: 'secret' } })
    fireEvent.click(screen.getByRole('button', { name: 'Verify AI setting change' }))
    await screen.findByText('Password not accepted')
    expect(screen.queryByLabelText('Your current password')).toBeNull()
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
  })
  it('keeps an unfinished change protected from accidental navigation', async () => {
    show(); await verify()
    const event = new Event('beforeunload', { cancelable: true }); window.dispatchEvent(event)
    expect(event.defaultPrevented).toBe(true)
    expect(localStorage.length).toBe(0)
    expect(api.completeAdministrativeAction).not.toHaveBeenCalled()
    vi.mocked(window.confirm).mockReturnValue(true)
    fireEvent.click(screen.getByRole('button', { name: 'Cancel change' }))
    await waitFor(() => expect(screen.queryByLabelText('Your current password')).toBeNull())
  })
})
