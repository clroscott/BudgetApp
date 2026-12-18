import { describe, expect, it } from 'vitest'
import { buildTransactionQuery, createDefaultFilters, createInitialFilters, filterIntentKey, storedFilterIntent } from './transactionFilters'
import { transactionFilterLocation, readTransactionLocation } from './transactionLocation'
import { transactionFilterKey } from './reportContext'

describe('shared transaction filter intent', () => {
  it('round-trips exact signed amount strings and strict limits through URLs, pagination and saved intent', () => {
    const filters = { ...createDefaultFilters(), dateMode: 'all' as const, minAmount: '50.0001', maxAmount: '99999999999999.9999', minAmountExclusive: true }
    const query = buildTransactionQuery(filters, 2)
    const url = transactionFilterLocation(filters, 2, null)
    const restored = readTransactionLocation(url.slice(url.indexOf('?')))
    expect(restored.query).toMatchObject(query)
    expect(createInitialFilters(url.slice(url.indexOf('?'))).maxAmount).toBe('99999999999999.9999')
    expect(storedFilterIntent(filters).minAmountExclusive).toBe(true)
    expect(transactionFilterKey(query)).not.toBe(transactionFilterKey({ ...query, minAmount: undefined, minAmountExclusive: undefined }))
  })
  it.each(['NaN', '1e3', '1,000', '50.00001', '100000000000000'])('rejects unsupported amount notation: %s', minAmount => {
    expect(() => buildTransactionQuery({ ...createDefaultFilters(), minAmount }, 1)).toThrow()
  })
  it('handles equality, strict endpoints and negative amounts without rounding', () => {
    const filters = { ...createDefaultFilters(), minAmount: '-50.0001', maxAmount: '-50.0000', minAmountExclusive: true }
    expect(buildTransactionQuery(filters, 1).minAmount).toBe('-50.0001')
    expect(() => buildTransactionQuery({ ...filters, minAmount: '-50.0000' }, 1)).toThrow(/empty/)
    expect(() => buildTransactionQuery({ ...filters, minAmount: '' }, 1)).toThrow(/strict/)
    expect(buildTransactionQuery({ ...filters, minAmount: '-50', maxAmount: '-50', minAmountExclusive: false }, 1)).toBeTruthy()
  })
  it('keeps a rolling period rolling instead of persisting today’s resolved dates', () => {
    const filters = storedFilterIntent(createDefaultFilters(new Date(2026, 0, 30)))
    expect(filters.dateMode).toBe('pastDays')
    expect(filters.pastDays).toBe('30')
    expect(filters.fromDate).toBe('')
    expect(buildTransactionQuery(filters, 1, new Date(2026, 0, 30))).toMatchObject({ fromDate: '2026-01-01', toDate: '2026-01-30' })
    expect(buildTransactionQuery(filters, 1, new Date(2026, 1, 1))).toMatchObject({ fromDate: '2026-01-03', toDate: '2026-02-01' })
  })
  it.each([['2024-02', '2024-02-29'], ['0004-02', '0004-02-29'], ['9999-12', '9999-12-31']])('keeps a fixed month %s, including leap years and small years', (month, end) => {
    const filters = { ...createDefaultFilters(), dateMode: 'specificMonth' as const, specificMonth: month }
    expect(buildTransactionQuery(storedFilterIntent(filters), 1)).toMatchObject({ fromDate: `${month}-01`, toDate: end })
  })
  it('stores every supported search choice but no page or annual-report origin', () => {
    const filters = { ...createDefaultFilters(), accountId: 'a', categoryType: 'Expense' as const,
      categoryId: 'root', subcategoryId: 'child', description: ' rent ', budgetInclusion: 'PersonalAndHousehold',
      currency: 'CAD', spendingOnly: true, dateMode: 'range' as const, fromDate: '2026-02-01', toDate: '2026-03-01' }
    expect(buildTransactionQuery(storedFilterIntent(filters), 1)).toEqual({ accountId: 'a', categoryType: 'Expense',
      categoryId: 'child', uncategorizedOnly: undefined, description: 'rent', budgetInclusion: 'PersonalAndHousehold',
      currency: 'CAD', spendingOnly: true, page: 1, fromDate: '2026-02-01', toDate: '2026-03-01' })
    expect(Object.keys(storedFilterIntent(filters))).not.toContain('page')
    expect(Object.keys(storedFilterIntent(filters))).not.toContain('report')
  })
  it('distinguishes fixed versus rolling dates even if they currently match', () => {
    const rolling = createDefaultFilters(new Date(2026, 0, 30))
    const fixed = { ...rolling, dateMode: 'range' as const }
    expect(filterIntentKey(rolling)).not.toBe(filterIntentKey(fixed))
    expect(filterIntentKey({ ...rolling, specificDate: '2020-01-01' })).toBe(filterIntentKey(rolling))
    const { accountId, ...rest } = rolling
    expect(filterIntentKey({ ...rest, accountId })).toBe(filterIntentKey(rolling))
  })
  it.each(['2026-02-30', '2026-13-01', '0000-01-01', 'not-a-date'])('rejects malformed dates: %s', date => {
    expect(() => buildTransactionQuery({ ...createDefaultFilters(), dateMode: 'specificDate', specificDate: date }, 1)).toThrow()
  })
})
