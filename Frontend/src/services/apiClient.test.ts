import {
  AxiosError,
  type AxiosAdapter,
  type AxiosResponse,
} from 'axios'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { apiClient } from './apiClient'
import {
  ACCESS_TOKEN_STORAGE_KEY,
  AUTH_SESSION_EXPIRED_EVENT,
} from './auth/authSession'
import { login } from './auth/authService'

describe('shared API client authentication', () => {
  let originalAdapter: typeof apiClient.defaults.adapter

  beforeEach(() => {
    originalAdapter = apiClient.defaults.adapter
    window.sessionStorage.clear()
    window.localStorage.clear()
  })

  afterEach(() => {
    apiClient.defaults.adapter = originalAdapter
    window.sessionStorage.clear()
    window.localStorage.clear()
  })

  it('adds a Bearer token to protected API requests', async () => {
    window.sessionStorage.setItem(ACCESS_TOKEN_STORAGE_KEY, 'active-token')
    const requests: string[] = []
    apiClient.defaults.adapter = successfulAdapter((config) => {
      const authorization = config.headers.get('Authorization')
      requests.push(typeof authorization === 'string' ? authorization : '')
    })

    await apiClient.get('/orders')

    expect(requests).toEqual(['Bearer active-token'])
  })

  it('does not attach a stored token to the Login API', async () => {
    window.sessionStorage.setItem(ACCESS_TOKEN_STORAGE_KEY, 'old-token')
    const authorizationHeaders: Array<string | undefined> = []
    apiClient.defaults.adapter = successfulAdapter((config) => {
      const authorization = config.headers.get('Authorization')
      authorizationHeaders.push(
        typeof authorization === 'string' ? authorization : undefined,
      )
    })

    await login({ email: 'cashier@example.com', password: 'test-password' })

    expect(authorizationHeaders).toEqual([undefined])
  })

  it('clears the session and emits an event for protected API 401 responses', async () => {
    window.sessionStorage.setItem(ACCESS_TOKEN_STORAGE_KEY, 'active-token')
    let expiredEvents = 0
    const onExpired = () => {
      expiredEvents++
    }
    window.addEventListener(AUTH_SESSION_EXPIRED_EVENT, onExpired)
    apiClient.defaults.adapter = unauthorizedAdapter()

    await expect(apiClient.get('/orders')).rejects.toBeInstanceOf(AxiosError)

    expect(window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBeNull()
    expect(expiredEvents).toBe(1)
    window.removeEventListener(AUTH_SESSION_EXPIRED_EVENT, onExpired)
  })

  it('does not treat invalid Login credentials as an expired session', async () => {
    window.sessionStorage.setItem(ACCESS_TOKEN_STORAGE_KEY, 'old-token')
    let expiredEvents = 0
    const onExpired = () => {
      expiredEvents++
    }
    window.addEventListener(AUTH_SESSION_EXPIRED_EVENT, onExpired)
    apiClient.defaults.adapter = unauthorizedAdapter()

    await expect(
      login({ email: 'cashier@example.com', password: 'wrong-password' }),
    ).rejects.toBeInstanceOf(AxiosError)

    expect(window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBe(
      'old-token',
    )
    expect(expiredEvents).toBe(0)
    window.removeEventListener(AUTH_SESSION_EXPIRED_EVENT, onExpired)
  })
})

function successfulAdapter(
  onRequest: (config: Parameters<AxiosAdapter>[0]) => void,
): AxiosAdapter {
  return async (config) => {
    onRequest(config)
    return {
      data: {
        accessToken: 'new-token',
        tokenType: 'Bearer',
        expiresIn: 1800,
        user: { email: 'cashier@example.com' },
      },
      status: 200,
      statusText: 'OK',
      headers: {},
      config,
    }
  }
}

function unauthorizedAdapter(): AxiosAdapter {
  return async (config) => {
    const response: AxiosResponse = {
      data: { title: 'Unauthorized' },
      status: 401,
      statusText: 'Unauthorized',
      headers: {},
      config,
    }
    throw new AxiosError(
      'Request failed',
      AxiosError.ERR_BAD_REQUEST,
      config,
      undefined,
      response,
    )
  }
}
