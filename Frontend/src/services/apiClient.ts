import axios, { type InternalAxiosRequestConfig } from 'axios'
import {
  AUTH_SESSION_EXPIRED_EVENT,
  clearAccessToken,
  getAccessToken,
} from './auth/authSession'

export const apiClient = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL ?? 'https://localhost:7033/api/v1',
  headers: {
    'Content-Type': 'application/json',
  },
})

apiClient.interceptors.request.use((config) => {
  if (!isLoginRequest(config)) {
    const accessToken = getAccessToken()
    if (accessToken) {
      config.headers.set('Authorization', `Bearer ${accessToken}`)
    }
  }

  return config
})

apiClient.interceptors.response.use(
  (response) => response,
  (error: unknown) => {
    if (
      axios.isAxiosError(error) &&
      error.response?.status === 401 &&
      !isLoginRequest(error.config)
    ) {
      clearAccessToken()
      window.dispatchEvent(new Event(AUTH_SESSION_EXPIRED_EVENT))
    }

    return Promise.reject(error)
  },
)

function isLoginRequest(
  config: Pick<InternalAxiosRequestConfig, 'url'> | undefined,
): boolean {
  const path = config?.url?.split('?')[0].replace(/\/+$/, '')
  return path === '/auth/login' || path?.endsWith('/api/v1/auth/login') === true
}
