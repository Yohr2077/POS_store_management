import { cleanup, screen, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  createSupplier,
  listSuppliers,
  setSupplierActive,
  updateSupplier,
} from '../services/catalog/supplierService'
import type { Supplier } from '../types/catalog'
import { apiError, page, renderApp } from '../test/renderApp'

vi.mock('../services/catalog/supplierService', () => ({
  listSuppliers: vi.fn(),
  createSupplier: vi.fn(),
  updateSupplier: vi.fn(),
  setSupplierActive: vi.fn(),
}))

const vinamilk: Supplier = {
  supplierId: 'cccccccc-cccc-4ccc-8ccc-cccccccccccc',
  name: 'Công ty Sữa Việt',
  contactName: 'Nguyễn An',
  phoneNumber: '0901 234 567',
  email: 'lienhe@suaviet.vn',
  address: 'Quận 7, TP.HCM',
  isActive: true,
}

describe('Suppliers page', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    vi.mocked(listSuppliers).mockResolvedValue(page([vinamilk]))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('lists supplier contact details and status', async () => {
    renderApp('/suppliers')

    const row = (await screen.findByText('Công ty Sữa Việt')).closest('tr')!
    for (const text of ['Nguyễn An', '0901 234 567', 'lienhe@suaviet.vn', 'Quận 7, TP.HCM', 'Đang hợp tác']) {
      expect(within(row).getByText(text)).toBeInTheDocument()
    }
  })

  it('blocks an invalid email and creates a supplier with empty optional fields as null', async () => {
    vi.mocked(createSupplier).mockResolvedValue({ ...vinamilk, supplierId: 'dddddddd-dddd-4ddd-8ddd-dddddddddddd' })
    const user = userEvent.setup()
    renderApp('/suppliers')
    await screen.findByText('Công ty Sữa Việt')

    await user.click(screen.getByRole('button', { name: 'Thêm nhà cung cấp' }))
    const dialog = screen.getByRole('dialog', { name: 'Thêm nhà cung cấp' })
    await user.type(within(dialog).getByLabelText(/Tên nhà cung cấp/), 'Bánh Kẹo Hà Nội')
    await user.type(within(dialog).getByLabelText('Email'), 'not-an-email')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await within(dialog).findByText('Email không hợp lệ.')).toBeInTheDocument()
    expect(createSupplier).not.toHaveBeenCalled()

    await user.clear(within(dialog).getByLabelText('Email'))
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))

    expect(await screen.findByText('Đã thêm nhà cung cấp.')).toBeInTheDocument()
    expect(createSupplier).toHaveBeenCalledWith({
      name: 'Bánh Kẹo Hà Nội',
      contactName: null,
      phoneNumber: null,
      email: null,
      address: null,
    })
  })

  it('edits a supplier and shows a duplicate-name error', async () => {
    vi.mocked(updateSupplier)
      .mockRejectedValueOnce(apiError(409, 'A supplier with this name already exists.'))
      .mockResolvedValueOnce({ ...vinamilk, phoneNumber: '028 1234 5678' })
    const user = userEvent.setup()
    renderApp('/suppliers')
    await screen.findByText('Công ty Sữa Việt')

    await user.click(screen.getByRole('button', { name: 'Sửa nhà cung cấp Công ty Sữa Việt' }))
    const dialog = screen.getByRole('dialog', { name: 'Chỉnh sửa nhà cung cấp' })
    const phone = within(dialog).getByLabelText('Số điện thoại')
    await user.clear(phone)
    await user.type(phone, '028 1234 5678')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(await within(dialog).findByText('Tên nhà cung cấp đã tồn tại.')).toBeInTheDocument()

    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(await screen.findByText('Đã cập nhật nhà cung cấp.')).toBeInTheDocument()
    expect(updateSupplier).toHaveBeenLastCalledWith(vinamilk.supplierId, {
      name: 'Công ty Sữa Việt',
      contactName: 'Nguyễn An',
      phoneNumber: '028 1234 5678',
      email: 'lienhe@suaviet.vn',
      address: 'Quận 7, TP.HCM',
    })
  })

  it('toggles the supplier status and reports a forbidden change', async () => {
    vi.mocked(setSupplierActive).mockRejectedValueOnce(apiError(403))
    vi.mocked(setSupplierActive).mockResolvedValueOnce({ ...vinamilk, isActive: false })
    const user = userEvent.setup()
    renderApp('/suppliers')
    await screen.findByText('Công ty Sữa Việt')

    await user.click(screen.getByRole('button', { name: 'Ngừng nhà cung cấp Công ty Sữa Việt' }))
    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Ngừng nhà cung cấp Công ty Sữa Việt' }))
    expect(await screen.findByText('Đã ngừng hợp tác với nhà cung cấp.')).toBeInTheDocument()
    expect(within(screen.getByText('Công ty Sữa Việt').closest('tr')!).getByText('Ngừng hợp tác')).toBeInTheDocument()
  })
})
