// Types mirror the API's DTOs (Backend/Atm.Api/Dtos/BankingDtos.cs). Amounts are decimal dollars.

export interface Account {
  id: number
  name: string
  balance: number
}

export interface LedgerEntry {
  id: number
  type: 'Deposit' | 'Withdrawal' | 'TransferOut' | 'TransferIn'
  amount: number
  balanceAfter: number
  transferId: string | null
  createdAt: string
}

export interface TransferResult {
  transferId: string
  from: Account
  to: Account
}

// RFC 9457 error body returned by the API for every failure.
interface ProblemDetails {
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

const baseUrl = import.meta.env.VITE_API_BASE_URL

async function request<T>(path: string, body?: unknown): Promise<T> {
  const response = await fetch(`${baseUrl}${path}`, {
    method: body === undefined ? 'GET' : 'POST',
    headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  })

  if (!response.ok) {
    const problem: ProblemDetails = await response.json().catch(() => ({}))
    const firstValidationError = problem.errors ? Object.values(problem.errors)[0]?.[0] : undefined
    throw new Error(problem.detail ?? firstValidationError ?? problem.title ?? `Request failed (${response.status})`)
  }
  return (await response.json()) as T
}

export const getAccounts = () => request<Account[]>('/api/accounts')

export const getHistory = (accountId: number, limit = 50) =>
  request<LedgerEntry[]>(`/api/accounts/${accountId}/transactions?limit=${limit}`)

export const deposit = (accountId: number, amount: number) =>
  request<Account>(`/api/accounts/${accountId}/deposit`, { amount })

export const withdraw = (accountId: number, amount: number) =>
  request<Account>(`/api/accounts/${accountId}/withdraw`, { amount })

export const transfer = (fromAccountId: number, toAccountId: number, amount: number) =>
  request<TransferResult>('/api/transfers', { fromAccountId, toAccountId, amount })

const usd = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })
export const formatMoney = (amount: number) => usd.format(amount)
