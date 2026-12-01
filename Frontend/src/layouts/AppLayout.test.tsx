import { cleanup, render, screen, waitFor, within } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import ComingSoonPage from '../pages/ComingSoonPage'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listCategories } from '../services/catalog/categoryService'
import { ACCESS_TOKEN_STORAGE_KEY } from '../services/auth/authSession'
import { getCurrentUser } from '../services/auth/currentUserService'
import { TEST_EMAIL, page, renderApp } from '../test/renderApp'

vi.mock('../services/catalog/categoryService', () => ({
  listCategories: vi.fn(),
  createCategory: vi.fn(),
  updateCategory: vi.fn(),
  setCategoryActive: vi.fn(),
}))

const MENU = ['Tổng quan', 'Sản phẩm', 'Danh mục', 'Nhà cung cấp', 'Nhập hàng', 'Tồn kho', 'POS', 'Lịch sử bán hàng']
// The signed-in test account is a MANAGER (from the mocked GET /auth/me), who also sees Employees.
const MANAGER_MENU = [...MENU, 'Nhân viên']

describe('App shell', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listCategories).mockResolvedValue(page([]))
  })

  afterEach(() => {
    cleanup()
    window.sessionStorage.clear()
    vi.clearAllMocks()
  })

  it('redirects unauthenticated users from every protected route to Login', async () => {
    for (const path of ['/products', '/categories', '/suppliers', '/purchasing', '/purchasing/new', '/inventory', '/pos']) {
      renderApp(path, { authenticated: false })
      expect(await screen.findByRole('heading', { name: 'Đăng nhập' })).toBeInTheDocument()
      cleanup()
    }
  })

  it('shows the sidebar menu, the signed-in account and a Logout button', async () => {
    renderApp('/dashboard')

    expect(await screen.findByRole('heading', { name: 'Tổng quan' })).toBeInTheDocument()
    const navigation = screen.getByRole('navigation', { name: 'Điều hướng chính' })
    expect(await within(navigation).findByRole('link', { name: 'Nhân viên' })).toBeInTheDocument()
    expect(within(navigation).getAllByRole('link').map((link) => link.textContent?.replace('Sắp có', ''))).toEqual(MANAGER_MENU)
    expect(screen.getByText(TEST_EMAIL)).toBeInTheDocument()
    expect(screen.getByRole('button', { name: 'Đăng xuất' })).toBeInTheDocument()
    expect(window.localStorage.length).toBe(0)
  })

  it('navigates through the sidebar and marks the active item', async () => {
    const user = userEvent.setup()
    renderApp('/dashboard')
    const navigation = await screen.findByRole('navigation', { name: 'Điều hướng chính' })

    await user.click(within(navigation).getByRole('link', { name: 'Danh mục' }))

    expect(await screen.findByRole('heading', { name: 'Danh mục' })).toBeInTheDocument()
    expect(within(navigation).getByRole('link', { name: 'Danh mục' })).toHaveAttribute('aria-current', 'page')
    expect(listCategories).toHaveBeenCalled()
  })

  it('logs out from the header and returns to Login', async () => {
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByRole('heading', { name: 'Danh mục' })

    await user.click(screen.getByRole('button', { name: 'Đăng xuất' }))

    expect(await screen.findByRole('heading', { name: 'Đăng nhập' })).toBeInTheDocument()
    expect(window.sessionStorage.getItem(ACCESS_TOKEN_STORAGE_KEY)).toBeNull()
  })

  it('marks every menu module as available', async () => {
    renderApp('/dashboard')
    const navigation = await screen.findByRole('navigation', { name: 'Điều hướng chính' })

    expect(within(navigation).queryByText('Sắp có')).not.toBeInTheDocument()
  })

  it.each([
    ['ADMIN', ['Tổng quan', 'Tài khoản']],
    ['MANAGER', MANAGER_MENU],
    ['CASHIER', MENU],
    ['WAREHOUSE_STAFF', MENU],
  ])('shows the %s menu from GET /auth/me', async (roleCode, expected) => {
    vi.mocked(getCurrentUser).mockResolvedValue({ email: TEST_EMAIL, roleCode })
    renderApp('/dashboard')
    const navigation = await screen.findByRole('navigation', { name: 'Điều hướng chính' })
    await waitFor(() => expect(getCurrentUser).toHaveBeenCalledTimes(1))
    await waitFor(() =>
      expect(within(navigation).getAllByRole('link').map((link) => link.textContent?.replace('Sắp có', ''))).toEqual(expected),
    )
    if (roleCode === 'ADMIN') {
      expect(within(navigation).getByRole('link', { name: 'Tài khoản' })).toHaveAttribute('href', '/accounts')
    }
    if (roleCode === 'MANAGER') {
      expect(within(navigation).getByRole('link', { name: 'Nhân viên' })).toHaveAttribute('href', '/employees')
    }
  })

  it.each([
    ['/employees', 'ADMIN'],
    ['/employees', 'CASHIER'],
    ['/employees', 'WAREHOUSE_STAFF'],
    ['/accounts', 'MANAGER'],
    ['/accounts', 'CASHIER'],
    ['/accounts', 'WAREHOUSE_STAFF'],
  ])('blocks direct access to %s for %s with a 403 page', async (path, roleCode) => {
    vi.mocked(getCurrentUser).mockResolvedValue({ email: TEST_EMAIL, roleCode })
    renderApp(path)
    expect(await screen.findByText('403 — Bạn không có quyền truy cập trang này')).toBeInTheDocument()
  })

  it.each(['/employees', '/accounts'])('blocks %s when the role cannot be determined', async (path) => {
    vi.mocked(getCurrentUser).mockRejectedValue(new Error('network down'))
    renderApp(path)
    expect(await screen.findByText('403 — Bạn không có quyền truy cập trang này')).toBeInTheDocument()
  })

  it('hides role-restricted menus when /auth/me fails and never stores the role', async () => {
    vi.mocked(getCurrentUser).mockRejectedValue(new Error('network down'))
    renderApp('/dashboard')
    const navigation = await screen.findByRole('navigation', { name: 'Điều hướng chính' })
    await waitFor(() => expect(getCurrentUser).toHaveBeenCalled())
    expect(within(navigation).queryByRole('link', { name: 'Nhân viên' })).not.toBeInTheDocument()
    expect(within(navigation).getAllByRole('link')).toHaveLength(MENU.length)
    expect(window.localStorage.length).toBe(0)
    expect(Object.keys(window.sessionStorage)).toEqual([ACCESS_TOKEN_STORAGE_KEY])
  })

  it('does not call /auth/me for signed-out visitors', async () => {
    renderApp('/dashboard', { authenticated: false })
    expect(await screen.findByRole('heading', { name: 'Đăng nhập' })).toBeInTheDocument()
    expect(getCurrentUser).not.toHaveBeenCalled()
  })

  it('keeps an honest placeholder page without fake actions', () => {
    render(
      <MemoryRouter>
        <ComingSoonPage title="Báo cáo" />
      </MemoryRouter>,
    )

    expect(screen.getByRole('heading', { name: 'Báo cáo' })).toBeInTheDocument()
    expect(screen.getByText('Chức năng đang được hoàn thiện')).toBeInTheDocument()
    expect(screen.queryByRole('button')).not.toBeInTheDocument()
  })
})
