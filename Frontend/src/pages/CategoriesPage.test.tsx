import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  createCategory,
  listCategories,
  setCategoryActive,
  updateCategory,
} from '../services/catalog/categoryService'
import type { Category } from '../types/catalog'
import { apiError, page, renderApp } from '../test/renderApp'

vi.mock('../services/catalog/categoryService', () => ({
  listCategories: vi.fn(),
  createCategory: vi.fn(),
  updateCategory: vi.fn(),
  setCategoryActive: vi.fn(),
}))

const dairy: Category = {
  categoryId: '11111111-1111-4111-8111-111111111111',
  name: 'Sữa',
  description: 'Sữa tươi và sữa chua',
  requiresExpiryDate: true,
  isActive: true,
}
const household: Category = {
  categoryId: '22222222-2222-4222-8222-222222222222',
  name: 'Gia dụng',
  description: null,
  requiresExpiryDate: false,
  isActive: true,
}

describe('Categories page', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listCategories).mockResolvedValue(page([dairy, household]))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('lists categories with expiry rule and status', async () => {
    renderApp('/categories')

    const row = (await screen.findByText('Sữa')).closest('tr')!
    expect(within(row).getByText('Bắt buộc')).toBeInTheDocument()
    expect(within(row).getByText('Đang hoạt động')).toBeInTheDocument()
    expect(within(screen.getByText('Gia dụng').closest('tr')!).getByText('Không bắt buộc')).toBeInTheDocument()
    expect(listCategories).toHaveBeenCalledWith({ page: 1, pageSize: 20, search: '', isActive: undefined })
  })

  it('searches and filters through the API', async () => {
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByText('Sữa')

    await user.type(screen.getByRole('searchbox', { name: 'Tìm danh mục' }), 'sữa')
    await waitFor(() =>
      expect(listCategories).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, search: 'sữa', isActive: undefined }),
    )
    await user.selectOptions(screen.getByRole('combobox', { name: 'Lọc theo trạng thái' }), 'false')
    await waitFor(() =>
      expect(listCategories).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, search: 'sữa', isActive: false }),
    )
  })

  it('shows an empty state', async () => {
    vi.mocked(listCategories).mockResolvedValue(page([]))
    renderApp('/categories')

    expect(await screen.findByText('Chưa có danh mục nào')).toBeInTheDocument()
  })

  it('validates before calling the API', async () => {
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByText('Sữa')

    await user.click(screen.getByRole('button', { name: 'Thêm danh mục' }))
    await user.click(screen.getByRole('button', { name: 'Lưu' }))

    expect(await screen.findByText('Vui lòng nhập tên danh mục.')).toBeInTheDocument()
    expect(createCategory).not.toHaveBeenCalled()
  })

  it('creates a category and enables RequiresExpiryDate through the update API', async () => {
    const created: Category = { ...household, categoryId: '33333333-3333-4333-8333-333333333333', name: 'Bánh kẹo', description: null }
    vi.mocked(createCategory).mockResolvedValue(created)
    vi.mocked(updateCategory).mockResolvedValue({ ...created, requiresExpiryDate: true })
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByText('Sữa')

    await user.click(screen.getByRole('button', { name: 'Thêm danh mục' }))
    const dialog = screen.getByRole('dialog', { name: 'Thêm danh mục' })
    await user.type(within(dialog).getByLabelText(/Tên danh mục/), '  Bánh kẹo  ')
    await user.click(within(dialog).getByRole('checkbox', { name: /Yêu cầu hạn sử dụng/ }))
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await screen.findByText('Đã thêm danh mục.')).toBeInTheDocument()
    expect(createCategory).toHaveBeenCalledWith({ name: 'Bánh kẹo', description: null })
    expect(updateCategory).toHaveBeenCalledWith(created.categoryId, {
      name: 'Bánh kẹo',
      description: null,
      requiresExpiryDate: true,
    })
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument()
    expect(listCategories).toHaveBeenCalledTimes(2)
  })

  it('edits a category and shows a duplicate-name error from the Backend', async () => {
    vi.mocked(updateCategory).mockRejectedValueOnce(apiError(409, 'A category with this name already exists.'))
    vi.mocked(updateCategory).mockResolvedValueOnce({ ...dairy, name: 'Sữa & trứng' })
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByText('Sữa')

    await user.click(screen.getByRole('button', { name: 'Sửa danh mục Sữa' }))
    const dialog = screen.getByRole('dialog', { name: 'Chỉnh sửa danh mục' })
    const nameInput = within(dialog).getByLabelText(/Tên danh mục/)
    expect(nameInput).toHaveValue('Sữa')
    await user.clear(nameInput)
    await user.type(nameInput, 'Gia dụng')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await within(dialog).findByText('Tên danh mục đã tồn tại.')).toBeInTheDocument()
    expect(screen.queryByText('private server detail')).not.toBeInTheDocument()

    await user.clear(nameInput)
    await user.type(nameInput, 'Sữa & trứng')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await screen.findByText('Đã cập nhật danh mục.')).toBeInTheDocument()
    expect(updateCategory).toHaveBeenLastCalledWith(dairy.categoryId, {
      name: 'Sữa & trứng',
      description: 'Sữa tươi và sữa chua',
      requiresExpiryDate: true,
    })
  })

  it('shows the expiry-policy conflict when enabling RequiresExpiryDate is refused', async () => {
    vi.mocked(updateCategory).mockRejectedValue(
      apiError(409, 'Category cannot require expiry dates while stock is not verifiably assigned to valid lots.'),
    )
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByText('Gia dụng')

    await user.click(screen.getByRole('button', { name: 'Sửa danh mục Gia dụng' }))
    const dialog = screen.getByRole('dialog', { name: 'Chỉnh sửa danh mục' })
    await user.click(within(dialog).getByRole('checkbox', { name: /Yêu cầu hạn sử dụng/ }))
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await within(dialog).findByText(/Không thể bật yêu cầu hạn sử dụng/)).toBeInTheDocument()
  })

  it('toggles the status and reports success', async () => {
    vi.mocked(setCategoryActive).mockResolvedValue({ ...household, isActive: false })
    const user = userEvent.setup()
    renderApp('/categories')
    await screen.findByText('Gia dụng')

    await user.click(screen.getByRole('button', { name: 'Ngừng danh mục Gia dụng' }))

    expect(await screen.findByText('Đã ngừng hoạt động danh mục.')).toBeInTheDocument()
    expect(setCategoryActive).toHaveBeenCalledWith(household.categoryId, false)
    const row = screen.getByText('Gia dụng').closest('tr')!
    expect(within(row).getByText('Ngừng hoạt động')).toBeInTheDocument()
    expect(within(row).getByRole('button', { name: 'Kích hoạt danh mục Gia dụng' })).toBeInTheDocument()
  })

  it('shows a permission message when the account cannot manage categories', async () => {
    vi.mocked(listCategories).mockRejectedValue(apiError(403))
    renderApp('/categories')

    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()
  })

  it('offers a retry after a server error', async () => {
    vi.mocked(listCategories).mockRejectedValueOnce(apiError(500, 'System.Exception: boom'))
    const user = userEvent.setup()
    renderApp('/categories')

    expect(await screen.findByText('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')).toBeInTheDocument()
    expect(screen.queryByText(/System.Exception/)).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByText('Sữa')).toBeInTheDocument()
  })
})
