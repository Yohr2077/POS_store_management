import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getProduct } from '../services/catalog/productService'
import { listInventory, listStockMovements } from '../services/inventory/inventoryService'
import type { InventoryItem } from '../types/inventory'
import { apiError, page, renderApp } from '../test/renderApp'
import { milk, storeDate } from '../test/purchasingFixtures'

vi.mock('../services/inventory/inventoryService', () => ({
  listInventory: vi.fn(),
  listStockMovements: vi.fn(),
}))
vi.mock('../services/catalog/productService', () => ({
  listProducts: vi.fn(),
  getProduct: vi.fn(),
  createProduct: vi.fn(),
  updateProduct: vi.fn(),
  setProductActive: vi.fn(),
}))

const item: InventoryItem = {
  productId: milk.productId,
  sku: milk.sku,
  productName: milk.name,
  quantityOnHand: 17,
  updatedAt: '2026-12-01T05:00:00Z',
  lots: [
    { lotId: 'l1', lotCode: 'L-VALID', expiryDate: storeDate(10), supplierId: null, quantityOnHand: 10, updatedAt: '2026-12-01T05:00:00Z' },
    { lotId: 'l2', lotCode: 'L-EXPIRED', expiryDate: storeDate(-1), supplierId: null, quantityOnHand: 4, updatedAt: '2026-11-01T05:00:00Z' },
    { lotId: 'l3', lotCode: 'L-NONE', expiryDate: null, supplierId: null, quantityOnHand: 3, updatedAt: '2026-11-15T05:00:00Z' },
  ],
}

describe('Inventory page', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listInventory).mockResolvedValue(page([item]))
    vi.mocked(getProduct).mockResolvedValue(milk)
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('shows a loading state, then SKU, name, unit and total stock', async () => {
    renderApp('/inventory')

    expect(screen.getByRole('status')).toHaveTextContent('Đang tải dữ liệu...')
    const row = (await screen.findByText('Sữa tươi')).closest('tr')!
    expect(within(row).getByText('MILK-001')).toBeInTheDocument()
    expect(within(row).getByText('17')).toBeInTheDocument()
    expect(await within(row).findByText('hộp')).toBeInTheDocument()
    expect(within(row).getByText('1 lô hết hạn còn tồn')).toBeInTheDocument()
  })

  it('expands lots with valid, expired and no-expiry states and filters them', async () => {
    const user = userEvent.setup()
    renderApp('/inventory')

    await user.click(await screen.findByRole('button', { name: 'Xem lô của Sữa tươi' }))
    const lots = screen.getByRole('table', { name: 'Lô của Sữa tươi' })
    expect(within(within(lots).getByText('L-VALID').closest('tr')!).getByText('Còn hạn')).toBeInTheDocument()
    expect(within(within(lots).getByText('L-EXPIRED').closest('tr')!).getByText('Hết hạn')).toBeInTheDocument()
    expect(within(within(lots).getByText('L-NONE').closest('tr')!).getByText('Không có HSD')).toBeInTheDocument()

    await user.selectOptions(screen.getByRole('combobox', { name: 'Lọc lô theo hạn sử dụng' }), 'expired')
    const filtered = screen.getByRole('table', { name: 'Lô của Sữa tươi' })
    expect(within(filtered).getByText('L-EXPIRED')).toBeInTheDocument()
    expect(within(filtered).queryByText('L-VALID')).not.toBeInTheDocument()
  })

  it('searches through the API', async () => {
    const user = userEvent.setup()
    renderApp('/inventory')
    await screen.findByText('Sữa tươi')

    await user.type(screen.getByRole('searchbox', { name: 'Tìm sản phẩm trong kho' }), 'MILK')
    await waitFor(() => expect(listInventory).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, search: 'MILK' }))
  })

  it('shows stock movement history', async () => {
    vi.mocked(listStockMovements).mockResolvedValue(
      page([
        {
          stockMovementId: 'm1', productId: milk.productId, sku: milk.sku, productName: milk.name, receivingId: 'r1',
          quantityChange: 10, createdBy: 'u1', createdAt: '2026-12-01T05:00:00Z', lotId: 'l1', lotCode: 'L-VALID',
          expiryDate: storeDate(10), movementType: 'RECEIPT', salesOrderId: null,
        },
        {
          stockMovementId: 'm2', productId: milk.productId, sku: milk.sku, productName: milk.name, receivingId: null,
          quantityChange: 2, createdBy: 'u1', createdAt: '2026-12-01T06:00:00Z', lotId: 'l1', lotCode: 'L-VALID',
          expiryDate: storeDate(10), movementType: 'SALE', salesOrderId: 's1',
        },
      ]),
    )
    const user = userEvent.setup()
    renderApp('/inventory')

    await user.click(await screen.findByRole('button', { name: 'Lịch sử nhập xuất Sữa tươi' }))
    const dialog = screen.getByRole('dialog', { name: 'Lịch sử nhập xuất' })
    expect(await within(dialog).findByText('+10')).toBeInTheDocument()
    expect(within(dialog).getByText('−2')).toBeInTheDocument()
    expect(within(dialog).getByText('Nhập hàng')).toBeInTheDocument()
    expect(within(dialog).getByText('Bán hàng')).toBeInTheDocument()
    expect(listStockMovements).toHaveBeenCalledWith({ productId: milk.productId, page: 1, pageSize: 10 })
  })

  it('shows an empty state', async () => {
    vi.mocked(listInventory).mockResolvedValue(page([]))
    renderApp('/inventory')

    expect(await screen.findByText('Kho chưa có hàng')).toBeInTheDocument()
  })

  it('shows an error with retry, and a permission message without retry', async () => {
    vi.mocked(listInventory).mockRejectedValueOnce(apiError(500, 'SqlException: deadlock'))
    const user = userEvent.setup()
    renderApp('/inventory')

    expect(await screen.findByText('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')).toBeInTheDocument()
    expect(screen.queryByText(/SqlException/)).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByText('Sữa tươi')).toBeInTheDocument()

    cleanup()
    vi.mocked(listInventory).mockReset()
    vi.mocked(listInventory).mockRejectedValue(apiError(403))
    renderApp('/inventory')
    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()
    expect(listInventory).toHaveBeenCalledTimes(1)
  })
})
