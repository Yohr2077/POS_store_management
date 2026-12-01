import { act, cleanup, fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listCategories } from '../../services/catalog/categoryService'
import { getProduct } from '../../services/catalog/productService'
import { cancelPurchase, getPurchase } from '../../services/purchasing/purchaseService'
import {
  cancelZeroReceipt,
  confirmReceiving,
  createReceiving,
  getReceiving,
  updateReceiving,
} from '../../services/purchasing/receivingService'
import type { Receiving } from '../../types/purchasing'
import { apiError, page, renderApp } from '../../test/renderApp'
import { candy, dairy, draftPurchase, milk, receivingFor, snacks, storeDate } from '../../test/purchasingFixtures'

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
vi.mock('../../services/catalog/categoryService', () => ({
  listCategories: vi.fn(),
  createCategory: vi.fn(),
  updateCategory: vi.fn(),
  setCategoryActive: vi.fn(),
}))
vi.mock('../../services/catalog/productService', () => ({
  listProducts: vi.fn(),
  getProduct: vi.fn(),
  createProduct: vi.fn(),
  updateProduct: vi.fn(),
  setProductActive: vi.fn(),
}))

const path = `/purchasing/${draftPurchase.purchaseId}`
const confirmed = receivingFor(draftPurchase, { status: 'CONFIRMED', confirmedAt: '2026-12-01T05:00:00Z' })

function setDate(label: string, value: string) {
  fireEvent.change(screen.getByLabelText(label), { target: { value } })
}

async function openEditor(user: ReturnType<typeof userEvent.setup>, buttonName: string) {
  await user.click(await screen.findByRole('button', { name: buttonName }))
  return screen.findByRole('form', { name: 'Nhập số lượng thực nhận' })
}

describe('Purchase detail and receiving', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(getPurchase).mockResolvedValue(draftPurchase)
    vi.mocked(listCategories).mockResolvedValue(page([dairy, snacks]))
    vi.mocked(getProduct).mockImplementation(async (id) => (id === milk.productId ? milk : candy))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('shows purchase lines, totals and status with draft actions', async () => {
    renderApp(path)

    expect(await screen.findByRole('heading', { name: 'Phiếu mua hàng PO-0B0B0B0B' })).toBeInTheDocument()
    const row = screen.getByText('MILK-001').closest('tr')!
    expect(within(row).getByText('10')).toBeInTheDocument()
    expect(within(row).getByText(/25\.000/)).toBeInTheDocument()
    expect(within(row).getByText(/250\.000/)).toBeInTheDocument()
    expect(screen.getByText(/300\.000/)).toBeInTheDocument()
    for (const name of ['Sửa phiếu', 'Hủy phiếu mua hàng', 'Tạo phiếu nhận hàng']) {
      expect(screen.getByRole('button', { name })).toBeInTheDocument()
    }
  })

  it('creates a DRAFT receiving with several lots for one product', async () => {
    const draft = receivingFor(draftPurchase)
    vi.mocked(createReceiving).mockResolvedValue(draft)
    const user = userEvent.setup()
    renderApp(path)
    const form = await openEditor(user, 'Tạo phiếu nhận hàng')

    expect(within(form).getByText('Bắt buộc HSD')).toBeInTheDocument()
    await user.type(within(form).getByLabelText('Số lượng Sữa tươi lô 1'), '6')
    await user.type(within(form).getByLabelText('Mã lô Sữa tươi lô 1'), 'L-01')
    setDate('Hạn sử dụng Sữa tươi lô 1', storeDate(30))
    await user.click(within(form).getByRole('button', { name: 'Thêm lô cho Sữa tươi' }))
    await user.type(within(form).getByLabelText('Số lượng Sữa tươi lô 2'), '4')
    await user.type(within(form).getByLabelText('Mã lô Sữa tươi lô 2'), 'L-02')
    setDate('Hạn sử dụng Sữa tươi lô 2', storeDate(0))
    await user.type(within(form).getByLabelText('Số lượng Kẹo dừa lô 1'), '5')
    await user.type(within(form).getByLabelText('Mã lô Kẹo dừa lô 1'), 'K-01')

    expect(screen.getByTestId('receiving-total')).toHaveTextContent('15')
    expect(within(form).getByText('Thực nhận 10 / 10')).toBeInTheDocument()

    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, receivingId: draft.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(draft)
    await user.click(within(form).getByRole('button', { name: 'Lưu nháp' }))

    expect(await screen.findByText('Đã lưu nháp phiếu nhận hàng.')).toBeInTheDocument()
    expect(createReceiving).toHaveBeenCalledWith(draftPurchase.purchaseId, [
      { purchaseLineId: draftPurchase.lines[0].purchaseLineId, actualReceivedQuantity: 6, lotCode: 'L-01', expiryDate: storeDate(30) },
      { purchaseLineId: draftPurchase.lines[0].purchaseLineId, actualReceivedQuantity: 4, lotCode: 'L-02', expiryDate: storeDate(0) },
      { purchaseLineId: draftPurchase.lines[1].purchaseLineId, actualReceivedQuantity: 5, lotCode: 'K-01', expiryDate: null },
    ])
    expect(await screen.findByRole('button', { name: 'Xác nhận nhận hàng' })).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Sửa phiếu' })).not.toBeInTheDocument()
  })

  it('validates required and past expiry dates, duplicate lots and over-receipt', async () => {
    const user = userEvent.setup()
    renderApp(path)
    const form = await openEditor(user, 'Tạo phiếu nhận hàng')

    await user.type(within(form).getByLabelText('Số lượng Sữa tươi lô 1'), '7')
    await user.type(within(form).getByLabelText('Mã lô Sữa tươi lô 1'), 'L-01')
    await user.click(within(form).getByRole('button', { name: 'Thêm lô cho Sữa tươi' }))
    await user.type(within(form).getByLabelText('Số lượng Sữa tươi lô 2'), '4')
    await user.type(within(form).getByLabelText('Mã lô Sữa tươi lô 2'), 'l-01')
    setDate('Hạn sử dụng Sữa tươi lô 2', storeDate(-1))
    // Candy's category does not require an expiry date.
    await user.type(within(form).getByLabelText('Số lượng Kẹo dừa lô 1'), '5')
    await user.type(within(form).getByLabelText('Mã lô Kẹo dừa lô 1'), 'K-01')
    await user.click(within(form).getByRole('button', { name: 'Lưu nháp' }))

    expect(await within(form).findByText('Danh mục yêu cầu hạn sử dụng.')).toBeInTheDocument()
    expect(within(form).getByText('Hạn sử dụng không được trước hôm nay.')).toBeInTheDocument()
    expect(within(form).getByText('Mã lô bị trùng trong cùng sản phẩm.')).toBeInTheDocument()
    expect(within(form).getByText('Tổng thực nhận 11 vượt số lượng đặt 10.')).toBeInTheDocument()
    expect(within(form).getByLabelText('Hạn sử dụng Kẹo dừa lô 1')).toHaveAttribute('aria-invalid', 'false')
    expect(createReceiving).not.toHaveBeenCalled()
  })

  it('edits an existing draft and keeps saved lots', async () => {
    const draft = receivingFor(draftPurchase)
    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, receivingId: draft.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(draft)
    vi.mocked(updateReceiving).mockResolvedValue(draft)
    const user = userEvent.setup()
    renderApp(path)
    const form = await openEditor(user, 'Sửa số lượng nhận')

    const quantity = within(form).getByLabelText('Số lượng Sữa tươi lô 1')
    expect(quantity).toHaveValue('10')
    expect(within(form).getByLabelText('Mã lô Sữa tươi lô 1')).toHaveValue('L-01')
    await user.clear(quantity)
    await user.type(quantity, '8')
    await user.click(within(form).getByRole('button', { name: 'Lưu nháp' }))

    await waitFor(() =>
      expect(updateReceiving).toHaveBeenCalledWith(draft.receivingId, [
        { purchaseLineId: draftPurchase.lines[0].purchaseLineId, actualReceivedQuantity: 8, lotCode: 'L-01', expiryDate: storeDate(30) },
      ]),
    )
  })

  it('confirms a receiving once after an explicit confirmation and reloads', async () => {
    const draft = receivingFor(draftPurchase)
    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, receivingId: draft.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(draft)
    let resolveConfirm: (receiving: Receiving) => void = () => undefined
    vi.mocked(confirmReceiving).mockReturnValue(new Promise((resolve) => (resolveConfirm = resolve)))
    const user = userEvent.setup()
    renderApp(path)

    await user.click(await screen.findByRole('button', { name: 'Xác nhận nhận hàng' }))
    const dialog = screen.getByRole('dialog', { name: 'Xác nhận nhận hàng' })
    expect(within(dialog).getByText(/không thể sửa hoặc hủy/)).toBeInTheDocument()
    expect(confirmReceiving).not.toHaveBeenCalled()

    await user.dblClick(within(dialog).getByRole('button', { name: 'Xác nhận nhận hàng' }))
    expect(within(dialog).getByRole('button', { name: 'Đang xác nhận...' })).toBeDisabled()
    expect(confirmReceiving).toHaveBeenCalledTimes(1)

    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, status: 'RECEIVED', receivingId: draft.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(confirmed)
    await act(async () => resolveConfirm(confirmed))

    expect(await screen.findByText('Đã xác nhận nhận hàng. Tồn kho đã được cập nhật.')).toBeInTheDocument()
    expect(await screen.findByText(/Phiếu đã xác nhận không thể sửa hoặc hủy/)).toBeInTheDocument()
    expect(getPurchase).toHaveBeenCalledTimes(2)
  })

  it('offers no actions on a CONFIRMED receiving', async () => {
    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, status: 'RECEIVED', receivingId: confirmed.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(confirmed)
    renderApp(path)

    expect(await screen.findByText(/Phiếu đã xác nhận không thể sửa hoặc hủy/)).toBeInTheDocument()
    expect(screen.getByText('Đã xác nhận')).toBeInTheDocument()
    for (const name of ['Sửa phiếu', 'Hủy phiếu mua hàng', 'Tạo phiếu nhận hàng', 'Sửa số lượng nhận', 'Hủy phiếu nhận', 'Xác nhận nhận hàng']) {
      expect(screen.queryByRole('button', { name })).not.toBeInTheDocument()
    }
    expect(screen.getByRole('link', { name: 'Xem tồn kho' })).toHaveAttribute('href', '/inventory')
  })

  it('reports a 409 from confirmation and a 403 from cancellation', async () => {
    const draft = receivingFor(draftPurchase)
    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, receivingId: draft.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(draft)
    vi.mocked(confirmReceiving).mockRejectedValue(apiError(409, 'A lot in this receiving has expired since the draft was created.'))
    const user = userEvent.setup()
    renderApp(path)

    await user.click(await screen.findByRole('button', { name: 'Xác nhận nhận hàng' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Xác nhận nhận hàng' }))
    expect(await screen.findByText('Có lô đã hết hạn sau khi lưu nháp. Hãy sửa hạn sử dụng hoặc bỏ lô đó.')).toBeInTheDocument()
    expect(screen.queryByText('private server detail')).not.toBeInTheDocument()
    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument())

    vi.mocked(getPurchase).mockResolvedValue(draftPurchase)
    vi.mocked(cancelPurchase).mockRejectedValue(apiError(403))
    cleanup()
    renderApp(path)
    await user.click(await screen.findByRole('button', { name: 'Hủy phiếu mua hàng' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Hủy phiếu' }))
    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(cancelPurchase).toHaveBeenCalledTimes(1)
  })

  it('cancels the purchase through the zero-receipt API when nothing was received', async () => {
    const empty = receivingFor(draftPurchase, { lines: [] })
    vi.mocked(getPurchase).mockResolvedValue({ ...draftPurchase, receivingId: empty.receivingId })
    vi.mocked(getReceiving).mockResolvedValue(empty)
    vi.mocked(cancelZeroReceipt).mockResolvedValue({ ...empty, status: 'CANCELLED' })
    const user = userEvent.setup()
    renderApp(path)

    expect(await screen.findByText(/Chưa ghi nhận số lượng nào/)).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Xác nhận nhận hàng' })).not.toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Không nhận hàng – hủy phiếu mua' }))
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Hủy phiếu mua hàng' }))

    expect(await screen.findByText('Đã hủy phiếu mua hàng vì không nhận hàng.')).toBeInTheDocument()
    expect(cancelZeroReceipt).toHaveBeenCalledWith(empty.receivingId)
  })

  it('warns when the expiry policy cannot be read and lets the Backend decide', async () => {
    vi.mocked(listCategories).mockRejectedValue(apiError(403))
    const user = userEvent.setup()
    renderApp(path)
    const form = await openEditor(user, 'Tạo phiếu nhận hàng')

    expect(within(form).getByText(/Không đọc được quy định hạn sử dụng/)).toBeInTheDocument()
    expect(within(form).queryByText('Bắt buộc HSD')).not.toBeInTheDocument()
  })
})
