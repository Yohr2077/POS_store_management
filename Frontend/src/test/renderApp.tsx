import { render } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { AuthProvider } from '../contexts/AuthContext'
import { AppRoutes } from '../routes/AppRoutes'
import { ACCESS_TOKEN_STORAGE_KEY } from '../services/auth/authSession'

export const TEST_EMAIL = 'manager@example.com'

/** Renders the full app at `path`, optionally with a restorable session in sessionStorage. */
export function renderApp(path: string, { authenticated = true } = {}) {
  if (authenticated) {
    window.sessionStorage.setItem(ACCESS_TOKEN_STORAGE_KEY, createRestorableToken())
  }
  return render(
    <MemoryRouter initialEntries={[path]}>
      <AuthProvider>
        <AppRoutes />
      </AuthProvider>
    </MemoryRouter>,
  )
}

export function createRestorableToken(email = TEST_EMAIL): string {
  const issuedAt = Math.floor(Date.now() / 1000) - 10
  const payload = {
    sub: 'c43a99f5-b726-43bf-8ebc-fb8c2df67d3e',
    email,
    iat: issuedAt,
    exp: issuedAt + 1800,
    iss: 'BaoMart',
    aud: 'BaoMart.Web',
  }
  return `${encodeSegment({ alg: 'HS256', typ: 'JWT' })}.${encodeSegment(payload)}.test-signature`
}

function encodeSegment(value: object): string {
  return window.btoa(JSON.stringify(value)).replace(/=/g, '').replace(/\+/g, '-').replace(/\//g, '_')
}

/** Shape of an Axios error as seen by toApiError. */
export function apiError(status: number, title?: string) {
  return { response: { status, data: title ? { title, detail: 'private server detail' } : {} } }
}

export function page<T>(items: T[], overrides: Partial<{ page: number; pageSize: number; totalItems: number; totalPages: number }> = {}) {
  return {
    items,
    page: 1,
    pageSize: 20,
    totalItems: items.length,
    totalPages: items.length === 0 ? 0 : 1,
    ...overrides,
  }
}
