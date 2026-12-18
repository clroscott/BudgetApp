import { apiDownload, apiGet, apiPut } from '../api/apiClient'
import { buildTransactionParameters } from './transactionQuery'

export interface TransactionItem {
  id: string
  accountId: string | null
  accountName: string
  currency: string
  categoryId: string | null
  categoryName: string | null
  transactionDate: string
  postedDate: string | null
  amount: number
  description: string
  merchantName: string | null
  notes: string | null
  source: string
  reviewStatus: string
  isExcludedFromBudget: boolean
  isVoided: boolean
  canEdit: boolean
  includeInHouseholdBudget?: boolean
  includeInPersonalBudget?: boolean
  canEditHouseholdInclusion?: boolean
  updatedAtUtc?: string
}

export interface TransactionListResult {
  items: TransactionItem[]
  hasMore: boolean
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  totalsByCurrency: Record<string, number>
}

export interface TransactionQuery {
  accountId?: string
  fromDate?: string
  toDate?: string
  categoryType?: string
  categoryId?: string
  uncategorizedOnly?: boolean
  description?: string
  page: number
  budgetInclusion?: string
  currency?: string
  spendingOnly?: boolean
  minAmount?: string
  maxAmount?: string
  minAmountExclusive?: boolean
  maxAmountExclusive?: boolean
}

export interface UpdateTransactionRequest {
  categoryId: string | null
  transactionDate: string
  postedDate: string | null
  amount: number
  description: string
  merchantName: string | null
  notes: string | null
  isExcludedFromBudget?: boolean
  updatedAtUtc?: string
}

export function getTransactions(
  householdId: string,
  query: TransactionQuery,
): Promise<TransactionListResult> {
  const parameters = buildTransactionParameters(query)
  parameters.set('page', query.page.toString())
  return apiGet(`/api/households/${householdId}/transactions?${parameters}`)
}

export function updateTransaction(
  householdId: string,
  transactionId: string,
  request: UpdateTransactionRequest,
): Promise<void> {
  return apiPut(
    `/api/households/${householdId}/transactions/${transactionId}`,
    request,
  )
}

export function updateBudgetInclusion(householdId: string, transactionId: string, request: {
  includeInHouseholdBudget?: boolean, includeInPersonalBudget: boolean, updatedAtUtc: string,
}): Promise<void> {
  return apiPut(`/api/households/${householdId}/transactions/${transactionId}/budget-inclusion`, request)
}

export async function downloadTransactionsCsv(
  householdId: string,
  query: TransactionQuery,
): Promise<void> {
  const parameters = buildTransactionParameters(query)
  const download = await apiDownload(
    `/api/households/${householdId}/transactions/export.csv?${parameters}`,
  )
  const objectUrl = URL.createObjectURL(download.blob)
  const link = document.createElement('a')
  link.dataset.tutorialId = 'transaction-tour-download'
  link.href = objectUrl
  link.download = download.fileName ?? 'budgetapp-transactions.csv'
  document.body.appendChild(link)
  link.click()
  link.remove()
  window.setTimeout(() => URL.revokeObjectURL(objectUrl), 0)
}
