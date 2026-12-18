import { afterEach, describe, expect, it, vi } from 'vitest'
import { ApiError, apiGet, apiPost } from './apiClient'

afterEach(() => vi.unstubAllGlobals())
describe('read cancellation transport', () => {
  it('passes the read signal and credentials through without fetching an antiforgery token', async () => {
    const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify({ count: 2 }), { status: 200 }))
    vi.stubGlobal('fetch', fetch)
    const controller = new AbortController()
    expect(await apiGet('/api/test-read', controller.signal)).toEqual({ count: 2 })
    expect(fetch).toHaveBeenCalledExactlyOnceWith('/api/test-read', expect.objectContaining({ signal: controller.signal, credentials: 'include' }))
  })
  it('preserves an abort instead of reporting it as a connection failure', async () => {
    const aborted = new DOMException('Obsolete read', 'AbortError')
    vi.stubGlobal('fetch', vi.fn().mockRejectedValue(aborted))
    const controller = new AbortController()
    controller.abort()
    await expect(apiGet('/api/test-read', controller.signal)).rejects.toBe(aborted)
  })
  it('still reports genuine connection failures and HTTP errors', async () => {
    const fetch = vi.fn().mockRejectedValueOnce(new TypeError('Offline')).mockResolvedValueOnce(
      new Response(JSON.stringify({ detail: 'Access denied' }), { status: 403 }))
    vi.stubGlobal('fetch', fetch)
    await expect(apiGet('/api/test-read')).rejects.toThrow('Unable to connect')
    await expect(apiGet('/api/test-read')).rejects.toEqual(new ApiError('Access denied', 403))
  })
})

describe('opt-in cancellation for read-like POSTs', () => {
  it('passes cancellation through antiforgery and suggestion requests with CSRF and credentials', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify({ token: 'csrf' })))
      .mockResolvedValueOnce(new Response(JSON.stringify({ ok: true })))
    vi.stubGlobal('fetch', fetch)
    const controller = new AbortController()
    expect(await apiPost('/api/suggestion', { headers: ['Date'] }, controller.signal)).toEqual({ ok: true })
    expect(fetch).toHaveBeenNthCalledWith(1, '/api/auth/antiforgery', expect.objectContaining({ signal: controller.signal, credentials: 'include' }))
    expect(fetch).toHaveBeenNthCalledWith(2, '/api/suggestion', expect.objectContaining({ signal: controller.signal, credentials: 'include',
      headers: expect.objectContaining({ 'X-XSRF-TOKEN': 'csrf' }), body: JSON.stringify({ headers: ['Date'] }) }))
  })
  it('does not start the POST if cancellation occurs while acquiring the token', async () => {
    const controller = new AbortController()
    const fetch = vi.fn().mockImplementation(async () => {
      controller.abort()
      return new Response(JSON.stringify({ token: 'csrf' }))
    })
    vi.stubGlobal('fetch', fetch)
    await expect(apiPost('/api/suggestion', {}, controller.signal)).rejects.toHaveProperty('name', 'AbortError')
    expect(fetch).toHaveBeenCalledTimes(1)
  })
  it('leaves ordinary writes uncancelled and does not retry them', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify({ token: 'csrf' })))
      .mockRejectedValueOnce(new TypeError('Offline'))
    vi.stubGlobal('fetch', fetch)
    await expect(apiPost('/api/normal-write', {})).rejects.toThrow('Unable to connect')
    expect(fetch).toHaveBeenCalledTimes(2)
    expect(fetch.mock.calls[1][1]).not.toHaveProperty('signal')
  })
})
