import { act, fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiError } from '../api/apiClient'
import type { ImportProfileInspection } from '../imports/importProfileApi'
import { AiColumnMappingPanel } from './AiColumnMappingPanel'
import { mappingProblems, suggestColumnMapping, type AiMappingSuggestion } from './aiApi'

vi.mock('./aiApi', async original => ({ ...await original<typeof import('./aiApi')>(), suggestColumnMapping: vi.fn() }))
const headers = ['When', 'Merchant', 'Paid', 'Received', 'Balance', 'Amount']
const inspection: ImportProfileInspection = { headers, previewRows: [['2026-10-01', 'PRIVATE SAMPLE', '12.34', '', '900', '-12.34']],
  matchedProfile: null, suggestedProfile: null, previewRowNumbers: [17], selectedWorksheetId: 'sheet-a' }
const suggestion: AiMappingSuggestion = { mapping: { dateColumn: 'When', descriptionColumn: 'Merchant',
  amountColumn: null, debitColumn: 'Paid', creditColumn: 'Received' }, isComplete: true, requiresConfirmation: true,
  warnings: [{ code: 'ReviewRequired', message: 'Check these columns before use.' }] }
function show() {
  const onApply = vi.fn()
  const tree = (key = 'first') => <AiColumnMappingPanel key={key} householdId="household-a" accountId="account-a" inspection={inspection} onApply={onApply} />
  return { ...render(tree()), onApply, tree }
}
beforeEach(() => { vi.clearAllMocks(); vi.mocked(suggestColumnMapping).mockResolvedValue(structuredClone(suggestion)) })

describe('optional local AI mapping', () => {
  it('does not call AI until asked and sends headers only, never preview values', async () => {
    const { onApply } = show()
    expect(suggestColumnMapping).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    await screen.findByText('Check the suggestion')
    expect(suggestColumnMapping).toHaveBeenCalledExactlyOnceWith('household-a', 'account-a', headers, expect.any(AbortSignal))
    expect(onApply).not.toHaveBeenCalled()
    expect(screen.getByRole('rowheader', { name: '17' })).toBeTruthy()
    expect(within(screen.getByRole('region', { name: 'Suggested mapping preview' })).getByText('PRIVATE SAMPLE')).toBeTruthy()
    expect(screen.getByText(/not converted/)).toBeTruthy()
    fireEvent.click(screen.getByRole('button', { name: 'Use these mappings' }))
    expect(onApply).toHaveBeenCalledExactlyOnceWith(suggestion.mapping)
    expect(screen.queryByText('Check the suggestion')).toBeNull()
    expect(screen.getByRole('status').textContent).toContain('Copied')
  })
  it('lets the user correct a partial suggestion, without trusting isComplete', async () => {
    vi.mocked(suggestColumnMapping).mockResolvedValue({ ...suggestion, mapping: { ...suggestion.mapping, dateColumn: null } })
    const { onApply } = show()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    const apply = await screen.findByRole('button', { name: 'Use these mappings' }) as HTMLButtonElement
    expect(apply.disabled).toBe(true)
    fireEvent.change(screen.getByLabelText('Suggested date'), { target: { value: 'When' } })
    expect(apply.disabled).toBe(false)
    expect(onApply).not.toHaveBeenCalled()
    fireEvent.click(apply)
    expect(onApply).toHaveBeenCalledWith(suggestion.mapping)
  })
  it('switches between combined and split amount modes explicitly and rejects balance/duplicate columns', async () => {
    show(); fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    await screen.findByText('Check the suggestion')
    const apply = screen.getByRole('button', { name: 'Use these mappings' }) as HTMLButtonElement
    fireEvent.change(screen.getByLabelText('Suggested amount'), { target: { value: 'Amount' } })
    expect((screen.getByLabelText('Suggested debit / spending') as HTMLSelectElement).value).toBe('')
    expect((screen.getByLabelText('Suggested credit / money in') as HTMLSelectElement).value).toBe('')
    fireEvent.change(screen.getByLabelText('Suggested debit / spending'), { target: { value: 'Balance' } })
    expect((screen.getByLabelText('Suggested amount') as HTMLSelectElement).value).toBe('')
    expect(apply.disabled).toBe(true)
    expect(screen.getByText('A balance column is not a transaction amount.')).toBeTruthy()
    fireEvent.change(screen.getByLabelText('Suggested debit / spending'), { target: { value: 'Merchant' } })
    expect(apply.disabled).toBe(true)
    expect(screen.getByText('Use each column only once.')).toBeTruthy()
  })
  it('does not silently accept unknown columns or contradictory output', () => {
    expect(mappingProblems({ ...suggestion.mapping, dateColumn: 'invented' }, headers)).toContain('Choose only columns in this file.')
    expect(mappingProblems({ ...suggestion.mapping, amountColumn: 'Amount' }, headers)).toContain('Use Amount OR Debit/Credit, not both.')
    expect(mappingProblems({ ...suggestion.mapping, debitColumn: null, creditColumn: null }, headers)).toContain('Choose an amount, debit or credit column.')
  })
  it('cancels a pending request, prevents concurrent requests and ignores a late success', async () => {
    let resolve!: (value: AiMappingSuggestion) => void
    vi.mocked(suggestColumnMapping).mockReturnValue(new Promise(yes => { resolve = yes }))
    const { onApply } = show()
    const button = screen.getByRole('button', { name: 'Suggest mapping with AI' })
    fireEvent.click(button); fireEvent.click(button)
    expect(suggestColumnMapping).toHaveBeenCalledTimes(1)
    const signal = vi.mocked(suggestColumnMapping).mock.calls[0][3]
    fireEvent.click(screen.getByRole('button', { name: 'Cancel AI' }))
    expect(signal.aborted).toBe(true)
    await act(async () => resolve(suggestion))
    expect(screen.queryByText('Check the suggestion')).toBeNull()
    expect(onApply).not.toHaveBeenCalled()
    expect(screen.getByRole('status').textContent).toContain('Nothing was changed')
  })
  it('drops suggestions and aborts when the owning context changes or unmounts', async () => {
    let resolve!: (value: AiMappingSuggestion) => void
    vi.mocked(suggestColumnMapping).mockReturnValue(new Promise(yes => { resolve = yes }))
    const view = show()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    const signal = vi.mocked(suggestColumnMapping).mock.calls[0][3]
    view.rerender(view.tree('second'))
    expect(signal.aborted).toBe(true)
    await act(async () => resolve(suggestion))
    expect(screen.queryByText('Check the suggestion')).toBeNull()
    expect(view.onApply).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    const nextSignal = vi.mocked(suggestColumnMapping).mock.calls[1][3]
    view.unmount(); expect(nextSignal.aborted).toBe(true)
  })
  it('can discard a finished proposal and retry without applying it', async () => {
    const { onApply } = show()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Keep manual mapping' }))
    expect(onApply).not.toHaveBeenCalled()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    await screen.findByText('Check the suggestion')
    expect(suggestColumnMapping).toHaveBeenCalledTimes(2)
  })
  it.each([503, 429, 504, 502, 400, 403, 0])('keeps manual work untouched after failure %i, with no automatic retry', async status => {
    vi.mocked(suggestColumnMapping).mockRejectedValue(new ApiError('PRIVATE PROVIDER RESPONSE', status))
    const { onApply } = show()
    fireEvent.click(screen.getByRole('button', { name: 'Suggest mapping with AI' }))
    await waitFor(() => expect(screen.getByRole('status').textContent).not.toContain('Working locally'))
    expect(screen.getByRole('status').textContent).not.toContain('PRIVATE')
    expect(onApply).not.toHaveBeenCalled()
    expect(suggestColumnMapping).toHaveBeenCalledTimes(1)
    expect((screen.getByRole('button', { name: 'Suggest mapping with AI' }) as HTMLButtonElement).disabled).toBe(false)
  })
})
