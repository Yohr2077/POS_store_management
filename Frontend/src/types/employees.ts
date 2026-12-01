/** System role codes accepted by the Backend (RoleAuthorizationPolicies). */
export type RoleCode = 'ADMIN' | 'MANAGER' | 'CASHIER' | 'WAREHOUSE_STAFF'

/**
 * EmployeeResponse (MANAGER, /employees): the employee profile only. No login data is exposed;
 * hasAccount only says whether a login account is linked.
 */
export interface Employee {
  employeeId: string
  fullName: string | null
  phoneNumber: string | null
  isActive: boolean
  hasAccount: boolean
}

/** CreateEmployeeRequest / UpdateEmployeeRequest: profile fields only. */
export interface EmployeeProfileInput {
  fullName: string
  phoneNumber: string | null
}

/** AccountResponse (ADMIN, /accounts): a login account and the name of its linked Employee. */
export interface Account {
  userId: string
  employeeId: string
  fullName: string | null
  email: string
  roleCode: string
  isActive: boolean
}

/**
 * AvailableEmployeeResponse (ADMIN, GET /accounts/available-employees): an active Employee without a
 * login account, offered only to pick the employee of a new account.
 */
export interface AvailableEmployee {
  employeeId: string
  fullName: string | null
  phoneNumber: string | null
}

/** CreateAccountRequest: a login account for an existing, active Employee without an account. */
export interface CreateAccountInput {
  employeeId: string
  email: string
  password: string
  roleCode: RoleCode
}

/** GET /auth/me: the signed-in account, read from the database on each request. */
export interface CurrentUser {
  email: string
  roleCode: string
}
