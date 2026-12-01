import { act, cleanup, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router-dom'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { AuthProvider } from '../contexts/AuthContext'
import { AppRoutes } from '../routes/AppRoutes'
import { ACCESS_TOKEN_STORAGE_KEY, AUTH_SESSION_EXPIRED_EVENT } from '../services/auth/authSession'
import type { LoginResponse } from '../services/auth/auth.types'
import { login } from '../services/auth/authService'

vi.mock('../services/auth/authService', () => ({
  login: vi.fn(),
}))

const mockedLogin = vi.mocked(login)

describe('Frontend authentication flow', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    window.localStorage.clear()
    mockedLogin.mockReset()
  })

  afterEach(() => {
    cleanup()
    window.sessionStorage.clear()
    window.localStorage.clear()
  })

  it('stores a successful login token in sessionStorage and opens the overview', async () => {
    mockedLogin.mockResolvedValue(createLoginResponse('new-access-token'))
    const user = userEvent.setup()
    renderApp('/login')

    await enterCredentials(user)
    await user.click(screen.getByRole('button', { name: 'Đăng nhập' }))

    expect(
      await screen.findByRole('heading', { name: 'Tổng quan' }),
    ).toBeInTheDocument()
    expect(window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBe(
      'new-access-token',
    )
    expect(window.localStorage.length).toBe(0)
    expect(mockedLogin).toHaveBeenCalledWith({
      email: 'cashier@example.com',
      password: 'test-password',
    })
  })

  it('shows a generic message for invalid credentials', async () => {
    mockedLogin.mockRejectedValue({
      response: { status: 401, data: { title: 'Internal details' } },
    })
    const user = userEvent.setup()
    renderApp('/login')

    await enterCredentials(user)
    await user.click(screen.getByRole('button', { name: 'Đăng nhập' }))

    expect(
      await screen.findByText('Email hoặc mật khẩu không chính xác.'),
    ).toBeInTheDocument()
    expect(screen.queryByText('Internal details')).not.toBeInTheDocument()
  })

  it('shows field validation errors returned by the Login API', async () => {
    mockedLogin.mockRejectedValue({
      response: {
        status: 400,
        data: {
          errors: {
            Email: ['Email không hợp lệ.'],
            Password: ['Mật khẩu bắt buộc.'],
          },
        },
      },
    })
    const user = userEvent.setup()
    renderApp('/login')

    await enterCredentials(user)
    await user.click(screen.getByRole('button', { name: 'Đăng nhập' }))

    expect(await screen.findByText('Email không hợp lệ.')).toBeInTheDocument()
    expect(screen.getByText('Mật khẩu bắt buộc.')).toBeInTheDocument()
  })

  it('shows a generic system message for server and network errors', async () => {
    mockedLogin.mockRejectedValue(new Error('private technical detail'))
    const user = userEvent.setup()
    renderApp('/login')

    await enterCredentials(user)
    await user.click(screen.getByRole('button', { name: 'Đăng nhập' }))

    expect(
      await screen.findByText(
        'Không thể đăng nhập lúc này. Vui lòng thử lại sau.',
      ),
    ).toBeInTheDocument()
    expect(
      screen.queryByText('private technical detail'),
    ).not.toBeInTheDocument()
  })

  it('shows a generic system message for a 500 response', async () => {
    mockedLogin.mockRejectedValue({
      response: {
        status: 500,
        data: { detail: 'private server detail' },
      },
    })
    const user = userEvent.setup()
    renderApp('/login')

    await enterCredentials(user)
    await user.click(screen.getByRole('button', { name: 'Đăng nhập' }))

    expect(
      await screen.findByText(
        'Không thể đăng nhập lúc này. Vui lòng thử lại sau.',
      ),
    ).toBeInTheDocument()
    expect(screen.queryByText('private server detail')).not.toBeInTheDocument()
  })

  it('redirects an unauthenticated user from a protected route to Login', async () => {
    renderApp('/dashboard')

    expect(
      await screen.findByRole('heading', { name: 'Đăng nhập' }),
    ).toBeInTheDocument()
  })

  it('restores the session and email after a same-tab reload', async () => {
    window.sessionStorage.setItem(
      ACCESS_TOKEN_STORAGE_KEY,
      createRestorableToken(),
    )
    renderApp('/dashboard')

    expect(
      await screen.findByRole('heading', { name: 'Tổng quan' }),
    ).toBeInTheDocument()
    expect(screen.getByText('cashier@example.com')).toBeInTheDocument()
    expect(mockedLogin).not.toHaveBeenCalled()
  })

  it('redirects an authenticated user from Login to Dashboard', async () => {
    window.sessionStorage.setItem(
      ACCESS_TOKEN_STORAGE_KEY,
      createRestorableToken(),
    )
    renderApp('/login')

    expect(
      await screen.findByRole('heading', { name: 'Tổng quan' }),
    ).toBeInTheDocument()
  })

  it('logout clears the token and redirects to Login', async () => {
    window.sessionStorage.setItem(
      ACCESS_TOKEN_STORAGE_KEY,
      createRestorableToken(),
    )
    const user = userEvent.setup()
    renderApp('/dashboard')
    await screen.findByRole('heading', { name: 'Tổng quan' })

    await user.click(screen.getByRole('button', { name: 'Đăng xuất' }))

    expect(
      await screen.findByRole('heading', { name: 'Đăng nhập' }),
    ).toBeInTheDocument()
    expect(window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBeNull()
  })

  it('clears auth state and redirects when a protected API signals 401', async () => {
    window.sessionStorage.setItem(
      ACCESS_TOKEN_STORAGE_KEY,
      createRestorableToken(),
    )
    renderApp('/dashboard')
    await screen.findByRole('heading', { name: 'Tổng quan' })

    act(() => {
      window.dispatchEvent(new Event(AUTH_SESSION_EXPIRED_EVENT))
    })

    expect(
      await screen.findByRole('heading', { name: 'Đăng nhập' }),
    ).toBeInTheDocument()
    expect(window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBeNull()
  })

  it('disables the submit button while login is pending', async () => {
    let resolveLogin: (response: LoginResponse) => void = () => undefined
    mockedLogin.mockReturnValue(
      new Promise<LoginResponse>((resolve) => {
        resolveLogin = resolve
      }),
    )
    const user = userEvent.setup()
    renderApp('/login')

    await enterCredentials(user)
    await user.click(screen.getByRole('button', { name: 'Đăng nhập' }))

    expect(
      screen.getByRole('button', { name: 'Đang đăng nhập...' }),
    ).toBeDisabled()

    await act(async () => {
      resolveLogin(createLoginResponse('new-access-token'))
    })
    expect(
      await screen.findByRole('heading', { name: 'Tổng quan' }),
    ).toBeInTheDocument()
  })
})

function renderApp(initialEntry: string) {
  return render(
    <MemoryRouter initialEntries={[initialEntry]}>
      <AuthProvider>
        <AppRoutes />
      </AuthProvider>
    </MemoryRouter>,
  )
}

async function enterCredentials(
  user: ReturnType<typeof userEvent.setup>,
): Promise<void> {
  await user.type(screen.getByLabelText('Email'), 'cashier@example.com')
  await user.type(screen.getByLabelText('Mật khẩu'), 'test-password')
}

function createLoginResponse(accessToken: string): LoginResponse {
  return {
    accessToken,
    tokenType: 'Bearer',
    expiresIn: 1800,
    user: { email: 'cashier@example.com' },
  }
}

function createRestorableToken(): string {
  const issuedAt = Math.floor(Date.now() / 1000) - 10
  const payload = {
    sub: 'c43a99f5-b726-43bf-8ebc-fb8c2df67d3e',
    email: 'cashier@example.com',
    iat: issuedAt,
    exp: issuedAt + 1800,
    iss: 'BaoMart',
    aud: 'BaoMart.Web',
  }
  return `${encodeSegment({ alg: 'HS256', typ: 'JWT' })}.${encodeSegment(payload)}.test-signature`
}

function encodeSegment(value: object): string {
  return window
    .btoa(JSON.stringify(value))
    .replace(/=/g, '')
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
}
