import { apiClient } from '../apiClient'
import type { PageResponse } from '../../types/catalog'
import type { Employee, EmployeeProfileInput } from '../../types/employees'

/** Employee profiles only (MANAGER). Login accounts are handled by accountService. */
const EMPLOYEES_ENDPOINT = '/employees'

function employeePath(employeeId: string): string {
  return `${EMPLOYEES_ENDPOINT}/${encodeURIComponent(employeeId)}`
}

function profileBody(input: EmployeeProfileInput): EmployeeProfileInput {
  return { fullName: input.fullName, phoneNumber: input.phoneNumber }
}

/** GET /employees?page&pageSize. The API has no search or filter parameters. */
export async function listEmployees(query: { page: number; pageSize: number }): Promise<PageResponse<Employee>> {
  const { data } = await apiClient.get<PageResponse<Employee>>(EMPLOYEES_ENDPOINT, {
    params: { page: query.page, pageSize: query.pageSize },
  })
  return data
}

/** POST /employees: creates the profile only; no login account is created. */
export async function createEmployee(input: EmployeeProfileInput): Promise<Employee> {
  const { data } = await apiClient.post<Employee>(EMPLOYEES_ENDPOINT, profileBody(input))
  return data
}

/** PUT /employees/{id}: profile fields only. */
export async function updateEmployee(employeeId: string, input: EmployeeProfileInput): Promise<Employee> {
  const { data } = await apiClient.put<Employee>(employeePath(employeeId), profileBody(input))
  return data
}

/** PATCH /employees/{id}/status: changes only the profile status, never the login account. */
export async function setEmployeeActive(employeeId: string, isActive: boolean): Promise<Employee> {
  const { data } = await apiClient.patch<Employee>(`${employeePath(employeeId)}/status`, { isActive })
  return data
}
