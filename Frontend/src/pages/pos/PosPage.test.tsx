import { act, cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listPosProducts } from '../../services/sales/posService'
import { checkout } from '../../services/sales/salesService'
import type { SalesOrder } from '../../types/sales'
import { apiError, page, renderApp } from '../../test/renderApp'
import { completedOrder, posMilk, posRice, posSoldOut } from '../../test/salesFixtures'

vi.mock('../../services/sales/posService', () => ({ listPosProducts: vi.fn() }))
vi.mock('../../services/sales/salesService', () => ({
  checkout: vi.fn(),
  listSalesOrders: vi.fn(),
  getSalesOrder: vi.fn(),
}))

type User = ReturnType<typeof userEvent.setup>

async function addToCart(user: User, name: string, times = 1) {
  for (let index = 0; index < times; index++) {
    await user.click(await screen.findByRole('button', { name: `Thêm ${name} vào giỏ` }))
  }
}

function cart() {
  return within(screen.getByRole('complementary', { name: 'Giỏ hàng' }))
}

async function openAndConfirm(user: User) {
  await user.click(cart().getByRole('button', { name: 'Thanh toán' }))
  const dialog = screen.getByRole('dialog', { name: 'Xác nhận thanh toán' })
  await user.click(within(dialog).getByRole('button', { name: 'Xác nhận thanh toán' }))
}

describe('POS page', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listPosProducts).mockResolvedValue(page([posMilk, posRice, posSoldOut]))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('shows a loading state, then products with SKU, barcode, unit, price and stock', async () => {
    renderApp('/pos')

    expect(screen.getByText('Đang tải sản phẩm...')).toBeInTheDocument()
    const list = within(await screen.findByRole('list', { name: 'Danh sách sản phẩm' }))
    expect(list.getByText('Sữa tươi')).toBeInTheDocument()
    expect(list.getByText('MILK-001')).toBeInTheDocument()
    expect(list.getByText('8930000000017')).toBeInTheDocument()
    expect(list.getByText('Còn 5 hộp')).toBeInTheDocument()
    expect(list.getByText(/32\.000/)).toBeInTheDocument()
    expect(listPosProducts).toHaveBeenCalledWith({ page: 1, pageSize: 20, search: '' })
  })

  it('searches by name or SKU with debounce and by exact barcode', async () => {
    const user = userEvent.setup()
    renderApp('/pos')
    await screen.findByText('Sữa tươi')

    await user.type(screen.getByRole('searchbox', { name: 'Tìm sản phẩm theo tên hoặc SKU' }), 'RICE')
    await waitFor(() => expect(listPosProducts).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, search: 'RICE' }))
    expect(listPosProducts).not.toHaveBeenCalledWith({ page: 1, pageSize: 20, search: 'R' })

    await user.type(screen.getByLabelText('Mã vạch'), '8930000000017{Enter}')
    await waitFor(() =>
      expect(listPosProducts).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, barcode: '8930000000017' }),
    )
    await user.click(screen.getByRole('button', { name: 'Bỏ lọc mã vạch' }))
    await waitFor(() => expect(listPosProducts).toHaveBeenLastCalledWith({ page: 1, pageSize: 20, search: 'RICE' }))
  })

  it('shows empty and error states and retries', async () => {
    vi.mocked(listPosProducts).mockRejectedValueOnce(apiError(500, 'System.InvalidOperationException'))
    const user = userEvent.setup()
    renderApp('/pos')

    expect(await screen.findByText('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')).toBeInTheDocument()
    expect(screen.queryByText(/InvalidOperationException/)).not.toBeInTheDocument()
    vi.mocked(listPosProducts).mockResolvedValueOnce(page([]))
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByText('Chưa có sản phẩm đang kinh doanh')).toBeInTheDocument()
  })

  it('adds, increases, decreases and removes cart lines with a display total', async () => {
    const user = userEvent.setup()
    renderApp('/pos')

    await addToCart(user, 'Sữa tươi', 2)
    await addToCart(user, 'Gạo ST25')
    expect(cart().getByLabelText('Số lượng Sữa tươi')).toHaveValue('2')
    expect(screen.getByTestId('cart-total')).toHaveTextContent('92.500')

    await user.click(cart().getByRole('button', { name: 'Tăng số lượng Sữa tươi' }))
    expect(cart().getByLabelText('Số lượng Sữa tươi')).toHaveValue('3')
    expect(screen.getByTestId(`cart-line-total-${posMilk.productId}`)).toHaveTextContent('96.000')

    await user.click(cart().getByRole('button', { name: 'Giảm số lượng Sữa tươi' }))
    expect(cart().getByLabelText('Số lượng Sữa tươi')).toHaveValue('2')
    await user.click(cart().getByRole('button', { name: 'Giảm số lượng Sữa tươi' }))
    expect(cart().getByRole('button', { name: 'Giảm số lượng Sữa tươi' })).toBeDisabled()

    const quantity = cart().getByLabelText('Số lượng Gạo ST25')
    await user.clear(quantity)
    await user.type(quantity, '1.255')
    expect(screen.getByTestId(`cart-line-total-${posRice.productId}`)).toHaveTextContent('35.767,5')

    await user.click(cart().getByRole('button', { name: 'Xóa Gạo ST25 khỏi giỏ' }))
    expect(cart().queryByLabelText('Số lượng Gạo ST25')).not.toBeInTheDocument()
    expect(screen.getByTestId('cart-total')).toHaveTextContent('32.000')
  })

  it('does not add sold-out products or exceed the sellable stock', async () => {
    const user = userEvent.setup()
    renderApp('/pos')

    expect(await screen.findByRole('button', { name: 'Trứng gà hết hàng' })).toBeDisabled()
    await addToCart(user, 'Gạo ST25', 2)
    expect(screen.getByRole('button', { name: 'Thêm Gạo ST25 vào giỏ' })).toBeDisabled()
    expect(cart().getByRole('button', { name: 'Tăng số lượng Gạo ST25' })).toBeDisabled()

    const quantity = cart().getByLabelText('Số lượng Gạo ST25')
    await user.clear(quantity)
    await user.type(quantity, '3')
    expect(cart().getByText('Chỉ còn 2 kg có thể bán.')).toBeInTheDocument()
    expect(cart().getByRole('button', { name: 'Thanh toán' })).toBeDisabled()

    await user.clear(quantity)
    await user.type(quantity, '0')
    expect(cart().getByText('Số lượng phải lớn hơn 0, tối đa 3 chữ số thập phân.')).toBeInTheDocument()
    expect(cart().getByRole('button', { name: 'Thanh toán' })).toBeDisabled()
  })

  it('cannot check out an empty cart', async () => {
    renderApp('/pos')
    await screen.findByText('Sữa tươi')

    expect(cart().getByRole('button', { name: 'Thanh toán' })).toBeDisabled()
    expect(cart().getByText('Thêm sản phẩm để thanh toán.')).toBeInTheDocument()
    expect(checkout).not.toHaveBeenCalled()
  })

  it('checks out with QR once, shows the order and clears the cart', async () => {
    let resolveCheckout: (order: SalesOrder) => void = () => undefined
    vi.mocked(checkout).mockReturnValue(new Promise((resolve) => (resolveCheckout = resolve)))
    const user = userEvent.setup()
    renderApp('/pos')

    await addToCart(user, 'Sữa tươi', 2)
    await addToCart(user, 'Gạo ST25')
    await user.click(cart().getByRole('radio', { name: 'Chuyển khoản QR' }))
    await user.click(cart().getByRole('button', { name: 'Thanh toán' }))
    const dialog = screen.getByRole('dialog', { name: 'Xác nhận thanh toán' })
    expect(within(dialog).getByTestId('confirm-total')).toHaveTextContent('92.500')
    expect(checkout).not.toHaveBeenCalled()

    await user.dblClick(within(dialog).getByRole('button', { name: 'Xác nhận thanh toán' }))
    expect(within(dialog).getByRole('button', { name: 'Đang thanh toán...' })).toBeDisabled()
    expect(checkout).toHaveBeenCalledTimes(1)
    expect(checkout).toHaveBeenCalledWith({
      lines: [
        { productId: posMilk.productId, quantity: 2 },
        { productId: posRice.productId, quantity: 1 },
      ],
      paymentMethod: 'QR',
    })

    const callsBefore = vi.mocked(listPosProducts).mock.calls.length
    await act(async () => resolveCheckout(completedOrder))
    const success = await screen.findByRole('dialog', { name: 'Thanh toán thành công' })
    expect(within(success).getAllByText(completedOrder.orderCode).length).toBeGreaterThan(0)
    expect(within(success).getByText('Hoàn tất')).toBeInTheDocument()
    expect(within(success).getByText('Chuyển khoản QR')).toBeInTheDocument()
    expect(within(success).getByText(/92\.500/)).toBeInTheDocument()
    expect(within(success).getByRole('link', { name: 'Xem chi tiết đơn' })).toHaveAttribute(
      'href',
      `/sales/${completedOrder.salesOrderId}`,
    )
    expect(cart().getByText('Giỏ hàng trống')).toBeInTheDocument()
    expect(cart().getByRole('button', { name: 'Thanh toán' })).toBeDisabled()
    await waitFor(() => expect(vi.mocked(listPosProducts).mock.calls.length).toBeGreaterThan(callsBefore))
    expect(checkout).toHaveBeenCalledTimes(1)
  })

  it('uses CASH by default', async () => {
    vi.mocked(checkout).mockResolvedValue({ ...completedOrder, payment: { ...completedOrder.payment!, paymentMethod: 'CASH' } })
    const user = userEvent.setup()
    renderApp('/pos')

    await addToCart(user, 'Sữa tươi')
    expect(cart().getByRole('radio', { name: 'Tiền mặt' })).toBeChecked()
    await openAndConfirm(user)

    await waitFor(() =>
      expect(checkout).toHaveBeenCalledWith({ lines: [{ productId: posMilk.productId, quantity: 1 }], paymentMethod: 'CASH' }),
    )
  })

  it('keeps the cart and shows a permission message on 403', async () => {
    vi.mocked(checkout).mockRejectedValue(apiError(403, 'The account is not linked to an active employee.'))
    const user = userEvent.setup()
    renderApp('/pos')

    await addToCart(user, 'Sữa tươi')
    await openAndConfirm(user)

    expect(await cart().findByText(/Tài khoản chưa được liên kết với nhân viên/)).toBeInTheDocument()
    expect(cart().getByLabelText('Số lượng Sữa tươi')).toHaveValue('1')
    expect(screen.queryByText('private server detail')).not.toBeInTheDocument()
  })

  it('on 409 keeps the cart, reloads stock and flags the affected line', async () => {
    vi.mocked(checkout).mockRejectedValue({
      response: { status: 409, data: { title: 'Insufficient sellable stock.', productId: posMilk.productId } },
    })
    const user = userEvent.setup()
    renderApp('/pos')
    await addToCart(user, 'Sữa tươi', 3)

    // After the conflict the Backend reports only 1 sellable unit.
    vi.mocked(listPosProducts).mockResolvedValue(page([{ ...posMilk, availableQuantity: 1 }, posRice, posSoldOut]))
    await openAndConfirm(user)

    expect(await cart().findByText(/Không đủ hàng để bán/)).toBeInTheDocument()
    expect(await cart().findByText('Chỉ còn 1 hộp có thể bán.')).toBeInTheDocument()
    expect(cart().getByLabelText('Số lượng Sữa tươi')).toHaveValue('3')
    expect(cart().getByRole('button', { name: 'Thanh toán' })).toBeDisabled()
    expect(listPosProducts).toHaveBeenCalledWith({ page: 1, pageSize: 20, search: posMilk.sku })
    expect(checkout).toHaveBeenCalledTimes(1)
  })

  it('does not retry after a network error and warns that the result is unknown', async () => {
    vi.mocked(checkout).mockRejectedValue(new Error('Network Error'))
    const user = userEvent.setup()
    renderApp('/pos')

    await addToCart(user, 'Sữa tươi')
    await openAndConfirm(user)

    expect(await cart().findByText(/chưa rõ đơn hàng đã được tạo hay chưa/)).toBeInTheDocument()
    expect(cart().getByLabelText('Số lượng Sữa tươi')).toHaveValue('1')
    expect(checkout).toHaveBeenCalledTimes(1)
  })
})
