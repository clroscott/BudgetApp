import { ApiError, apiGet, apiPost } from '../api/apiClient'
import type { CategoryType } from '../categories/categoryApi'

export interface AiSearchSuggestion {
  fromDate: string | null; toDate: string | null; categoryId: string | null; categoryType: CategoryType | null
  uncategorizedOnly: boolean; description: string | null; minAmount: string | null; maxAmount: string | null
  minAmountExclusive: boolean; maxAmountExclusive: boolean; requiresConfirmation: boolean
}
export async function suggestTransactionSearch(householdId: string, query: string, currency: string, signal: AbortSignal) {
  const result = await apiPost<AiSearchSuggestion>(`/api/households/${encodeURIComponent(householdId)}/ai/transaction-search`,
    { query, currency: currency || null }, signal)
  if (!result || result.requiresConfirmation !== true ||
      ['fromDate', 'toDate', 'categoryId', 'categoryType', 'description', 'minAmount', 'maxAmount'].some(field => {
        const value = result[field as keyof AiSearchSuggestion]; return value !== null && typeof value !== 'string'
      }) || ['uncategorizedOnly', 'minAmountExclusive', 'maxAmountExclusive'].some(field => typeof result[field as keyof AiSearchSuggestion] !== 'boolean') ||
      result.categoryType !== null && !['Expense', 'Income', 'Transfer'].includes(result.categoryType)) {
    throw new ApiError('AI returned unusable search filters.', 502)
  }
  return result
}

export const mappingFields = [
  ['dateColumn', 'Date'], ['descriptionColumn', 'Description'], ['amountColumn', 'Amount'],
  ['debitColumn', 'Debit / spending'], ['creditColumn', 'Credit / money in'],
] as const
export type AiMappingField = typeof mappingFields[number][0]
export type AiColumnMapping = Record<AiMappingField, string | null>
export interface AiMappingSuggestion {
  mapping: AiColumnMapping
  isComplete: boolean
  requiresConfirmation: boolean
  warnings: { code: string, message: string }[]
}
export interface AiModelStatus { enabled: boolean, provider: string, model: string, installed: boolean | null }
export interface LocalAiSettings { enabled: boolean, requestedEnabled: boolean, serverBlocked: boolean, model: string, version: string }

export async function getAiSettings(signal?: AbortSignal) {
  const settings = await apiGet<LocalAiSettings>('/api/admin/ai/settings', signal)
  if (!settings || typeof settings.enabled !== 'boolean' || typeof settings.requestedEnabled !== 'boolean' ||
      typeof settings.serverBlocked !== 'boolean' || typeof settings.model !== 'string' || typeof settings.version !== 'string' ||
      settings.enabled !== (settings.requestedEnabled && !settings.serverBlocked)) {
    throw new ApiError('Local AI settings could not be read safely.', 502)
  }
  return settings
}

export async function suggestColumnMapping(householdId: string, accountId: string, headers: string[], signal: AbortSignal) {
  // No file, preview cells, account details or user-authored prompt goes to the model.
  const result = await apiPost<AiMappingSuggestion>(`/api/households/${encodeURIComponent(householdId)}/ai/column-mapping`,
    { accountId, headers }, signal)
  if (!result || !result.mapping || result.requiresConfirmation !== true ||
      mappingFields.some(([field]) => result.mapping[field] !== null && typeof result.mapping[field] !== 'string') ||
      !Array.isArray(result.warnings) || result.warnings.some(warning => !warning || typeof warning.code !== 'string' || typeof warning.message !== 'string')) {
    throw new ApiError('AI returned an unusable suggestion.', 502)
  }
  return result
}

export async function getAiStatus(signal?: AbortSignal) {
  const status = await apiGet<AiModelStatus>('/api/admin/ai/status', signal)
  if (!status || typeof status.enabled !== 'boolean' || typeof status.provider !== 'string' || typeof status.model !== 'string' ||
      (status.enabled ? typeof status.installed !== 'boolean' : status.installed !== null)) {
    throw new ApiError('Local AI status could not be read safely.', 502)
  }
  return status
}

export function mappingProblems(mapping: AiColumnMapping, headers: string[]): string[] {
  const problems: string[] = []
  const selected = mappingFields.map(([field]) => mapping[field]).filter((value): value is string => Boolean(value))
  if (selected.some(value => !headers.includes(value))) problems.push('Choose only columns in this file.')
  if (new Set(selected).size !== selected.length) problems.push('Use each column only once.')
  if (!mapping.dateColumn || !mapping.descriptionColumn) problems.push('Choose a date and description column.')
  if (!mapping.amountColumn && !mapping.debitColumn && !mapping.creditColumn) problems.push('Choose an amount, debit or credit column.')
  if (mapping.amountColumn && (mapping.debitColumn || mapping.creditColumn)) problems.push('Use Amount OR Debit/Credit, not both.')
  if ([mapping.amountColumn, mapping.debitColumn, mapping.creditColumn].some(value => value && /balance/i.test(value))) {
    problems.push('A balance column is not a transaction amount.')
  }
  return problems
}
