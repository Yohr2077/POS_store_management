import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listCategories } from '../services/catalog/categoryService'
import {
  createProduct,
  listProducts,
  setProductActive,
  updateProduct,
} from '../services/catalog/productService'
import type { Category, Product } from '../types/catalog'
import { apiError, page, renderApp } from '../test/renderApp'

vi.mock('../services/catalog/categoryService', () => ({
  listCategories: vi.fn(),
  createCategory: vi.fn(),
  updateCategory: vi.fn(),
  setCategoryActive: vi.fn(),
}))
vi.mock('../services/catalog/productService', () => ({
  listProducts: vi.fn(),
  createProduct: vi.fn(),
  updateProduct: vi.fn(),
  setProductActive: vi.fn(),
}))

const dairy: Category = {
  categoryId: '11111111-1111-4111-8111-111111111111',
  name: 'Sữa',
  description: null,
  requiresExpiryDate: true,
  isActive: true,
}
const retired: Category = {
  categoryId: '22222222-2222-4222-8222-222222222222',
  name: 'Hàng cũ',
  description: null,
  requiresExpiryDate: false,
  isActive: false,
}
const milk: Product = {
  productId: 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa',
  sku: 'MILK-001',
  barcode: '8930000000017',
  name: 'Sữa tươi 1L',
  description: null,
  categoryId: dairy.categoryId,
  categoryName: dairy.name,
  sellingPrice: 32500,
  unitName: 'hộp',
  isActive: true,
}

describe('Products page', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listProducts).mockResolvedValue(page([milk]))
    vi.mocked(listCategories).mockResolvedValue(page([dairy, retired]))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('lists SKU, name, category, unit, price and status', async () => {
    renderApp('/products')

    const row = (await screen.findByText('Sữa tươi 1L')).closest('tr')!
    expect(within(row).getByText('MILK-001')).toBeInTheDocument()
    expect(within(row).getByText('Mã vạch: 8930000000017')).toBeInTheDocument()
    expect(within(row).getByText('Sữa')).toBeInTheDocument()
    expect(within(row).getByText('hộp')).toBeInTheDocument()
    expect(within(row).getByText(/32\.500/)).toBeInTheDocument()
    expect(within(row).getByText('Đang kinh doanh')).toBeInTheDocument()
  })

  it('filters by search text, category and status', async () => {
    const user = userEvent.setup()
    renderApp('/products')
    await screen.findByText('Sữa tươi 1L')

    await user.type(screen.getByRole('searchbox', { name: 'Tìm sản phẩm' }), 'MILK')
    await user.selectOptions(await screen.findByRole('combobox', { name: 'Lọc theo danh mục' }), dairy.categoryId)
    await user.selectOptions(screen.getByRole('combobox', { name: 'Lọc theo trạng thái' }), 'true')

    await waitFor(() =>
      expect(listProducts).toHaveBeenLastCalledWith({
        page: 1,
        pageSize: 20,
        search: 'MILK',
        isActive: true,
        categoryId: dairy.categoryId,
      }),
    )
  })

  it('validates required fields and the price format before calling the API', async () => {
    const user = userEvent.setup()
    renderApp('/products')
    await screen.findByText('Sữa tươi 1L')

    await user.click(screen.getByRole('button', { name: 'Thêm sản phẩm' }))
    const dialog = screen.getByRole('dialog', { name: 'Thêm sản phẩm' })
    await user.type(within(dialog).getByLabelText(/Giá bán/), '12.345')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await within(dialog).findByText('Vui lòng nhập SKU.')).toBeInTheDocument()
    expect(within(dialog).getByText('Vui lòng nhập tên sản phẩm.')).toBeInTheDocument()
    expect(within(dialog).getByText('Vui lòng nhập đơn vị tính.')).toBeInTheDocument()
    expect(within(dialog).getByText('Vui lòng chọn danh mục.')).toBeInTheDocument()
    expect(within(dialog).getByText('Giá bán phải là số không âm, tối đa 2 chữ số thập phân.')).toBeInTheDocument()
    expect(createProduct).not.toHaveBeenCalled()
  })

  it('creates a product with trimmed values and only active categories offered', async () => {
    vi.mocked(createProduct).mockResolvedValue({ ...milk, productId: 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb' })
    const user = userEvent.setup()
    renderApp('/products')
    await screen.findByText('Sữa tươi 1L')

    await user.click(screen.getByRole('button', { name: 'Thêm sản phẩm' }))
    const dialog = screen.getByRole('dialog', { name: 'Thêm sản phẩm' })
    const categorySelect = within(dialog).getByLabelText(/Danh mục/)
    await waitFor(() => expect(categorySelect).toBeEnabled())
    expect(within(categorySelect).queryByRole('option', { name: /Hàng cũ/ })).not.toBeInTheDocument()

    await user.type(within(dialog).getByLabelText(/SKU/), ' YOG-002 ')
    await user.type(within(dialog).getByLabelText(/Tên sản phẩm/), 'Sữa chua')
    await user.selectOptions(categorySelect, dairy.categoryId)
    expect(within(dialog).getByText(/Danh mục này yêu cầu hạn sử dụng/)).toBeInTheDocument()
    await user.type(within(dialog).getByLabelText(/Đơn vị tính/), 'hũ')
    await user.type(within(dialog).getByLabelText(/Giá bán/), '7500,5')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await screen.findByText('Đã thêm sản phẩm.')).toBeInTheDocument()
    expect(createProduct).toHaveBeenCalledWith({
      sku: 'YOG-002',
      barcode: null,
      name: 'Sữa chua',
      description: null,
      unitName: 'hũ',
      categoryId: dairy.categoryId,
      sellingPrice: 7500.5,
    })
  })

  it('shows duplicate SKU and barcode errors on the matching field', async () => {
    vi.mocked(updateProduct)
      .mockRejectedValueOnce(apiError(409, 'A product with this SKU already exists.'))
      .mockRejectedValueOnce(apiError(409, 'A product with this barcode already exists.'))
    const user = userEvent.setup()
    renderApp('/products')
    await screen.findByText('Sữa tươi 1L')

    await user.click(screen.getByRole('button', { name: 'Sửa sản phẩm Sữa tươi 1L' }))
    const dialog = screen.getByRole('dialog', { name: 'Chỉnh sửa sản phẩm' })
    await waitFor(() => expect(within(dialog).getByLabelText(/Danh mục/)).toBeEnabled())
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    const skuInput = within(dialog).getByLabelText(/SKU/)
    expect(await within(dialog).findByText('SKU đã được dùng cho sản phẩm khác.')).toBeInTheDocument()
    expect(skuInput).toHaveAttribute('aria-invalid', 'true')

    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(await within(dialog).findByText('Mã vạch đã được dùng cho sản phẩm khác.')).toBeInTheDocument()
    expect(within(dialog).getByLabelText(/Mã vạch/)).toHaveAttribute('aria-invalid', 'true')
    expect(updateProduct).toHaveBeenCalledWith(milk.productId, {
      sku: 'MILK-001',
      barcode: '8930000000017',
      name: 'Sữa tươi 1L',
      description: null,
      unitName: 'hộp',
      categoryId: dairy.categoryId,
      sellingPrice: 32500,
    })
  })

  it('toggles the product status', async () => {
    vi.mocked(setProductActive).mockResolvedValue({ ...milk, isActive: false })
    const user = userEvent.setup()
    renderApp('/products')
    await screen.findByText('Sữa tươi 1L')

    await user.click(screen.getByRole('button', { name: 'Ngừng sản phẩm Sữa tươi 1L' }))

    expect(await screen.findByText('Đã ngừng kinh doanh sản phẩm.')).toBeInTheDocument()
    expect(setProductActive).toHaveBeenCalledWith(milk.productId, false)
    expect(within(screen.getByText('Sữa tươi 1L').closest('tr')!).getByText('Ngừng kinh doanh')).toBeInTheDocument()
  })

  it('still lists products when the account cannot read categories', async () => {
    vi.mocked(listCategories).mockRejectedValue(apiError(403))
    renderApp('/products')

    expect(await screen.findByText('Sữa tươi 1L')).toBeInTheDocument()
    await waitFor(() => expect(listCategories).toHaveBeenCalled())
    expect(screen.queryByRole('combobox', { name: 'Lọc theo danh mục' })).not.toBeInTheDocument()
  })
})
