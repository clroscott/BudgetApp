import { afterEach, describe, expect, it, vi } from 'vitest'
import { getAiSettings, getAiStatus, suggestColumnMapping } from './aiApi'

afterEach(() => vi.unstubAllGlobals())
const valid = { mapping: { dateColumn: 'When', descriptionColumn: 'Who', amountColumn: 'Value', debitColumn: null, creditColumn: null },
  isComplete: true, requiresConfirmation: true, warnings: [] }
describe('AI transport', () => {
  it('uses the scoped server endpoint and only the supplied header request', async () => {
    const fetch = vi.fn().mockResolvedValueOnce(new Response(JSON.stringify({ token: 'csrf' })))
      .mockResolvedValueOnce(new Response(JSON.stringify(valid)))
    vi.stubGlobal('fetch', fetch)
    const controller = new AbortController()
    expect(await suggestColumnMapping('house/hold', 'account', ['When', 'Who', 'Value'], controller.signal)).toEqual(valid)
    expect(fetch).toHaveBeenLastCalledWith('/api/households/house%2Fhold/ai/column-mapping', expect.objectContaining({
      signal: controller.signal, body: JSON.stringify({ accountId: 'account', headers: ['When', 'Who', 'Value'] }),
    }))
  })
  it.each([null, {}, { ...valid, requiresConfirmation: false }, { ...valid, mapping: {} }, { ...valid, warnings: [null] }])('rejects malformed envelopes: %j', async result => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValueOnce(new Response(JSON.stringify({ token: 'csrf' })))
      .mockResolvedValueOnce(new Response(JSON.stringify(result))))
    await expect(suggestColumnMapping('hh', 'account', ['When'], new AbortController().signal)).rejects.toThrow('unusable suggestion')
  })
  it('reads admin status without any inference or write', async () => {
    const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify({ enabled: false, provider: 'Ollama', model: 'qwen3.5:4b', installed: null })))
    vi.stubGlobal('fetch', fetch)
    await getAiStatus()
    expect(fetch).toHaveBeenCalledExactlyOnceWith('/api/admin/ai/status', expect.objectContaining({ credentials: 'include' }))
    expect(fetch.mock.calls[0][1]).not.toHaveProperty('method')
  })
  it.each([null, {}, { enabled: true, provider: 'Ollama', model: 'test', installed: null },
    { enabled: false, provider: 'Ollama', model: 'test', installed: false }])('does not misreport an invalid status as AI off or a missing model: %j', async status => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify(status))))
    await expect(getAiStatus()).rejects.toThrow('could not be read safely')
  })
  it('reads the saved switch without probing the model or sending a write', async () => {
    const settings = { enabled: false, requestedEnabled: true, serverBlocked: true, model: 'qwen3.5:4b', version: 'v1' }
    const fetch = vi.fn().mockResolvedValue(new Response(JSON.stringify(settings)))
    vi.stubGlobal('fetch', fetch)
    const controller = new AbortController()
    expect(await getAiSettings(controller.signal)).toEqual(settings)
    expect(fetch).toHaveBeenCalledExactlyOnceWith('/api/admin/ai/settings', expect.objectContaining({ signal: controller.signal, credentials: 'include' }))
  })
  it('rejects contradictory saved settings instead of displaying an inaccurate enabled state', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue(new Response(JSON.stringify({ enabled: true, requestedEnabled: false, serverBlocked: false, model: 'test', version: 'v1' }))))
    await expect(getAiSettings()).rejects.toThrow('could not be read safely')
  })
})
