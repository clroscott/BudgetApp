import { useEffect, useId, useRef, useState } from 'react'
import { ApiError } from '../api/apiClient'
import type { ImportProfileInspection } from '../imports/importProfileApi'
import { mappingFields, mappingProblems, suggestColumnMapping, type AiColumnMapping, type AiMappingField, type AiMappingSuggestion } from './aiApi'

interface Props {
  householdId: string
  accountId: string
  inspection: ImportProfileInspection
  onApply: (mapping: AiColumnMapping) => void
}

function failureMessage(error: unknown) {
  const status = error instanceof ApiError ? error.status : 0
  if (status === 429) return 'AI is busy or its request limit was reached. Try later, or map manually.'
  if (status === 503) return 'Local AI is off or unavailable. You can still map manually.'
  if (status === 504) return 'AI took too long. Try again when ready, or map manually.'
  if ([401, 403, 404].includes(status)) return 'Access changed. Reload this page before continuing.'
  if (status === 400) return 'These headers or this account cannot use AI mapping. Map manually instead.'
  return 'AI could not suggest a usable mapping. Your manual choices are unchanged.'
}

export function AiColumnMappingPanel({ householdId, accountId, inspection, onApply }: Props) {
  const id = useId()
  const request = useRef<AbortController | null>(null)
  const suggestButton = useRef<HTMLButtonElement | null>(null)
  const sequence = useRef(0)
  const [busy, setBusy] = useState(false)
  const [suggestion, setSuggestion] = useState<AiMappingSuggestion | null>(null)
  const [proposal, setProposal] = useState<AiColumnMapping | null>(null)
  const [message, setMessage] = useState('')
  useEffect(() => () => { sequence.current++; request.current?.abort() }, [])
  useEffect(() => {
    if (!busy && message === 'Manual mapping is ready below. Nothing was changed by AI.') suggestButton.current?.focus()
  }, [busy, message])

  const cancel = () => {
    sequence.current++
    request.current?.abort()
    request.current = null
    setBusy(false); setSuggestion(null); setProposal(null)
    setMessage('Manual mapping is ready below. Nothing was changed by AI.')
  }
  const suggest = async () => {
    if (request.current) return
    const controller = new AbortController()
    request.current = controller
    const attempt = ++sequence.current
    setBusy(true); setMessage(''); setSuggestion(null); setProposal(null)
    try {
      const result = await suggestColumnMapping(householdId, accountId, inspection.headers, controller.signal)
      if (attempt !== sequence.current || controller.signal.aborted) return
      setSuggestion(result); setProposal({ ...result.mapping })
      setMessage('Suggestion ready. Check it before use.')
    } catch (error) {
      if (attempt === sequence.current && !controller.signal.aborted) setMessage(failureMessage(error))
    } finally {
      if (attempt === sequence.current) { request.current = null; setBusy(false) }
    }
  }
  const edit = (field: AiMappingField, value: string) => setProposal(current => {
    if (!current) return current
    const updated = { ...current, [field]: value || null }
    if (value && field === 'amountColumn') { updated.debitColumn = null; updated.creditColumn = null }
    if (value && (field === 'debitColumn' || field === 'creditColumn')) updated.amountColumn = null
    return updated
  })
  const problems = proposal ? mappingProblems(proposal, inspection.headers) : []
  return <section className="ai-mapping-panel" aria-labelledby={`${id}-title`}>
    <div className="ai-mapping-heading"><div><h3 id={`${id}-title`}>Need help matching columns?</h3>
      <p className="field-help">Optional local AI · column names only, never transaction rows.</p></div>
      <button ref={suggestButton} className="secondary-button" type="button" disabled={busy} onClick={() => void suggest()}>
        {busy ? 'Suggesting…' : 'Suggest mapping with AI'}</button>
    </div>
    {busy && <div className="ai-mapping-actions"><span role="status">Working locally. The first request may take a minute.</span>
      <button type="button" className="text-button" onClick={cancel}>Cancel AI</button></div>}
    {message && <p role="status">{message}</p>}
    {proposal && <>
      <h4>Check the suggestion</h4>
      <p className="field-help">Edit here, then copy into your mapping below. Nothing is saved or uploaded.</p>
      {suggestion?.warnings.length ? <details><summary>AI cautions ({suggestion.warnings.length})</summary>
        <ul>{suggestion.warnings.map((warning, index) => <li key={`${warning.code}-${index}`}>{warning.message}</li>)}</ul></details> : null}
      <div className="import-profile-grid">{mappingFields.map(([field, label]) => <label key={field}>
        <span>Suggested {label.toLowerCase()}</span><select value={proposal[field] ?? ''} onChange={event => edit(field, event.target.value)}>
          <option value="">Not mapped</option>{inspection.headers.map(header => <option key={header} value={header}>{header}</option>)}
        </select></label>)}</div>
      {problems.length > 0 && <ul className="ai-mapping-problems" aria-label="Mapping needs attention">{problems.map(problem => <li key={problem}>{problem}</li>)}</ul>}
      {inspection.previewRows.length > 0 && <div className="table-scroll-region" role="region" aria-label="Suggested mapping preview" tabIndex={0}>
        <table className="import-preview-table"><caption>Source values with your suggested columns (not converted)</caption>
          <thead><tr><th scope="col">File row</th>{mappingFields.map(([field, label]) => <th scope="col" key={field}>{label}</th>)}</tr></thead>
          <tbody>{inspection.previewRows.slice(0, 5).map((row, index) => <tr key={index}>
            <th scope="row">{inspection.previewRowNumbers?.[index] ?? index + 2}</th>
            {mappingFields.map(([field]) => <td key={field}>{proposal[field] ? row[inspection.headers.indexOf(proposal[field])] ?? '—' : '—'}</td>)}
          </tr>)}</tbody></table></div>}
      <p className="field-help">Check amount signs and date/number formats below; AI does not choose those.</p>
      <div className="ai-mapping-actions"><button type="button" className="secondary-button" disabled={problems.length > 0} onClick={() => {
        onApply({ ...proposal }); setProposal(null); setSuggestion(null)
        setMessage('Copied to your mapping below. Check it before saving the profile and uploading.')
      }}>Use these mappings</button>
        <button className="text-button" type="button" onClick={cancel}>Keep manual mapping</button></div>
    </>}
  </section>
}
