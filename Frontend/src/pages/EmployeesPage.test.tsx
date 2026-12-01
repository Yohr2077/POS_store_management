import { cleanup, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { listAccounts } from '../services/accounts/accountService'
import { getCurrentUser } from '../services/auth/currentUserService'
import {
  createEmployee,
  listEmployees,
  setEmployeeActive,
  updateEmployee,
} from '../services/employees/employeeService'
import type { Employee } from '../types/employees'
import { TEST_EMAIL, apiError, page, renderApp } from '../test/renderApp'

vi.mock('../services/employees/employeeService', () => ({
  listEmployees: vi.fn(),
  createEmployee: vi.fn(),
  updateEmployee: vi.fn(),
  setEmployeeActive: vi.fn(),
}))

vi.mock('../services/accounts/accountService', () => ({
  listAccounts: vi.fn(),
  createAccount: vi.fn(),
  getAccount: vi.fn(),
  updateAccountEmail: vi.fn(),
  updateAccountRole: vi.fn(),
  setAccountActive: vi.fn(),
  resetAccountPassword: vi.fn(),
}))

// EmployeeResponse after Task 8.5.13: profile fields and hasAccount only.
const cashierProfile: Employee = {
  employeeId: 'e0000000-0000-4000-8000-000000000002',
  fullName: 'Trần Thu Ngân',
  phoneNumber: '0901 111 222',
  isActive: true,
  hasAccount: true,
}
const newHire: Employee = {
  employeeId: 'e0000000-0000-4000-8000-000000000003',
  fullName: 'Lê Mới Vào',
  phoneNumber: null,
  isActive: false,
  hasAccount: false,
}

function signInAs(roleCode: string) {
  vi.mocked(getCurrentUser).mockResolvedValue({ email: TEST_EMAIL, roleCode })
}

function rowOf(text: string) {
  return within(screen.getByRole('table')).getByText(text).closest('tr')!
}

describe('Employees page (MANAGER)', () => {
  beforeEach(() => {
    window.sessionStorage.clear()
    signInAs('MANAGER')
    vi.mocked(listEmployees).mockResolvedValue(page([cashierProfile, newHire]))
  })

  afterEach(() => {
    cleanup()
    vi.clearAllMocks()
  })

  it('lists profiles with phone, account link and status, and no login data or account controls', async () => {
    renderApp('/employees')
    const row = (await screen.findByText('Trần Thu Ngân')).closest('tr')!
    for (const text of ['0901 111 222', 'Đã có tài khoản', 'Đang làm việc']) {
      expect(within(row).getByText(text)).toBeInTheDocument()
    }
    const hireRow = rowOf('Lê Mới Vào')
    expect(within(hireRow).getByText('Chưa có tài khoản')).toBeInTheDocument()
    expect(within(hireRow).getByText('Đã khóa')).toBeInTheDocument()
    // ADMIN picks the employee from GET /accounts/available-employees, so no internal code is shown.
    expect(screen.queryByText(/Mã NV/)).not.toBeInTheDocument()
    expect(screen.queryByText(newHire.employeeId)).not.toBeInTheDocument()

    const table = screen.getByRole('table')
    for (const header of ['Email', 'Vai trò']) {
      expect(within(table).queryByRole('columnheader', { name: header })).not.toBeInTheDocument()
    }
    expect(screen.queryByRole('button', { name: /Tài khoản của/ })).not.toBeInTheDocument()
    expect(within(row).getByRole('button', { name: 'Sửa nhân viên Trần Thu Ngân' })).toBeInTheDocument()
    expect(within(row).getByRole('button', { name: 'Khóa nhân viên Trần Thu Ngân' })).toBeInTheDocument()
    expect(listEmployees).toHaveBeenCalledWith({ page: 1, pageSize: 20 })
    expect(listAccounts).not.toHaveBeenCalled()
  })

  it('shows loading, empty and error states with retry (no retry for 403)', async () => {
    let resolve: (value: ReturnType<typeof page<Employee>>) => void = () => undefined
    vi.mocked(listEmployees).mockReturnValueOnce(new Promise((done) => (resolve = done)))
    renderApp('/employees')
    expect(await screen.findByText('Đang tải dữ liệu...')).toBeInTheDocument()
    resolve(page([]))
    expect(await screen.findByText('Chưa có nhân viên nào')).toBeInTheDocument()
    cleanup()

    vi.mocked(listEmployees).mockRejectedValueOnce(apiError(500)).mockResolvedValueOnce(page([cashierProfile]))
    const user = userEvent.setup()
    renderApp('/employees')
    expect(await screen.findByText('Hệ thống đang gặp sự cố. Vui lòng thử lại sau.')).toBeInTheDocument()
    await user.click(screen.getByRole('button', { name: 'Thử lại' }))
    expect(await screen.findByText('Trần Thu Ngân')).toBeInTheDocument()
    cleanup()

    vi.mocked(listEmployees).mockRejectedValueOnce(apiError(403))
    renderApp('/employees')
    expect(await screen.findByText('Bạn không có quyền thực hiện thao tác này.')).toBeInTheDocument()
    expect(screen.queryByRole('button', { name: 'Thử lại' })).not.toBeInTheDocument()
  })

  it('creates a profile with only fullName and phoneNumber (no account fields)', async () => {
    vi.mocked(createEmployee).mockResolvedValue({ ...newHire, employeeId: 'e-new', fullName: 'Phạm Mới', isActive: true })
    const user = userEvent.setup()
    renderApp('/employees')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: 'Thêm nhân viên' }))
    const dialog = screen.getByRole('dialog', { name: 'Thêm nhân viên' })
    for (const label of [/Email/, /Mật khẩu/, /Vai trò/]) {
      expect(within(dialog).queryByLabelText(label)).not.toBeInTheDocument()
    }

    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(within(dialog).getByText('Vui lòng nhập họ tên.')).toBeInTheDocument()
    expect(createEmployee).not.toHaveBeenCalled()

    await user.type(within(dialog).getByLabelText(/Họ tên/), '  Phạm Mới ')
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(await screen.findByText(/Đã thêm hồ sơ nhân viên/)).toBeInTheDocument()
    expect(createEmployee).toHaveBeenCalledWith({ fullName: 'Phạm Mới', phoneNumber: null })
    await waitFor(() => expect(listEmployees).toHaveBeenCalledTimes(2))
  })

  it('edits only the profile fields and shows a Backend validation error', async () => {
    vi.mocked(updateEmployee)
      .mockRejectedValueOnce(apiError(400, 'Employee profile fields are invalid.'))
      .mockResolvedValueOnce({ ...cashierProfile, fullName: 'Trần Thu Ngân B', phoneNumber: null })
    const user = userEvent.setup()
    renderApp('/employees')
    await screen.findByText('Trần Thu Ngân')
    await user.click(screen.getByRole('button', { name: 'Sửa nhân viên Trần Thu Ngân' }))
    const dialog = screen.getByRole('dialog', { name: 'Chỉnh sửa nhân viên' })
    await user.clear(within(dialog).getByLabelText(/Họ tên/))
    await user.type(within(dialog).getByLabelText(/Họ tên/), 'Trần Thu Ngân B')
    await user.clear(within(dialog).getByLabelText('Số điện thoại'))
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(await within(dialog).findByText(/Họ tên là bắt buộc/)).toBeInTheDocument()
    await user.click(within(dialog).getByRole('button', { name: 'Lưu' }))
    expect(await screen.findByText('Đã cập nhật hồ sơ nhân viên.')).toBeInTheDocument()
    expect(updateEmployee).toHaveBeenLastCalledWith(cashierProfile.employeeId, { fullName: 'Trần Thu Ngân B', phoneNumber: null })
    expect(await screen.findByText('Trần Thu Ngân B')).toBeInTheDocument()
  })

  it('confirms before locking a profile and says the login account is not affected', async () => {
    vi.mocked(setEmployeeActive)
      .mockRejectedValueOnce(apiError(404, 'Employee not found.'))
      .mockResolvedValueOnce({ ...cashierProfile, isActive: false })
    const user = userEvent.setup()
    renderApp('/employees')
    await screen.findByText('Trần Thu Ngân')

    await user.click(screen.getByRole('button', { name: 'Khóa nhân viên Trần Thu Ngân' }))
    const dialog = screen.getByRole('dialog', { name: 'Khóa hồ sơ nhân viên' })
    expect(within(dialog).getByText(/không khóa hoặc mở khóa tài khoản đăng nhập/)).toBeInTheDocument()
    expect(setEmployeeActive).not.toHaveBeenCalled()
    await user.click(within(dialog).getByRole('button', { name: 'Khóa' }))
    expect(await screen.findByText('Không tìm thấy nhân viên. Dữ liệu có thể đã bị thay đổi.')).toBeInTheDocument()

    await user.click(screen.getByRole('button', { name: 'Khóa nhân viên Trần Thu Ngân' }))
    await user.click(within(screen.getByRole('dialog', { name: 'Khóa hồ sơ nhân viên' })).getByRole('button', { name: 'Khóa' }))
    expect(await screen.findByText('Đã khóa hồ sơ nhân viên.')).toBeInTheDocument()
    expect(setEmployeeActive).toHaveBeenLastCalledWith(cashierProfile.employeeId, false)
    expect(within(rowOf('Trần Thu Ngân')).getByText('Đã khóa')).toBeInTheDocument()
  })

  it.each(['ADMIN', 'CASHIER', 'WAREHOUSE_STAFF'])('%s opening /employees directly gets 403 and no API call', async (roleCode) => {
    signInAs(roleCode)
    renderApp('/employees')
    expect(await screen.findByText('403 — Bạn không có quyền truy cập trang này')).toBeInTheDocument()
    expect(listEmployees).not.toHaveBeenCalled()
  })

  it('denies the page when the role cannot be determined', async () => {
    vi.mocked(getCurrentUser).mockRejectedValue(apiError(500))
    renderApp('/employees')
    expect(await screen.findByText('403 — Bạn không có quyền truy cập trang này')).toBeInTheDocument()
    expect(screen.getByText(/Không xác định được vai trò/)).toBeInTheDocument()
    expect(listEmployees).not.toHaveBeenCalled()
  })
})
