import { apiClient } from '../apiClient'
import type { PageResponse } from '../../types/catalog'
import type { Account, AvailableEmployee, CreateAccountInput, RoleCode } from '../../types/employees'

/** Login accounts only (ADMIN). Employee profiles are handled by employeeService. */
const ACCOUNTS_ENDPOINT = '/accounts'

function accountPath(userId: string): string {
  return `${ACCOUNTS_ENDPOINT}/${encodeURIComponent(userId)}`
}

/** GET /accounts?page&pageSize. */
export async function listAccounts(query: { page: number; pageSize: number }): Promise<PageResponse<Account>> {
  const { data } = await apiClient.get<PageResponse<Account>>(ACCOUNTS_ENDPOINT, {
    params: { page: query.page, pageSize: query.pageSize },
  })
  return data
}

/** Largest page the Backend accepts for the employee picker (MVP: the first 100 are offered). */
export const AVAILABLE_EMPLOYEES_PAGE_SIZE = 100

/**
 * GET /accounts/available-employees?page&pageSize: active Employees without an account (ADMIN).
 * Only for choosing the employee of a new account; POST /accounts re-validates the choice.
 */
export async function listAvailableEmployees(
  query: { page: number; pageSize: number } = { page: 1, pageSize: AVAILABLE_EMPLOYEES_PAGE_SIZE },
): Promise<PageResponse<AvailableEmployee>> {
  const { data } = await apiClient.get<PageResponse<AvailableEmployee>>(`${ACCOUNTS_ENDPOINT}/available-employees`, {
    params: { page: query.page, pageSize: query.pageSize },
  })
  return data
}

/** POST /accounts: creates the login account for an existing, active Employee without one. */
export async function createAccount(input: CreateAccountInput): Promise<Account> {
  const { employeeId, email, password, roleCode } = input
  const { data } = await apiClient.post<Account>(ACCOUNTS_ENDPOINT, { employeeId, email, password, roleCode })
  return data
}

/** GET /accounts/{userId}. */
export async function getAccount(userId: string): Promise<Account> {
  const { data } = await apiClient.get<Account>(accountPath(userId))
  return data
}

/** PUT /accounts/{userId}/email. The Backend canonicalizes the email. */
export async function updateAccountEmail(userId: string, email: string): Promise<Account> {
  const { data } = await apiClient.put<Account>(`${accountPath(userId)}/email`, { email })
  return data
}

/** PUT /accounts/{userId}/role. */
export async function updateAccountRole(userId: string, roleCode: RoleCode): Promise<Account> {
  const { data } = await apiClient.put<Account>(`${accountPath(userId)}/role`, { roleCode })
  return data
}

/** PATCH /accounts/{userId}/status: changes only the login account, never the Employee profile. */
export async function setAccountActive(userId: string, isActive: boolean): Promise<Account> {
  const { data } = await apiClient.patch<Account>(`${accountPath(userId)}/status`, { isActive })
  return data
}

/** POST /accounts/{userId}/password-reset (not for the caller's own account). Returns 204. */
export async function resetAccountPassword(userId: string, password: string): Promise<void> {
  await apiClient.post(`${accountPath(userId)}/password-reset`, { password })
}
