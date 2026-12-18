import { act, fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/apiClient'
import { createDefaultFilters } from '../transactions/transactionFilters'
import { AiTransactionSearchBar } from './AiTransactionSearchBar'
import { suggestedSearchFilters } from './transactionSearchSuggestion'
import { suggestTransactionSearch, type AiSearchSuggestion } from './aiApi'

vi.mock('./aiApi', async original => ({ ...await original<typeof import('./aiApi')>(), suggestTransactionSearch: vi.fn() }))
const categories = [{ id: 'groceries', name: 'Groceries', type: 'Expense' as const, isActive: true, displayOrder: 0, children: [] }]
const base = { ...createDefaultFilters(), accountId: 'private-account', budgetInclusion: 'Personal', currency: 'CAD', spendingOnly: true }
const suggestion: AiSearchSuggestion = { fromDate: '2026-09-01', toDate: '2026-09-30', categoryId: 'groceries', categoryType: 'Expense',
  uncategorizedOnly: false, description: null, minAmount: '50', maxAmount: null, minAmountExclusive: true, maxAmountExclusive: false, requiresConfirmation: true }
function show() {
  const onApply = vi.fn().mockReturnValue(true)
  const tree = (filters = base, disabled = false, householdId = 'household-a') => <AiTransactionSearchBar householdId={householdId} filters={filters} categories={categories}
    accounts={[{ id: 'private-account', name: 'My chequing' }]} disabled={disabled} onApply={onApply} />
  return { ...render(tree()), tree, onApply }
}
function request() {
  fireEvent.change(screen.getByLabelText('Describe the transactions you want'), { target: { value: 'Groceries over $50 last month' } })
  fireEvent.click(screen.getByRole('button', { name: 'Preview filters' }))
}
beforeEach(() => { vi.clearAllMocks(); vi.mocked(suggestTransactionSearch).mockResolvedValue(suggestion) })
describe('separate AI search bar', () => {
  it('does not call AI while typing and never searches until the preview is explicitly accepted', async () => {
    const { onApply } = show()
    expect(suggestTransactionSearch).not.toHaveBeenCalled()
    request()
    await screen.findByRole('heading', { name: 'Suggested filters' })
    expect(onApply).not.toHaveBeenCalled()
    expect(suggestTransactionSearch).toHaveBeenCalledExactlyOnceWith('household-a', 'Groceries over $50 last month', 'CAD', expect.any(AbortSignal))
    fireEvent.click(screen.getByRole('button', { name: 'Use these filters' }))
    expect(onApply).toHaveBeenCalledExactlyOnceWith(expect.objectContaining({ accountId: 'private-account', budgetInclusion: 'Personal', currency: 'CAD', spendingOnly: true,
      dateMode: 'range', fromDate: '2026-09-01', toDate: '2026-09-30', categoryId: 'groceries', minAmount: '50', minAmountExclusive: true, maxAmount: '' }))
  })
  it('keeps a preview when the existing unsaved-change guard declines applying it', async () => {
    const { onApply } = show(); onApply.mockReturnValue(false)
    request(); fireEvent.click(await screen.findByRole('button', { name: 'Use these filters' }))
    expect(screen.getByRole('heading', { name: 'Suggested filters' })).toBeTruthy()
  })
  it('shows retained account, budget, currency and spending restrictions without sending account details to AI', async () => {
    show(); request()
    await screen.findByRole('heading', { name: 'Kept from regular filters' })
    expect(screen.getByText('My chequing')).toBeTruthy()
    expect(screen.getByText('My personal budget')).toBeTruthy()
    expect(screen.getByText('CAD', { selector: 'dd' })).toBeTruthy()
    expect(screen.getByText('Spending only', { selector: 'dd' })).toBeTruthy()
    expect(screen.getByText(/even those not mentioned/)).toBeTruthy()
    expect(suggestTransactionSearch).toHaveBeenCalledExactlyOnceWith('household-a', 'Groceries over $50 last month', 'CAD', expect.any(AbortSignal))
  })
  it('shows a full subcategory path when child names are repeated', async () => {
    const roots = [
      { ...categories[0], id: 'food', name: 'Food', children: [{ ...categories[0], id: 'food-other', name: 'Other' }] },
      { ...categories[0], id: 'shopping', name: 'Shopping', children: [{ ...categories[0], id: 'shopping-other', name: 'Other' }] },
    ]
    vi.mocked(suggestTransactionSearch).mockResolvedValue({ ...suggestion, categoryId: 'shopping-other' })
    render(<AiTransactionSearchBar householdId="household-a" filters={base} categories={roots} accounts={[]} disabled={false} onApply={vi.fn()} />)
    request()
    expect(await screen.findByText('Shopping → Other · Expense')).toBeTruthy()
  })
  it('blocks a contradictory Spending only / Income preview instead of applying an empty search', async () => {
    const { onApply } = show()
    vi.mocked(suggestTransactionSearch).mockResolvedValue({ ...suggestion, categoryId: null, categoryType: 'Income' })
    request()
    expect((await screen.findByRole('alert')).textContent).toContain('Spending only excludes Income')
    const use = screen.getByRole('button', { name: 'Use these filters' }) as HTMLButtonElement
    expect(use.disabled).toBe(true); fireEvent.click(use); expect(onApply).not.toHaveBeenCalled()
  })
  it('shows unrestricted retained choices honestly and still requires explicit acceptance', async () => {
    const view = show(); view.rerender(view.tree({ ...base, accountId: '', currency: '', budgetInclusion: '', spendingOnly: false }))
    vi.mocked(suggestTransactionSearch).mockResolvedValue({ ...suggestion, minAmount: null, minAmountExclusive: false })
    request(); await screen.findByRole('heading', { name: 'Kept from regular filters' })
    expect(screen.getByText('All visible accounts')).toBeTruthy(); expect(screen.getByText('All currencies')).toBeTruthy()
    expect(screen.getByText('All visible transactions')).toBeTruthy(); expect(screen.getByText('All types')).toBeTruthy()
    expect(view.onApply).not.toHaveBeenCalled()
  })
  it('discards a preview when the category catalog changes', async () => {
    const view = show(); request(); await screen.findByRole('heading', { name: 'Suggested filters' })
    view.rerender(<AiTransactionSearchBar householdId="household-a" filters={base} categories={[{ ...categories[0], name: 'Renamed' }]} accounts={[]}
      disabled={false} onApply={view.onApply} />)
    expect(screen.queryByRole('heading', { name: 'Suggested filters' })).toBeNull()
    expect(within(screen.getByRole('region', { name: 'Search in plain language' })).getByLabelText('Describe the transactions you want').getAttribute('value')).toBe('')
  })
  it('can discard a preview without changing ordinary filters', async () => {
    const { onApply } = show(); request()
    fireEvent.click(await screen.findByRole('button', { name: 'Discard preview' }))
    expect(onApply).not.toHaveBeenCalled()
    expect(screen.queryByRole('heading', { name: 'Suggested filters' })).toBeNull()
  })
  it.each(['manual', 'household', 'disabled'])('aborts and ignores a late result after a %s context change', async change => {
    let resolve!: (value: AiSearchSuggestion) => void
    vi.mocked(suggestTransactionSearch).mockReturnValue(new Promise(yes => { resolve = yes }))
    const view = show(); request()
    const signal = vi.mocked(suggestTransactionSearch).mock.calls[0][3]
    view.rerender(change === 'manual' ? view.tree({ ...base, description: 'new manual filter' }) : change === 'household' ? view.tree(base, false, 'other-household') : view.tree(base, true))
    expect(signal.aborted).toBe(true)
    await act(async () => resolve(suggestion))
    expect(screen.queryByRole('heading', { name: 'Suggested filters' })).toBeNull()
    expect(view.onApply).not.toHaveBeenCalled()
  })
  it('cancels without retrying or applying', async () => {
    let resolve!: (value: AiSearchSuggestion) => void
    vi.mocked(suggestTransactionSearch).mockReturnValue(new Promise(yes => { resolve = yes }))
    const { onApply } = show(); request()
    fireEvent.click(screen.getByRole('button', { name: 'Cancel AI' }))
    expect(vi.mocked(suggestTransactionSearch).mock.calls[0][3].aborted).toBe(true)
    await act(async () => resolve(suggestion))
    expect(onApply).not.toHaveBeenCalled(); expect(suggestTransactionSearch).toHaveBeenCalledTimes(1)
  })
  it.each([503, 429, 504, 502])('leaves regular search unchanged for failure %i', async status => {
    vi.mocked(suggestTransactionSearch).mockRejectedValue(new ApiError('PRIVATE MODEL BODY', status))
    const { onApply } = show(); request()
    expect((await screen.findByRole('alert')).textContent).not.toContain('PRIVATE')
    expect(onApply).not.toHaveBeenCalled(); expect(suggestTransactionSearch).toHaveBeenCalledTimes(1)
  })
  it('requires a valid representable proposal and currency for money comparisons', () => {
    expect(() => suggestedSearchFilters({ ...suggestion, categoryId: 'other-household-id' }, base, categories)).toThrow()
    expect(() => suggestedSearchFilters({ ...suggestion, minAmount: 'NaN' }, base, categories)).toThrow()
    expect(() => suggestedSearchFilters(suggestion, { ...base, currency: '' }, categories)).toThrow(/currency/)
    expect(() => suggestedSearchFilters({ ...suggestion, toDate: null }, base, categories)).toThrow(/incomplete/)
    expect(() => suggestedSearchFilters({ ...suggestion, minAmount: '50', maxAmount: '50', minAmountExclusive: true }, base, categories)).toThrow(/empty/)
  })
})
