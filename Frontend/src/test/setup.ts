import '@testing-library/jest-dom/vitest'
import { beforeEach, vi } from 'vitest'
import { getCurrentUser } from '../services/auth/currentUserService'

// The AuthProvider loads the role from GET /auth/me after sign-in. Tests never reach a real
// Backend: /auth/me is mocked for every test file and defaults to the MANAGER account that
// renderApp signs in (TEST_EMAIL). Individual tests override the role as needed.
vi.mock('../services/auth/currentUserService', () => ({
  getCurrentUser: vi.fn(),
}))

beforeEach(() => {
  vi.mocked(getCurrentUser).mockResolvedValue({ email: 'manager@example.com', roleCode: 'MANAGER' })
})
