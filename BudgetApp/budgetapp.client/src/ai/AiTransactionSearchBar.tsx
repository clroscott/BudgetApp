import { useEffect, useId, useRef, useState, type FormEvent } from 'react'
import { ApiError } from '../api/apiClient'
import type { AccountItem } from '../accounts/accountApi'
import type { CategoryItem } from '../categories/categoryApi'
import { uncategorizedFilterValue, type TransactionFilters } from '../transactions/transactionFilters'
import { suggestTransactionSearch } from './aiApi'
import { suggestedSearchFilters } from './transactionSearchSuggestion'

interface Props {
  householdId: string; filters: TransactionFilters; categories: CategoryItem[]; disabled: boolean
  accounts: Pick<AccountItem, 'id' | 'name'>[]
  onApply: (filters: TransactionFilters) => boolean
}
export function AiTransactionSearchBar(props: Props) {
  return <SearchBar key={JSON.stringify([props.householdId, props.filters, props.disabled, props.categories])} {...props} />
}
function SearchBar({ householdId, filters, categories, accounts, disabled, onApply }: Props) {
  const id = useId()
  const [query, setQuery] = useState('')
  const [busy, setBusy] = useState(false)
  const [proposed, setProposed] = useState<TransactionFilters | null>(null)
  const [message, setMessage] = useState('')
  const [error, setError] = useState('')
  const controller = useRef<AbortController | null>(null)
  const sequence = useRef(0)
  const queryInput = useRef<HTMLInputElement | null>(null)
  useEffect(() => () => { sequence.current++; controller.current?.abort() }, [])
  useEffect(() => {
    if (!busy && message === 'Cancelled. Your regular filters are unchanged.') queryInput.current?.focus()
  }, [busy, message])
  const cancel = () => { sequence.current++; controller.current?.abort(); controller.current = null; setBusy(false); setProposed(null); setMessage('Cancelled. Your regular filters are unchanged.'); setError('') }
  const preview = async (event: FormEvent) => {
    event.preventDefault()
    if (disabled || controller.current || !query.trim()) return
    const request = new AbortController(); controller.current = request
    const attempt = ++sequence.current
    setBusy(true); setProposed(null); setMessage(''); setError('')
    try {
      const result = await suggestTransactionSearch(householdId, query.trim(), filters.currency, request.signal)
      if (attempt !== sequence.current || request.signal.aborted) return
      setProposed(suggestedSearchFilters(result, filters, categories)); setMessage('Preview ready. Current results have not changed.')
    } catch (failure) {
      if (attempt !== sequence.current || request.signal.aborted) return
      const status = failure instanceof ApiError ? failure.status : 0
      setError(status === 400 && failure instanceof ApiError ? failure.message :
        status === 503 ? 'AI is off or unavailable. Regular search is still available.' : status === 429 ? 'AI is busy or its request limit was reached. Try later or use regular filters.' :
          status === 504 ? 'AI took too long. Try again when ready, or use regular filters.' : [401, 403, 404].includes(status) ? 'Access changed. Reload before continuing.' :
            'AI could not create usable filters. Your regular search is unchanged.')
    } finally { if (attempt === sequence.current) { controller.current = null; setBusy(false) } }
  }
  const parent = categories.find(root => root.id === proposed?.categoryId)
  const child = parent?.children.find(item => item.id === proposed?.subcategoryId)
  const category = proposed?.categoryId === uncategorizedFilterValue ? 'Uncategorized only' : child ? `${parent!.name} → ${child.name}` :
    parent ? `${parent.name}${parent.children.length ? ' (including subcategories)' : ''}` : 'All categories'
  const inclusion = filters.budgetInclusion === 'PersonalAndHousehold' ? 'Personal + Household' :
    filters.budgetInclusion === 'Personal' ? 'My personal budget' : filters.budgetInclusion === 'Household' ? 'Household budget' :
      filters.budgetInclusion === 'NotIncluded' ? 'Not included in my budgets' : 'All visible transactions'
  const spendingConflict = filters.spendingOnly && proposed?.categoryType && proposed.categoryType !== 'Expense'
  return <section className="transaction-ai-search" aria-labelledby={`${id}-title`}>
    <div className="transaction-ai-heading"><h2 id={`${id}-title`}>Search in plain language</h2><span>Optional · local AI</span></div>
    <form onSubmit={event => void preview(event)}>
      <label htmlFor={`${id}-query`}>Describe the transactions you want</label>
      <div className="transaction-ai-input"><input ref={queryInput} id={`${id}-query`} maxLength={500} value={query} disabled={disabled || busy}
        placeholder={filters.currency ? 'Groceries over $50 last month' : 'Groceries last month'} autoComplete="off"
        onChange={event => { setQuery(event.target.value); setProposed(null); setMessage(''); setError('') }} />
        <button className="secondary-button" type="submit" disabled={disabled || busy || !query.trim()}>{busy ? 'Preparing preview…' : 'Preview filters'}</button>
        {busy && <button className="text-button" type="button" onClick={cancel}>Cancel AI</button>}
      </div>
    </form>
    <p className="field-help">Your request and category names go to AI on the app server—not transaction rows. Review before applying.</p>
    {!filters.currency && <p className="field-help">For amount searches, select a currency in the regular controls first.</p>}
    {message && <p role="status">{message}</p>}
    {error && <p role="alert">{error}</p>}
    {proposed && <div className="transaction-ai-proposal">
      <h3>Suggested filters</h3>
      <dl><div><dt>Dates</dt><dd>{proposed.dateMode === 'all' ? 'All dates' : `${proposed.fromDate} – ${proposed.toDate}`}</dd></div>
        <div><dt>Category</dt><dd>{category}{proposed.categoryType && ` · ${proposed.categoryType}`}</dd></div>
        <div><dt>Description contains</dt><dd>{proposed.description || 'Any description'}</dd></div>
        <div><dt>Signed amount</dt><dd>{proposed.minAmount ? `${proposed.minAmountExclusive ? '>' : '≥'} ${proposed.minAmount}` : 'No minimum'} · {proposed.maxAmount ? `${proposed.maxAmountExclusive ? '<' : '≤'} ${proposed.maxAmount}` : 'No maximum'} {filters.currency}</dd></div></dl>
      <p className="field-help">Replaces date, category, description and amount filters—even those not mentioned in your request.</p>
      <div className="transaction-ai-kept"><h4>Kept from regular filters</h4>
        <dl><div><dt>Account</dt><dd>{filters.accountId ? accounts.find(account => account.id === filters.accountId)?.name ?? 'Selected account unavailable' : 'All visible accounts'}</dd></div>
          <div><dt>Budget inclusion</dt><dd>{inclusion}</dd></div>
          <div><dt>Currency</dt><dd>{filters.currency || 'All currencies'}</dd></div>
          <div><dt>Transaction types</dt><dd>{filters.spendingOnly ? 'Spending only' : 'All types'}</dd></div></dl>
      </div>
      {spendingConflict && <p role="alert">Spending only excludes {proposed.categoryType}. Change it in the regular filters, then preview again.</p>}
      <div className="transaction-filter-actions"><button className="primary-button" type="button" disabled={disabled || Boolean(spendingConflict)} onClick={() => {
        if (onApply(proposed)) { setProposed(null); setMessage('AI filters applied. You can edit or reset them using the regular controls.') }
      }}>Use these filters</button><button className="text-button" type="button" onClick={cancel}>Discard preview</button></div>
    </div>}
  </section>
}
