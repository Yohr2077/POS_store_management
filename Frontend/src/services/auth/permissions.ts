import type { RoleCode } from '../../types/employees'

/**
 * UI visibility derived from the Backend authorization policies (Task 8.5.13):
 * - ADMIN: login accounts only (ManageAccounts); no business module.
 * - MANAGER: employee profiles (ManageEmployees) plus its existing business rights.
 * - CASHIER / WAREHOUSE_STAFF: business modules only.
 * This only shapes the experience: the Backend checks the role on every request.
 * The role itself always comes from GET /auth/me.
 */
export const ROLE_CODES: readonly RoleCode[] = ['ADMIN', 'MANAGER', 'CASHIER', 'WAREHOUSE_STAFF']

export const ROLE_LABELS: Record<RoleCode, string> = {
  ADMIN: 'Quản trị viên',
  MANAGER: 'Quản lý',
  CASHIER: 'Thu ngân',
  WAREHOUSE_STAFF: 'Nhân viên kho',
}

/** Returns the role code when it is one of the four system roles, otherwise null. */
export function toRoleCode(value: string | null | undefined): RoleCode | null {
  return ROLE_CODES.find((role) => role === value) ?? null
}

export function roleLabel(value: string | null | undefined): string {
  const role = toRoleCode(value)
  return role ? ROLE_LABELS[role] : value ?? '—'
}

/** ManageEmployees policy. */
export const EMPLOYEE_MANAGER_ROLES: readonly RoleCode[] = ['MANAGER']

/** ManageAccounts policy. */
export const ACCOUNT_MANAGER_ROLES: readonly RoleCode[] = ['ADMIN']

/** Roles without any business policy (products, purchasing, inventory, POS, sales). */
export const NON_BUSINESS_ROLES: readonly RoleCode[] = ['ADMIN']

function isOneOf(role: RoleCode | null, allowed: readonly RoleCode[]): boolean {
  return role !== null && allowed.includes(role)
}

export function canViewEmployees(role: RoleCode | null): boolean {
  return isOneOf(role, EMPLOYEE_MANAGER_ROLES)
}

export function canManageEmployees(role: RoleCode | null): boolean {
  return isOneOf(role, EMPLOYEE_MANAGER_ROLES)
}

export function canViewAccounts(role: RoleCode | null): boolean {
  return isOneOf(role, ACCOUNT_MANAGER_ROLES)
}

export function canManageAccounts(role: RoleCode | null): boolean {
  return isOneOf(role, ACCOUNT_MANAGER_ROLES)
}
