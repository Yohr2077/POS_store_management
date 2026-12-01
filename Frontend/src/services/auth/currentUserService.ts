import { apiClient } from '../apiClient'
import type { CurrentUser } from '../../types/employees'

/**
 * GET /auth/me. The Backend resolves the caller from the JWT and reads email and role from the
 * database, so the role is never taken from the token, storage or user input.
 * A 401 is handled by the apiClient interceptor (session expired).
 */
export async function getCurrentUser(): Promise<CurrentUser> {
  const { data } = await apiClient.get<CurrentUser>('/auth/me')
  return data
}
