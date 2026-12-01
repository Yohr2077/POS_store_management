import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listPurchases } from '../../services/purchasing/purchaseService'
import { apiError, page, renderApp } from '../../test/renderApp'
import { draftPurchase } from '../../test/purchasingFixtures'

vi.mock('../../services/purchasing/purchaseService', () => ({
  listPurchases: vi.fn(),
  getPurchase: vi.fn(),
  createPurchase: vi.fn(),
  updatePurchase: vi.fn(),
  cancelPurchase: vi.fn(),
}))

describe('Purchases list', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listPurchases).mockResolvedValue(
      page([
        {
          purchaseId: draftPurchase.purchaseId,
          supplierId: draftPurchase.supplierId,
          supplierName: draftPurchase.supplierName,
          status: 'DRAFT',
          totalAmount: 300000,
          createdAt: draftPurchase.createdAt,
        },
        {
          purchaseId: '0b0b0b0b-9999-4000-8000-000000000002',
          supplierId: draftPurchase.supplierId,
          supplierName: 'Bánh Kẹo Hà Nội',
          status: 'RECEIVED',
          totalAmount: 125000.5,
          createdAt: '2026-11-30T10:00:00Z',
        },
      ]),
    )
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('shows code, supplier, date, total and status with a link to the detail', async () => {
    renderApp('/purchasing')

    const row = (await screen.findByText('Công ty Sữa Việt')).closest('tr')!
    expect(within(row).getByText('PO-0B0B0B0B')).toBeInTheDocument()
    expect(within(row).getByText(/300\.000/)).toBeInTheDocument()
    expect(within(row).getByText('Nháp')).toBeInTheDocument()
    expect(within(row).getByText('01/12/2026 10:00')).toBeInTheDocument()
    expect(within(row).getByRole('link', { name: 'Xem phiếu PO-0B0B0B0B' })).toHaveAttribute(
      'href',
      `/purchasing/${draftPurchase.purchaseId}`,
    )
    expect(within(screen.getByText('Bánh Kẹo Hà Nội').closest('tr')!).getByText('Đã nhận hàng')).toBeInTheDocument()
  })

  it('searches by supplier and filters by status through the API', async () => {
    const user = userEvent.setup()
    renderApp('/purchasing')
    await screen.findByText('Công ty Sữa Việt')

    await user.type(screen.getByRole('searchbox', { name: 'Tìm phiếu mua hàng' }), 'Sữa')
    await user.selectOptions(screen.getByRole('combobox', { name: 'Lọc theo trạng thái' }), 'RECEIVED')

    await waitFor(() =>
      expect(listPurchases).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, search: 'Sữa', status: 'RECEIVED' }),
    )
  })

  it('shows a permission message without retrying on 403', async () => {
    vi.mocked(listPurchases).mockRejectedValue(apiError(403))
    renderApp('/purchasing')

    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()
    expect(listPurchases).toHaveBeenCalledTimes(1)
  })

  it('shows an empty state', async () => {
    vi.mocked(listPurchases).mockResolvedValue(page([]))
    renderApp('/purchasing')

    expect(await screen.findByText('Chưa có phiếu mua hàng nào')).toBeInTheDocument()
  })
})
