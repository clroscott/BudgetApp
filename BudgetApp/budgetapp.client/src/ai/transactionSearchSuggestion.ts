import type { CategoryItem } from '../categories/categoryApi'
import { buildTransactionQuery, resolveFilterCategory, uncategorizedFilterValue, type TransactionFilters } from '../transactions/transactionFilters'
import type { AiSearchSuggestion } from './aiApi'

export function suggestedSearchFilters(suggestion: AiSearchSuggestion, base: TransactionFilters, categories: CategoryItem[]): TransactionFilters {
  if (suggestion.categoryId && !categories.some(root => root.id === suggestion.categoryId || root.children.some(child => child.id === suggestion.categoryId))) throw new Error('The category changed. Preview your search again.')
  if (suggestion.uncategorizedOnly && (suggestion.categoryId || suggestion.categoryType)) throw new Error('The category suggestion is contradictory.')
  if ((suggestion.fromDate === null) !== (suggestion.toDate === null)) throw new Error('AI returned an incomplete date range.')
  if ((suggestion.minAmount !== null || suggestion.maxAmount !== null) && !base.currency) throw new Error('Choose a currency before applying AI amount limits.')
  const next = resolveFilterCategory({ ...base, dateMode: suggestion.fromDate ? 'range' : 'all',
    fromDate: suggestion.fromDate ?? '', toDate: suggestion.toDate ?? '', categoryType: suggestion.categoryType ?? '',
    categoryId: suggestion.uncategorizedOnly ? uncategorizedFilterValue : suggestion.categoryId ?? '', subcategoryId: '',
    description: suggestion.description ?? '', minAmount: suggestion.minAmount ?? '', maxAmount: suggestion.maxAmount ?? '',
    minAmountExclusive: suggestion.minAmountExclusive, maxAmountExclusive: suggestion.maxAmountExclusive,
  }, categories)
  buildTransactionQuery(next, 1)
  return next
}
