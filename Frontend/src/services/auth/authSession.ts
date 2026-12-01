import type { AuthUser } from './auth.types'

export const ACCESS_TOKEN_STORAGE_KEY = 'baomart.accessToken'
export const AUTH_SESSION_EXPIRED_EVENT = 'baomart:auth-session-expired'

const ACCESS_TOKEN_LIFETIME_SECONDS = 1800

export function getAccessToken(): string | null {
  return window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)
}

export function saveAccessToken(accessToken: string): void {
  window.sessionStorage.setItem(ACCESS_TOKEN_STORAGE_KEY, accessToken)
}

export function clearAccessToken(): void {
  window.sessionStorage.removeItem(ACCESS_TOKEN_STORAGE_KEY)
}

export function getRestoredUser(
  accessToken: string,
  nowMilliseconds = Date.now(),
): AuthUser | null {
  const [headerSegment, payloadSegment, signatureSegment, ...extraSegments] =
    accessToken.split('.')

  if (
    !headerSegment ||
    !payloadSegment ||
    !signatureSegment ||
    extraSegments.length > 0
  ) {
    return null
  }

  const header = decodeJwtSegment(headerSegment)
  const payload = decodeJwtSegment(payloadSegment)
  if (
    !isRecord(header) ||
    !isRecord(payload) ||
    header.alg !== 'HS256' ||
    payload.iss !== 'BaoMart' ||
    payload.aud !== 'BaoMart.Web' ||
    !isNonEmptyGuid(payload.sub) ||
    typeof payload.email !== 'string' ||
    !payload.email.trim() ||
    typeof payload.iat !== 'number' ||
    !Number.isInteger(payload.iat) ||
    typeof payload.exp !== 'number' ||
    !Number.isInteger(payload.exp) ||
    payload.exp - payload.iat !== ACCESS_TOKEN_LIFETIME_SECONDS ||
    payload.iat > Math.floor(nowMilliseconds / 1000) ||
    payload.exp <= Math.floor(nowMilliseconds / 1000)
  ) {
    return null
  }

  // This restores UI state only; the Backend still validates the token signature.
  return { email: payload.email }
}

function decodeJwtSegment(segment: string): unknown {
  try {
    const base64 = segment.replace(/-/g, '+').replace(/_/g, '/')
    const paddedBase64 = base64.padEnd(Math.ceil(base64.length / 4) * 4, '=')
    const binary = window.atob(paddedBase64)
    const bytes = Uint8Array.from(binary, (character) => character.charCodeAt(0))
    return JSON.parse(new TextDecoder().decode(bytes)) as unknown
  } catch (error) {
    if (error instanceof SyntaxError || error instanceof DOMException) {
      return null
    }

    throw error
  }
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value)
}

function isNonEmptyGuid(value: unknown): value is string {
  return (
    typeof value === 'string' &&
    value !== '00000000-0000-0000-0000-000000000000' &&
    /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(
      value,
    )
  )
}
