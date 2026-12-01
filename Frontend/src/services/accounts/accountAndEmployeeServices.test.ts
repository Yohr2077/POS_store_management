import type { AxiosAdapter } from 'axios'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { apiClient } from '../apiClient'
import { getCurrentUser } from '../auth/currentUserService'
import { createEmployee, listEmployees, setEmployeeActive, updateEmployee } from '../employees/employeeService'
import {
  AVAILABLE_EMPLOYEES_PAGE_SIZE,
  createAccount,
  getAccount,
  listAccounts,
  listAvailableEmployees,
  resetAccountPassword,
  setAccountActive,
  updateAccountEmail,
  updateAccountRole,
} from './accountService'

// The global test setup mocks /auth/me; this file checks the real request.
vi.unmock('../auth/currentUserService')

describe('employee and account API services (Task 8.5.13 contract)', () => {
  let originalAdapter: typeof apiClient.defaults.adapter
  let responseData: unknown = {}
  const requests: Array<{ method?: string; url?: string; params?: unknown; data?: unknown }> = []

  beforeEach(() => {
    originalAdapter = apiClient.defaults.adapter
    requests.length = 0
    responseData = {}
    const adapter: AxiosAdapter = async (config) => {
      requests.push({ method: config.method, url: config.url, params: config.params, data: config.data })
      return { data: responseData, status: 200, statusText: 'OK', headers: {}, config }
    }
    apiClient.defaults.adapter = adapter
  })

  afterEach(() => {
    apiClient.defaults.adapter = originalAdapter
  })

  it('sends only profile fields to the employee endpoints', async () => {
    await listEmployees({ page: 2, pageSize: 20 })
    await createEmployee({
      fullName: 'A',
      phoneNumber: null,
      // Old-contract fields must never be sent.
      ...({ email: 'a@b.vn', password: 'Strong.Pass-2026!', roleCode: 'CASHIER' } as object),
    })
    await updateEmployee('e/1', { fullName: 'B', phoneNumber: '090', ...({ email: 'x@y.vn' } as object) })
    await setEmployeeActive('e1', false)

    expect(requests.map((request) => [request.method, request.url, request.params])).toEqual([
      ['get', '/employees', { page: 2, pageSize: 20 }],
      ['post', '/employees', undefined],
      ['put', '/employees/e%2F1', undefined],
      ['patch', '/employees/e1/status', undefined],
    ])
    expect(JSON.parse(requests[1].data as string)).toEqual({ fullName: 'A', phoneNumber: null })
    expect(JSON.parse(requests[2].data as string)).toEqual({ fullName: 'B', phoneNumber: '090' })
    expect(JSON.parse(requests[3].data as string)).toEqual({ isActive: false })
  })

  it('uses the account endpoints with the documented bodies', async () => {
    await listAccounts({ page: 3, pageSize: 20 })
    await createAccount({
      employeeId: 'e1',
      email: 'new@b.vn',
      password: 'Strong.Pass-2026!',
      roleCode: 'CASHIER',
      ...({ isActive: false, userId: 'x' } as object),
    })
    await getAccount('u1')
    await updateAccountEmail('u1', 'new@b.vn')
    await updateAccountRole('u1', 'MANAGER')
    await setAccountActive('u1', false)
    await resetAccountPassword('u1', 'Strong.Pass-2026!')
    await getCurrentUser()

    expect(requests.map((request) => [request.method, request.url, request.params])).toEqual([
      ['get', '/accounts', { page: 3, pageSize: 20 }],
      ['post', '/accounts', undefined],
      ['get', '/accounts/u1', undefined],
      ['put', '/accounts/u1/email', undefined],
      ['put', '/accounts/u1/role', undefined],
      ['patch', '/accounts/u1/status', undefined],
      ['post', '/accounts/u1/password-reset', undefined],
      ['get', '/auth/me', undefined],
    ])
    expect(JSON.parse(requests[1].data as string)).toEqual({
      employeeId: 'e1',
      email: 'new@b.vn',
      password: 'Strong.Pass-2026!',
      roleCode: 'CASHIER',
    })
    expect(JSON.parse(requests[3].data as string)).toEqual({ email: 'new@b.vn' })
    expect(JSON.parse(requests[4].data as string)).toEqual({ roleCode: 'MANAGER' })
    expect(JSON.parse(requests[5].data as string)).toEqual({ isActive: false })
    expect(JSON.parse(requests[6].data as string)).toEqual({ password: 'Strong.Pass-2026!' })
    // No account endpoint ever calls the employee API.
    expect(requests.some((request) => request.url?.startsWith('/employees'))).toBe(false)
  })

  it('reads the employee picker with a GET to /accounts/available-employees only (first 100 by default)', async () => {
    const availablePage = {
      items: [{ employeeId: 'e9', fullName: 'Hoa', phoneNumber: null }],
      page: 1,
      pageSize: 100,
      totalItems: 1,
      totalPages: 1,
    }
    responseData = availablePage
    expect(await listAvailableEmployees()).toEqual(availablePage)
    await listAvailableEmployees({ page: 2, pageSize: 50 })

    expect(AVAILABLE_EMPLOYEES_PAGE_SIZE).toBe(100)
    expect(requests).toEqual([
      { method: 'get', url: '/accounts/available-employees', params: { page: 1, pageSize: 100 }, data: undefined },
      { method: 'get', url: '/accounts/available-employees', params: { page: 2, pageSize: 50 }, data: undefined },
    ])
    // ADMIN never reads the MANAGER employee endpoint.
    expect(requests.some((request) => request.url?.startsWith('/employees'))).toBe(false)
  })

  it('returns the response bodies unchanged (AccountResponse page and EmployeeResponse)', async () => {
    const accountPage = {
      items: [{ userId: 'u1', employeeId: 'e1', fullName: null, email: 'a@b.vn', roleCode: 'ADMIN', isActive: true }],
      page: 1,
      pageSize: 20,
      totalItems: 1,
      totalPages: 1,
    }
    responseData = accountPage
    expect(await listAccounts({ page: 1, pageSize: 20 })).toEqual(accountPage)

    const employee = { employeeId: 'e1', fullName: 'A', phoneNumber: null, isActive: true, hasAccount: false }
    responseData = employee
    expect(await createEmployee({ fullName: 'A', phoneNumber: null })).toEqual(employee)
  })
})
