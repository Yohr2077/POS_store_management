import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { getSalesOrder, listSalesOrders } from '../../services/sales/salesService'
import type { SalesOrderListItem } from '../../types/sales'
import { apiError, page, renderApp } from '../../test/renderApp'
import { completedOrder } from '../../test/salesFixtures'

vi.mock('../../services/sales/salesService', () => ({
  checkout: vi.fn(),
  listSalesOrders: vi.fn(),
  getSalesOrder: vi.fn(),
}))

const listItem: SalesOrderListItem = {
  salesOrderId: completedOrder.salesOrderId,
  orderCode: completedOrder.orderCode,
  employeeId: completedOrder.employeeId,
  employeeName: completedOrder.employeeName,
  createdAt: completedOrder.createdAt,
  totalAmount: completedOrder.totalAmount,
  status: 'COMPLETED',
  paymentMethod: 'QR',
}

describe('Sales list', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listSalesOrders).mockResolvedValue(page([listItem], { totalItems: 41, totalPages: 3 }))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('lists order code, time, seller, payment, total and status with a detail link', async () => {
    renderApp('/sales')

    const row = (await screen.findByText(completedOrder.orderCode)).closest('tr')!
    expect(within(row).getByText('01/12/2026 10:15')).toBeInTheDocument()
    expect(within(row).getByText('Nguyễn Thu Ngân')).toBeInTheDocument()
    expect(within(row).getByText('Chuyển khoản QR')).toBeInTheDocument()
    expect(within(row).getByText(/92\.500/)).toBeInTheDocument()
    expect(within(row).getByText('Hoàn tất')).toBeInTheDocument()
    expect(within(row).getByRole('link', { name: `Xem đơn ${completedOrder.orderCode}` })).toHaveAttribute(
      'href',
      `/sales/${completedOrder.salesOrderId}`,
    )
    expect(listSalesOrders).toHaveBeenCalledWith({ page: 1, pageSize: 20 })
  })

  it('pages through the API', async () => {
    const user = userEvent.setup()
    renderApp('/sales')
    await screen.findByText(completedOrder.orderCode)

    await user.click(screen.getByRole('button', { name: 'Sau' }))
    await waitFor(() => expect(listSalesOrders).toHaveBeenLastCalledWith({ page: 2, pageSize: 20 }))
  })

  it('shows loading, empty and error states with retry, and 403 without retry', async () => {
    vi.mocked(listSalesOrders).mockRejectedValueOnce(new Error('Network Error'))
    const user = userEvent.setup()
    renderApp('/sales')

    expect(screen.getByRole('status')).toHaveTextContent('Đang tải dữ liệu...')
    expect(await screen.findByText(/Không thể kết nối tới máy chủ/)).toBeInTheDocument()
    vi.mocked(listSalesOrders).mockResolvedValueOnce(page([]))
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByText('Chưa có đơn hàng nào')).toBeInTheDocument()

    cleanup()
    vi.mocked(listSalesOrders).mockReset()
    vi.mocked(listSalesOrders).mockRejectedValue(apiError(403))
    renderApp('/sales')
    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()
    expect(listSalesOrders).toHaveBeenCalledTimes(1)
  })
})

describe('Sales order detail', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(getSalesOrder).mockResolvedValue(completedOrder)
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
    vi.restoreAllMocks()
  })

  it('shows lines, SKU, quantity, unit price, line totals, lots, payment and status', async () => {
    renderApp(`/sales/${completedOrder.salesOrderId}`)

    expect(await screen.findByRole('heading', { name: `Đơn hàng ${completedOrder.orderCode}` })).toBeInTheDocument()
    expect(getSalesOrder).toHaveBeenCalledWith(completedOrder.salesOrderId)
    const main = within(screen.getByRole('main'))
    const milkRow = main.getAllByText('MILK-001')[0].closest('tr')!
    expect(within(milkRow).getByText('2 hộp')).toBeInTheDocument()
    expect(within(milkRow).getByText(/32\.000/)).toBeInTheDocument()
    expect(within(milkRow).getByText(/64\.000/)).toBeInTheDocument()
    const lots = within(main.getByRole('list', { name: 'Lô xuất của Sữa tươi' }))
    expect(lots.getByText('L-01')).toBeInTheDocument()
    expect(lots.getByText(/HSD 20\/12\/2026/)).toBeInTheDocument()
    expect(main.getByText(/Người bán: Nguyễn Thu Ngân/)).toBeInTheDocument()
    expect(main.getAllByText('Hoàn tất').length).toBeGreaterThan(0)
  })

  it('prints a receipt built only from the order data', async () => {
    const print = vi.spyOn(window, 'print').mockImplementation(() => undefined)
    const user = userEvent.setup()
    renderApp(`/sales/${completedOrder.salesOrderId}`)

    await user.click(await screen.findByRole('button', { name: 'In hóa đơn' }))
    expect(print).toHaveBeenCalledTimes(1)
    const receipt = within(screen.getByRole('region', { name: 'Hóa đơn in', hidden: true }))
    expect(receipt.getByText(`Mã đơn: ${completedOrder.orderCode}`)).toBeInTheDocument()
    expect(receipt.getByText('Thu ngân: Nguyễn Thu Ngân')).toBeInTheDocument()
    expect(receipt.getByText('Tổng cộng')).toBeInTheDocument()
    expect(receipt.getByText(/2 hộp ×/)).toBeInTheDocument()
  })

  it('shows 404 and 403 messages without retry', async () => {
    vi.mocked(getSalesOrder).mockRejectedValueOnce(apiError(404, 'Sales order not found.'))
    renderApp('/sales/unknown-order')

    expect(await screen.findByText('Không tìm thấy đơn hàng hoặc bạn không có quyền xem đơn này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()

    cleanup()
    vi.mocked(getSalesOrder).mockRejectedValueOnce(apiError(403))
    renderApp('/sales/other-order')
    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()
  })

  it('offers retry after a server error', async () => {
    vi.mocked(getSalesOrder).mockRejectedValueOnce(apiError(500, 'NullReferenceException'))
    const user = userEvent.setup()
    renderApp(`/sales/${completedOrder.salesOrderId}`)

    expect(await screen.findByText('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByRole('heading', { name: `Đơn hàng ${completedOrder.orderCode}` })).toBeInTheDocument()
  })
})
