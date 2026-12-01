import { act, cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listProducts } from '../../services/catalog/productService'
import { listSuppliers } from '../../services/catalog/supplierService'
import { createPurchase, getPurchase, updatePurchase } from '../../services/purchasing/purchaseService'
import { getReceiving } from '../../services/purchasing/receivingService'
import type { Purchase } from '../../types/purchasing'
import { apiError, page, renderApp } from '../../test/renderApp'
import { candy, draftPurchase, milk, supplier } from '../../test/purchasingFixtures'

vi.mock('../../services/purchasing/purchaseService', () => ({
  listPurchases: vi.fn(),
  getPurchase: vi.fn(),
  createPurchase: vi.fn(),
  updatePurchase: vi.fn(),
  cancelPurchase: vi.fn(),
}))
vi.mock('../../services/purchasing/receivingService', () => ({
  getReceiving: vi.fn(),
  createReceiving: vi.fn(),
  updateReceiving: vi.fn(),
  cancelDraftReceiving: vi.fn(),
  cancelZeroReceipt: vi.fn(),
  confirmReceiving: vi.fn(),
}))
vi.mock('../../services/catalog/supplierService', () => ({
  listSuppliers: vi.fn(),
  createSupplier: vi.fn(),
  updateSupplier: vi.fn(),
  setSupplierActive: vi.fn(),
}))
vi.mock('../../services/catalog/productService', () => ({
  listProducts: vi.fn(),
  getProduct: vi.fn(),
  createProduct: vi.fn(),
  updateProduct: vi.fn(),
  setProductActive: vi.fn(),
}))

async function addProduct(user: ReturnType<typeof userEvent.setup>, term: string, name: string) {
  const searchBox = screen.getByLabelText('Thêm sản phẩm')
  await user.clear(searchBox)
  await user.type(searchBox, term)
  await user.click(await screen.findByRole('button', { name: `Thêm ${name}` }))
}

describe('Purchase form', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listSuppliers).mockResolvedValue(page([supplier]))
    vi.mocked(listProducts).mockImplementation(async (query) =>
      page([milk, candy].filter((product) => product.name.includes(query?.search ?? '') || product.sku.includes(query?.search ?? ''))),
    )
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('adds and removes lines and shows line totals and the purchase total', async () => {
    const user = userEvent.setup()
    renderApp('/purchasing/new')
    await screen.findByRole('heading', { name: 'Tạo phiếu mua hàng' })

    await addProduct(user, 'Sữa', 'Sữa tươi')
    await addProduct(user, 'Kẹo', 'Kẹo dừa')
    expect(listProducts).toHaveBeenCalledWith({ page: 1, pageSize: 8, search: 'Kẹo', isActive: true })

    const quantityMilk = screen.getByLabelText('Số lượng Sữa tươi')
    await user.clear(quantityMilk)
    await user.type(quantityMilk, '2.5')
    await user.type(screen.getByLabelText('Đơn giá Sữa tươi'), '12500')
    const quantityCandy = screen.getByLabelText('Số lượng Kẹo dừa')
    await user.clear(quantityCandy)
    await user.type(quantityCandy, '3')
    await user.type(screen.getByLabelText('Đơn giá Kẹo dừa'), '0.5')

    expect(screen.getByTestId(`line-total-${milk.productId}`)).toHaveTextContent('31.250')
    expect(screen.getByTestId(`line-total-${candy.productId}`)).toHaveTextContent('1,5')
    expect(screen.getByTestId('purchase-total')).toHaveTextContent('31.251,5')

    // A product already in the purchase cannot be added twice.
    await user.clear(screen.getByLabelText('Thêm sản phẩm'))
    await user.type(screen.getByLabelText('Thêm sản phẩm'), 'Sữa')
    expect(await screen.findByRole('button', { name: 'Sữa tươi đã có trong phiếu' })).toBeDisabled()

    await user.click(screen.getByRole('button', { name: 'Xóa Kẹo dừa' }))
    expect(screen.queryByLabelText('Số lượng Kẹo dừa')).not.toBeInTheDocument()
    expect(screen.getByTestId('purchase-total')).toHaveTextContent('31.250')
  })

  it('validates supplier, lines, quantity and unit cost before calling the API', async () => {
    const user = userEvent.setup()
    renderApp('/purchasing/new')
    await screen.findByRole('heading', { name: 'Tạo phiếu mua hàng' })

    await user.click(screen.getByRole('button', { name: 'Tạo phiếu' }))
    expect(await screen.findByText('Vui lòng chọn nhà cung cấp.')).toBeInTheDocument()
    expect(screen.getByText('Phiếu cần ít nhất một sản phẩm.')).toBeInTheDocument()

    await addProduct(user, 'Sữa', 'Sữa tươi')
    const quantity = screen.getByLabelText('Số lượng Sữa tươi')
    await user.clear(quantity)
    await user.type(quantity, '1.0005')
    await user.type(screen.getByLabelText('Đơn giá Sữa tươi'), '-5')
    await user.click(screen.getByRole('button', { name: 'Tạo phiếu' }))

    expect(await screen.findByText('Số lượng phải lớn hơn 0, tối đa 3 chữ số thập phân.')).toBeInTheDocument()
    expect(screen.getByText('Đơn giá không âm, tối đa 2 chữ số thập phân.')).toBeInTheDocument()
    expect(createPurchase).not.toHaveBeenCalled()
  })

  it('creates a purchase once even when the submit button is double-clicked', async () => {
    let resolveCreate: (purchase: Purchase) => void = () => undefined
    vi.mocked(createPurchase).mockReturnValue(new Promise((resolve) => (resolveCreate = resolve)))
    vi.mocked(getPurchase).mockResolvedValue(draftPurchase)
    const user = userEvent.setup()
    renderApp('/purchasing/new')
    await screen.findByRole('heading', { name: 'Tạo phiếu mua hàng' })

    await user.selectOptions(screen.getByLabelText(/Nhà cung cấp/), supplier.supplierId)
    await addProduct(user, 'Sữa', 'Sữa tươi')
    const quantity = screen.getByLabelText('Số lượng Sữa tươi')
    await user.clear(quantity)
    await user.type(quantity, '10')
    await user.type(screen.getByLabelText('Đơn giá Sữa tươi'), '25000')
    await user.dblClick(screen.getByRole('button', { name: 'Tạo phiếu' }))

    expect(screen.getByRole('button', { name: 'Đang lưu...' })).toBeDisabled()
    expect(createPurchase).toHaveBeenCalledTimes(1)
    expect(createPurchase).toHaveBeenCalledWith({
      supplierId: supplier.supplierId,
      lines: [{ productId: milk.productId, orderedQuantity: 10, unitCost: 25000 }],
    })

    await act(async () => resolveCreate(draftPurchase))
    expect(await screen.findByRole('heading', { name: 'Phiếu mua hàng PO-0B0B0B0B' })).toBeInTheDocument()
    expect(screen.getByText('Đã tạo phiếu mua hàng.')).toBeInTheDocument()
  })

  it('edits a draft purchase and shows Backend 409 and inactive-supplier errors', async () => {
    vi.mocked(getPurchase).mockResolvedValue(draftPurchase)
    vi.mocked(getReceiving).mockResolvedValue(undefined as never)
    vi.mocked(updatePurchase)
      .mockRejectedValueOnce(apiError(409, 'The purchase order conflicts with an existing operation.'))
      .mockRejectedValueOnce(apiError(400, 'The supplier is inactive.'))
      .mockResolvedValueOnce(draftPurchase)
    const user = userEvent.setup()
    renderApp(`/purchasing/${draftPurchase.purchaseId}/edit`)

    const quantity = await screen.findByLabelText('Số lượng Sữa tươi')
    expect(quantity).toHaveValue('10')
    await user.clear(quantity)
    await user.type(quantity, '12')
    await user.click(screen.getByRole('button', { name: 'Lưu thay đổi' }))
    expect(await screen.findByText(/đã có phiếu nhận hàng đang xử lý/)).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Lưu thay đổi' }))
    const supplierField = screen.getByLabelText(/Nhà cung cấp/)
    expect(await screen.findByText('Nhà cung cấp đã ngừng hợp tác.')).toBeInTheDocument()
    expect(supplierField).toHaveAttribute('aria-invalid', 'true')

    await user.click(screen.getByRole('button', { name: 'Lưu thay đổi' }))
    expect(await screen.findByText('Đã cập nhật phiếu mua hàng.')).toBeInTheDocument()
    expect(updatePurchase).toHaveBeenLastCalledWith(draftPurchase.purchaseId, {
      supplierId: supplier.supplierId,
      lines: [
        { productId: milk.productId, orderedQuantity: 12, unitCost: 25000 },
        { productId: candy.productId, orderedQuantity: 5, unitCost: 10000 },
      ],
    })
  })

  it('refuses to edit a purchase that is no longer a draft', async () => {
    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, status: 'RECEIVED' })
    renderApp(`/purchasing/${draftPurchase.purchaseId}/edit`)

    expect(await screen.findByText('Phiếu không còn ở trạng thái nháp')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Lưu thay đổi' })).not.toBeInTheDocument()
    expect(within(screen.getByRole('main')).queryByRole('textbox')).not.toBeInTheDocument()
  })
})
