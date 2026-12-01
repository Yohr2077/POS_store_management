import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
  createAccount,
  getAccount,
  listAccounts,
  listAvailableEmployees,
  resetAccountPassword,
  setAccountActive,
  updateAccountEmail,
  updateAccountRole,
} from '../services/accounts/accountService'
import { getCurrentUser } from '../services/auth/currentUserService'
import { listEmployees } from '../services/employees/employeeService'
import type { Account, AvailableEmployee } from '../types/employees'
import { TEST_EMAIL, apiError, page, renderApp } from '../test/renderApp'

vi.mock('../services/accounts/accountService', () => ({
  listAccounts: vi.fn(),
  AVAILABLE_EMPLOYEES_PAGE_SIZE: 100,
  listAvailableEmployees: vi.fn(),
  createAccount: vi.fn(),
  getAccount: vi.fn(),
  updateAccountEmail: vi.fn(),
  updateAccountRole: vi.fn(),
  setAccountActive: vi.fn(),
  resetAccountPassword: vi.fn(),
}))

vi.mock('../services/employees/employeeService', () => ({
  listEmployees: vi.fn(),
  createEmployee: vi.fn(),
  updateEmployee: vi.fn(),
  setEmployeeActive: vi.fn(),
}))

const VALID_PASSWORD = 'Strong.Pass-2026!'
const hoa: AvailableEmployee = { employeeId: 'e0000000-0000-4000-8000-0000000000aa', fullName: 'Phạm Thị Hoa', phoneNumber: '0912 345 678' }
const unnamed: AvailableEmployee = { employeeId: 'e0000000-0000-4000-8000-0000000000bb', fullName: null, phoneNumber: null }

const selfAccount: Account = {
  userId: 'u0000000-0000-4000-8000-000000000001',
  employeeId: 'e0000000-0000-4000-8000-000000000001',
  fullName: null,
  email: TEST_EMAIL,
  roleCode: 'ADMIN',
  isActive: true,
}
const cashierAccount: Account = {
  userId: 'u0000000-0000-4000-8000-000000000002',
  employeeId: 'e0000000-0000-4000-8000-000000000002',
  fullName: 'Trần Thu Ngân',
  email: 'thungan@baomart.vn',
  roleCode: 'CASHIER',
  isActive: true,
}
const otherAdmin: Account = {
  userId: 'u0000000-0000-4000-8000-000000000003',
  employeeId: 'e0000000-0000-4000-8000-000000000003',
  fullName: 'Admin Hai',
  email: 'admin2@baomart.vn',
  roleCode: 'ADMIN',
  isActive: true,
}

function signInAs(roleCode: string) {
  vi.mocked(getCurrentUser).mockResolvedValue({ email: TEST_EMAIL, roleCode })
}

function rowOf(text: string) {
  return within(screen.getByRole('table')).getByText(text).closest('tr')!
}

describe('Accounts page (ADMIN)', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    signInAs('ADMIN')
    // Reset queued *Once values so a failing test cannot leak responses into the next one.
    for (const mock of [listAccounts, listAvailableEmployees, createAccount, getAccount, updateAccountEmail, updateAccountRole, setAccountActive, resetAccountPassword]) {
      vi.mocked(mock).mockReset()
    }
    vi.mocked(listAccounts).mockResolvedValue(page([selfAccount, cashierAccount, otherAdmin], { totalItems: 3 }))
    vi.mocked(listAvailableEmployees).mockResolvedValue(page([hoa, unnamed]))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('lists accounts with employee name, employee code, email, role and status', async () => {
    renderApp('/accounts')
    const row = (await screen.findByText('Trần Thu Ngân')).closest('tr')!
    for (const text of ['thungan@baomart.vn', 'Thu ngân', 'Đang hoạt động', `Mã NV: ${cashierAccount.employeeId}`]) {
      expect(within(row).getByText(text)).toBeInTheDocument()
    }
    const selfRow = rowOf(TEST_EMAIL)
    expect(within(selfRow).getByText('(Bạn)')).toBeInTheDocument()
    expect(within(selfRow).getByText('Quản trị viên')).toBeInTheDocument()
    // No self lock; the Backend's last-active-ADMIN rule still applies to others.
    expect(within(selfRow).queryByRole('button', { name: /Khóa tài khoản/ })).not.toBeInTheDocument()
    expect(within(row).getByRole('button', { name: 'Khóa tài khoản thungan@baomart.vn' })).toBeInTheDocument()
    expect(listAccounts).toHaveBeenCalledWith({ page: 1, pageSize: 20 })
    expect(listEmployees).not.toHaveBeenCalled()
  })

  it('pages through accounts with page and pageSize', async () => {
    vi.mocked(listAccounts)
      .mockResolvedValueOnce(page([selfAccount], { page: 1, totalItems: 21, totalPages: 2 }))
      .mockResolvedValueOnce(page([cashierAccount], { page: 2, totalItems: 21, totalPages: 2 }))
    const user = userEvent.setup()
    renderApp('/accounts')
    // The header also shows TEST_EMAIL, so wait for the table row instead.
    await screen.findByText('(Bạn)')
    await user.click(screen.getByRole('button', { name: 'Sau' }))
    expect(await screen.findByText('Trần Thu Ngân')).toBeInTheDocument()
    expect(listAccounts).toHaveBeenLastCalledWith({ page: 2, pageSize: 20 })
  })

  it('shows loading, empty and error states with retry', async () => {
    let resolve: (value: ReturnType<typeof page<Account>>) => void = () => undefined
    vi.mocked(listAccounts).mockReturnValueOnce(new Promise((done) => (resolve = done)))
    renderApp('/accounts')
    expect(await screen.findByText('Đang tải dữ liệu...')).toBeInTheDocument()
    resolve(page([]))
    expect(await screen.findByText('Chưa có tài khoản nào')).toBeInTheDocument()
    cleanup()

    vi.mocked(listAccounts).mockRejectedValueOnce(apiError(500)).mockResolvedValueOnce(page([cashierAccount]))
    const user = userEvent.setup()
    renderApp('/accounts')
    expect(await screen.findByText('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByText('Trần Thu Ngân')).toBeInTheDocument()
  })

  it('picks an employee from the available list, sends its EmployeeId and reloads the list next time', async () => {
    vi.mocked(listAvailableEmployees)
      .mockResolvedValueOnce(page([hoa, unnamed]))
      .mockResolvedValueOnce(page([unnamed]))
    vi.mocked(createAccount).mockResolvedValueOnce({ ...cashierAccount, userId: 'u-new', employeeId: hoa.employeeId, email: 'hoa@baomart.vn' })
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: 'Tạo tài khoản' }))
    let dialog = screen.getByRole('dialog', { name: 'Tạo tài khoản' })

    const picker = await within(dialog).findByRole('combobox', { name: /^Nhân viên/ })
    expect(await within(picker).findByRole('option', { name: 'Phạm Thị Hoa — 0912 345 678' })).toBeInTheDocument()
    expect(within(picker).getByRole('option', { name: 'Chưa có họ tên — Chưa có số điện thoại' })).toBeInTheDocument()
    expect(listAvailableEmployees).toHaveBeenCalledWith({ page: 1, pageSize: 100 })
    // The picker offers a choice only; there is no way to edit the employee profile here.
    expect(within(dialog).queryByLabelText(/Họ tên|Số điện thoại/)).not.toBeInTheDocument()

    await user.click(within(dialog).getByRole('button', { name: 'Tạo tài khoản' }))
    expect(within(dialog).getByText('Vui lòng chọn nhân viên.')).toBeInTheDocument()
    expect(within(dialog).getByText('Vui lòng nhập email.')).toBeInTheDocument()
    expect(within(dialog).getByText('Vui lòng nhập mật khẩu.')).toBeInTheDocument()
    expect(createAccount).not.toHaveBeenCalled()

    await user.selectOptions(picker, hoa.employeeId)
    await user.type(within(dialog).getByLabelText(/Email đăng nhập/), 'Hoa@BaoMart.vn')
    await user.type(within(dialog).getByLabelText(/^Mật khẩu/), VALID_PASSWORD)
    await user.type(within(dialog).getByLabelText(/Nhập lại mật khẩu/), VALID_PASSWORD)
    await user.selectOptions(within(dialog).getByLabelText(/Vai trò/), 'WAREHOUSE_STAFF')
    await user.click(within(dialog).getByRole('button', { name: 'Tạo tài khoản' }))

    expect(await screen.findByText('Đã tạo tài khoản đăng nhập cho nhân viên.')).toBeInTheDocument()
    expect(createAccount).toHaveBeenCalledTimes(1)
    expect(createAccount).toHaveBeenCalledWith({
      employeeId: hoa.employeeId,
      email: 'Hoa@BaoMart.vn',
      password: VALID_PASSWORD,
      roleCode: 'WAREHOUSE_STAFF',
    })
    expect(screen.queryByRole('dialog', { name: 'Tạo tài khoản' })).not.toBeInTheDocument()

    // Opening the dialog again fetches the current list: the employee just linked is gone.
    await user.click(screen.getByRole('button', { name: 'Tạo tài khoản' }))
    dialog = screen.getByRole('dialog', { name: 'Tạo tài khoản' })
    expect(await within(dialog).findByRole('option', { name: 'Chưa có họ tên — Chưa có số điện thoại' })).toBeInTheDocument()
    expect(within(dialog).queryByRole('option', { name: /Phạm Thị Hoa/ })).not.toBeInTheDocument()
    expect(listAvailableEmployees).toHaveBeenCalledTimes(2)
    expect(listEmployees).not.toHaveBeenCalled()
  })

  it('clears the choice and reloads the picker when the Backend rejects the chosen employee', async () => {
    vi.mocked(listAvailableEmployees).mockResolvedValue(page([hoa, unnamed]))
    vi.mocked(createAccount)
      .mockRejectedValueOnce(apiError(409, 'The employee is inactive.'))
      .mockRejectedValueOnce(apiError(409, 'The employee already has an account.'))
      .mockRejectedValueOnce(apiError(404, 'Employee not found.'))
      .mockRejectedValueOnce(apiError(409, 'Email is already in use.'))
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: 'Tạo tài khoản' }))
    const dialog = screen.getByRole('dialog', { name: 'Tạo tài khoản' })
    await within(dialog).findByRole('option', { name: /Phạm Thị Hoa/ })
    await user.type(within(dialog).getByLabelText(/Email đăng nhập/), 'hoa@baomart.vn')
    await user.type(within(dialog).getByLabelText(/^Mật khẩu/), VALID_PASSWORD)
    await user.type(within(dialog).getByLabelText(/Nhập lại mật khẩu/), VALID_PASSWORD)

    const employeeErrors: [string, boolean][] = [
      ['Hồ sơ nhân viên đang bị khóa nên chưa thể tạo tài khoản. Hãy nhờ Quản lý mở khóa hồ sơ trước.', true],
      ['Nhân viên này đã có tài khoản đăng nhập.', true],
      ['Không tìm thấy nhân viên. Dữ liệu có thể đã bị thay đổi.', false],
    ]
    for (const [message, reloadsAccounts] of employeeErrors) {
      const pickerCalls = vi.mocked(listAvailableEmployees).mock.calls.length
      const accountCalls = vi.mocked(listAccounts).mock.calls.length
      await user.selectOptions(await within(dialog).findByRole('combobox', { name: /^Nhân viên/ }), hoa.employeeId)
      await user.click(within(dialog).getByRole('button', { name: 'Tạo tài khoản' }))
      expect(await within(dialog).findByText(message)).toBeInTheDocument()
      await waitFor(() => expect(vi.mocked(listAvailableEmployees).mock.calls.length).toBe(pickerCalls + 1))
      expect(await within(dialog).findByRole('combobox', { name: /^Nhân viên/ })).toHaveValue('')
      if (reloadsAccounts) {
        await waitFor(() => expect(vi.mocked(listAccounts).mock.calls.length).toBeGreaterThan(accountCalls))
      }
    }

    // An email conflict is reported on the email field and keeps the chosen employee.
    const pickerCalls = vi.mocked(listAvailableEmployees).mock.calls.length
    await user.selectOptions(await within(dialog).findByRole('combobox', { name: /^Nhân viên/ }), hoa.employeeId)
    await user.click(within(dialog).getByRole('button', { name: 'Tạo tài khoản' }))
    expect(await within(dialog).findByText('Email đã được dùng cho tài khoản khác.')).toBeInTheDocument()
    expect(within(dialog).getByRole('combobox', { name: /^Nhân viên/ })).toHaveValue(hoa.employeeId)
    expect(listAvailableEmployees).toHaveBeenCalledTimes(pickerCalls)
    expect(createAccount).toHaveBeenCalledTimes(4)
    for (const call of vi.mocked(createAccount).mock.calls) {
      expect(call[0].employeeId).toBe(hoa.employeeId)
    }
  })

  it('shows loading, error with retry, empty and capped states for the employee picker', async () => {
    let resolveFirst: (value: ReturnType<typeof page<AvailableEmployee>>) => void = () => undefined
    vi.mocked(listAvailableEmployees)
      .mockReturnValueOnce(new Promise((done) => (resolveFirst = done)))
      .mockRejectedValueOnce(apiError(500))
      .mockResolvedValueOnce(page([]))
      .mockResolvedValueOnce(page([hoa], { totalItems: 120, totalPages: 2, pageSize: 100 }))
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Trần Thu Ngân')
    const openDialog = async () => {
      await user.click(screen.getByRole('button', { name: 'Tạo tài khoản' }))
      return screen.getByRole('dialog', { name: 'Tạo tài khoản' })
    }
    const closeDialog = async (dialog: HTMLElement) => {
      await user.click(within(dialog).getByRole('button', { name: 'Hủy' }))
      await waitFor(() => expect(screen.queryByRole('dialog', { name: 'Tạo tài khoản' })).not.toBeInTheDocument())
    }

    // Loading: the picker is disabled and nothing can be submitted.
    let dialog = await openDialog()
    const loadingPicker = within(dialog).getByRole('combobox', { name: /^Nhân viên/ })
    expect(loadingPicker).toBeDisabled()
    expect(within(loadingPicker).getByRole('option', { name: 'Đang tải danh sách nhân viên...' })).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Tạo tài khoản' })).toBeDisabled()
    resolveFirst(page([hoa]))
    expect(await within(dialog).findByRole('option', { name: /Phạm Thị Hoa/ })).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Tạo tài khoản' })).toBeEnabled()
    await closeDialog(dialog)

    // Error, then retry: the next response is an empty list.
    dialog = await openDialog()
    expect(await within(dialog).findByText(/Không tải được danh sách nhân viên\. Hệ thống đang gặp sự cố/)).toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Tạo tài khoản' })).toBeDisabled()
    await user.click(within(dialog).getByRole('button', { name: 'Thử lại' }))
    expect(await within(dialog).findByText(/Không có nhân viên phù hợp/)).toBeInTheDocument()
    expect(within(dialog).queryByRole('combobox', { name: /^Nhân viên/ })).not.toBeInTheDocument()
    expect(within(dialog).getByRole('button', { name: 'Tạo tài khoản' })).toBeDisabled()
    await closeDialog(dialog)

    // More than 100 candidates: only the first page is offered, with a note.
    dialog = await openDialog()
    expect(await within(dialog).findByText('Đang hiển thị 1/120 nhân viên đầu tiên theo họ tên.')).toBeInTheDocument()
    expect(listAvailableEmployees).toHaveBeenCalledTimes(4)
    for (const call of vi.mocked(listAvailableEmployees).mock.calls) {
      expect(call[0]).toEqual({ page: 1, pageSize: 100 })
    }
    expect(createAccount).not.toHaveBeenCalled()
  })
  it('locks and unlocks an account after confirmation and reports the last-active-ADMIN rule', async () => {
    vi.mocked(setAccountActive)
      .mockRejectedValueOnce(apiError(409, 'The last active ADMIN cannot be disabled or demoted.'))
      .mockResolvedValueOnce({ ...cashierAccount, isActive: false })
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Admin Hai')

    await user.click(screen.getByRole('button', { name: 'Khóa tài khoản admin2@baomart.vn' }))
    const dialog = screen.getByRole('dialog', { name: 'Khóa tài khoản' })
    expect(within(dialog).getByText('Thao tác này chỉ thay đổi tài khoản đăng nhập, không thay đổi hồ sơ nhân viên.')).toBeInTheDocument()
    expect(within(dialog).getByText('Hệ thống không cho khóa ADMIN cuối cùng đang hoạt động.')).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Khóa' }))
    expect(await screen.findByText(/Không thể khóa hoặc hạ quyền ADMIN cuối cùng đang hoạt động/)).toBeInTheDocument()
    expect(setAccountActive).toHaveBeenCalledWith(otherAdmin.userId, false)

    await user.click(screen.getByRole('button', { name: 'Khóa tài khoản thungan@baomart.vn' }))
    await user.click(within(screen.getByRole('dialog', { name: 'Khóa tài khoản' })).getByRole('button', { name: 'Khóa' }))
    expect(await screen.findByText('Đã khóa tài khoản.')).toBeInTheDocument()
    expect(within(rowOf('Trần Thu Ngân')).getByText('Đã khóa')).toBeInTheDocument()
    expect(within(rowOf('Trần Thu Ngân')).getByRole('button', { name: 'Mở khóa tài khoản thungan@baomart.vn' })).toBeInTheDocument()
  })

  it('manages an account: email, role (with 503 retry) and password reset', async () => {
    vi.mocked(getAccount).mockResolvedValue(cashierAccount)
    vi.mocked(updateAccountEmail)
      .mockRejectedValueOnce(apiError(400, 'Email is invalid.'))
      .mockResolvedValueOnce({ ...cashierAccount, email: 'ngan.moi@baomart.vn' })
    vi.mocked(updateAccountRole)
      .mockRejectedValueOnce(apiError(503, 'Could not safely serialize the ADMIN account change.'))
      .mockResolvedValueOnce({ ...cashierAccount, email: 'ngan.moi@baomart.vn', roleCode: 'MANAGER' })
    vi.mocked(resetAccountPassword).mockResolvedValue(undefined)
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: 'Quản lý tài khoản thungan@baomart.vn' }))
    const dialog = screen.getByRole('dialog', { name: 'Tài khoản đăng nhập' })
    expect(await within(dialog).findByText('thungan@baomart.vn')).toBeInTheDocument()
    expect(getAccount).toHaveBeenCalledWith(cashierAccount.userId)

    const email = within(dialog).getByLabelText('Email mới')
    await user.clear(email)
    await user.type(email, 'ngan.moi@baomart.vn')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu email' }))
    expect(await within(dialog).findByText('Email không hợp lệ.')).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Lưu email' }))
    expect(await screen.findByText('Đã đổi email đăng nhập.')).toBeInTheDocument()
    expect(updateAccountEmail).toHaveBeenLastCalledWith(cashierAccount.userId, 'ngan.moi@baomart.vn')

    await user.selectOptions(within(dialog).getByLabelText('Vai trò'), 'MANAGER')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu vai trò' }))
    expect(await within(dialog).findByText('Đang có thay đổi khác trên tài khoản ADMIN. Vui lòng thử lại sau ít giây.')).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Lưu vai trò' }))
    expect(await screen.findByText('Đã đổi vai trò tài khoản.')).toBeInTheDocument()
    expect(updateAccountRole).toHaveBeenLastCalledWith(cashierAccount.userId, 'MANAGER')

    await user.type(within(dialog).getByLabelText('Mật khẩu mới'), VALID_PASSWORD)
    await user.type(within(dialog).getByLabelText('Nhập lại mật khẩu mới'), VALID_PASSWORD)
    await user.click(within(dialog).getByRole('button', { name: 'Đặt lại mật khẩu' }))
    expect(await screen.findByText(/Đã đặt lại mật khẩu/)).toBeInTheDocument()
    expect(resetAccountPassword).toHaveBeenCalledWith(cashierAccount.userId, VALID_PASSWORD)
    expect(within(dialog).getByLabelText('Mật khẩu mới')).toHaveValue('')
  })

  it('does not offer a password reset for the signed-in account', async () => {
    vi.mocked(getAccount).mockResolvedValue(selfAccount)
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: `Quản lý tài khoản ${TEST_EMAIL}` }))
    const dialog = screen.getByRole('dialog', { name: 'Tài khoản đăng nhập' })
    expect(await within(dialog).findByText('Đây là tài khoản bạn đang đăng nhập.')).toBeInTheDocument()
    expect(within(dialog).queryByLabelText('Mật khẩu mới')).not.toBeInTheDocument()
  })

  it('shows the account-not-found error when the account was removed meanwhile', async () => {
    vi.mocked(getAccount).mockRejectedValue(apiError(404, 'Account not found.'))
    const user = userEvent.setup()
    renderApp('/accounts')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: 'Quản lý tài khoản thungan@baomart.vn' }))
    expect(await screen.findByText('Không tìm thấy tài khoản. Dữ liệu có thể đã bị thay đổi.')).toBeInTheDocument()
  })

  it.each(['MANAGER', 'CASHIER', 'WAREHOUSE_STAFF'])('%s opening /accounts directly gets 403 and no API call', async (roleCode) => {
    signInAs(roleCode)
    renderApp('/accounts')
    expect(await screen.findByText('403 — Bạn không có quyền truy cập trang này')).toBeInTheDocument()
    expect(listAccounts).not.toHaveBeenCalled()
    expect(listAvailableEmployees).not.toHaveBeenCalled()
    expect(screen.queryByRole('button', { name: 'Tạo tài khoản' })).not.toBeInTheDocument()
  })
})
