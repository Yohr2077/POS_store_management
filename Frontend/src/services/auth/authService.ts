import { apiClient } from '../apiClient'
import type { LoginRequest, LoginResponse } from './auth.types'

const LOGIN_ENDPOINT = '/auth/login'

export async function login(
  request: LoginRequest,
): Promise<LoginResponse> {
  const { email, password } = request
  const { data } = await apiClient.post<LoginResponse>(LOGIN_ENDPOINT, {
    email,
    password,
  })
  return data
}
