import { describe, expect, it } from 'vitest'
import {
  ACCESS_TOKEN_STORAGE_KEY,
  clearAccessToken,
  getAccessToken,
  getRestoredUser,
  saveAccessToken,
} from './authSession'

describe('auth session storage', () => {
  it('stores the access token in sessionStorage and removes it on logout', () => {
    saveAccessToken('test-token')

    expect(getAccessToken()).toBe('test-token')
    expect(window.localStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBeNull()

    clearAccessToken()

    expect(getAccessToken()).toBeNull()
  })

  it('restores the email only from a well-formed unexpired token', () => {
    const now = 1_900_000_000_000
    const issuedAt = Math.floor(now / 1000) - 30
    const token = createToken({
      sub: 'c43a99f5-b726-43bf-8ebc-fb8c2df67d3e',
      email: 'cashier@example.com',
      iat: issuedAt,
      exp: issuedAt + 1800,
      iss: 'BaoMart',
      aud: 'BaoMart.Web',
    })

    expect(getRestoredUser(token, now)).toEqual({
      email: 'cashier@example.com',
    })
  })

  it.each([
    'not-a-jwt',
    createToken({
      sub: 'c43a99f5-b726-43bf-8ebc-fb8c2df67d3e',
      email: 'cashier@example.com',
      iat: 1_899_998_199,
      exp: 1_899_999_999,
      iss: 'BaoMart',
      aud: 'BaoMart.Web',
    }),
    createToken({
      sub: 'not-a-guid',
      email: 'cashier@example.com',
      iat: 1_899_999_900,
      exp: 1_900_001_700,
      iss: 'BaoMart',
      aud: 'BaoMart.Web',
    }),
  ])('does not restore malformed or expired token %s', (token) => {
    expect(getRestoredUser(token, 1_900_000_000_000)).toBeNull()
  })
})

function createToken(payload: Record<string, unknown>): string {
  return [
    encodeSegment({ alg: 'HS256', typ: 'JWT' }),
    encodeSegment(payload),
    'test-signature',
  ].join('.')
}

function encodeSegment(value: Record<string, unknown>): string {
  return window
    .btoa(JSON.stringify(value))
    .replace(/=/g, '')
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
}
