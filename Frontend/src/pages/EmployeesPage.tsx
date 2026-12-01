import { useState } from 'react'
import { EmployeeFormModal } from '../components/employees/EmployeeFormModal'
import { Button } from '../components/ui/Button'
import { ConfirmDialog } from '../components/ui/ConfirmDialog'
import { EmptyState, ErrorState, LoadingState } from '../components/ui/DataState'
import { PageHeader, Panel } from '../components/ui/PageHeader'
import { Pagination } from '../components/ui/Pagination'
import { Pill } from '../components/ui/Pill'
import { StatusBadge } from '../components/ui/StatusBadge'
import { useToast } from '../contexts/ToastContext'
import { usePagedList } from '../hooks/usePagedList'
import { toApiError } from '../services/apiErrors'
import { listEmployees, setEmployeeActive } from '../services/employees/employeeService'
import type { Employee } from '../types/employees'

const PAGE_SIZE = 20

/**
 * Employee profiles (MANAGER only; the route is guarded by RequireRole).
 * No login data is shown here: only whether a profile already has an account.
 */
function EmployeesPage() {
  const { showSuccess, showError } = useToast()
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<Employee | null | undefined>(undefined)
  const [statusTarget, setStatusTarget] = useState<Employee | null>(null)

  const { data, isLoading, error, reload, replaceItem } = usePagedList(
    () => listEmployees({ page, pageSize: PAGE_SIZE }),
    String(page),
  )

  async function confirmStatusChange() {
    if (!statusTarget) return
    try {
      const updated = await setEmployeeActive(statusTarget.employeeId, !statusTarget.isActive)
      showSuccess(updated.isActive ? 'Đã mở khóa hồ sơ nhân viên.' : 'Đã khóa hồ sơ nhân viên.')
      replaceItem((item) => item.employeeId === updated.employeeId, updated)
    } catch (reason) {
      showError(toApiError(reason).message)
    } finally {
      setStatusTarget(null)
    }
  }

  return (
    <>
      <PageHeader
        title="Nhân viên"
        description="Hồ sơ nhân viên của cửa hàng. Tài khoản đăng nhập do Quản trị viên quản lý riêng."
        actions={<Button onClick={() => setEditing(null)}>Thêm nhân viên</Button>}
      />
      <Panel>
        {isLoading && data && (
          <p role="status" className="border-b border-slate-100 px-5 py-2 text-xs text-slate-500">
            Đang cập nhật...
          </p>
        )}
        {isLoading && !data ? (
          <LoadingState />
        ) : error ? (
          <ErrorState message={error.message} onRetry={error.status === 403 ? undefined : reload} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState title="Chưa có nhân viên nào" description="Thêm hồ sơ nhân viên để bắt đầu." />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Họ tên</th>
                    <th scope="col" className="px-5 py-3">Số điện thoại</th>
                    <th scope="col" className="px-5 py-3">Tài khoản</th>
                    <th scope="col" className="px-5 py-3">Trạng thái hồ sơ</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((employee) => {
                    const name = employee.fullName ?? 'Chưa có họ tên'
                    return (
                      <tr key={employee.employeeId} className="transition-colors hover:bg-slate-50/70">
                        <td className="px-5 py-3.5">
                          <p className={`font-medium ${employee.fullName ? 'text-slate-900' : 'italic text-slate-400'}`}>{name}</p>
                        </td>
                        <td className="whitespace-nowrap px-5 py-3.5 tabular-nums text-slate-600">{employee.phoneNumber ?? '—'}</td>
                        <td className="px-5 py-3.5">
                          {employee.hasAccount ? <Pill tone="success">Đã có tài khoản</Pill> : <Pill tone="muted">Chưa có tài khoản</Pill>}
                        </td>
                        <td className="px-5 py-3.5">
                          <StatusBadge active={employee.isActive} activeLabel="Đang làm việc" inactiveLabel="Đã khóa" />
                        </td>
                        <td className="px-5 py-3.5">
                          <div className="flex justify-end gap-2">
                            <Button variant="secondary" size="sm" onClick={() => setEditing(employee)} aria-label={`Sửa nhân viên ${name}`}>
                              Sửa
                            </Button>
                            <Button
                              variant={employee.isActive ? 'danger' : 'secondary'}
                              size="sm"
                              onClick={() => setStatusTarget(employee)}
                              aria-label={`${employee.isActive ? 'Khóa' : 'Mở khóa'} nhân viên ${name}`}
                            >
                              {employee.isActive ? 'Khóa' : 'Mở khóa'}
                            </Button>
                          </div>
                        </td>
                      </tr>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination page={data.page} totalPages={data.totalPages} totalItems={data.totalItems} onPageChange={setPage} />
          </>
        )}
      </Panel>

      {editing !== undefined && (
        <EmployeeFormModal
          employee={editing}
          onClose={() => setEditing(undefined)}
          onSaved={(saved) => {
            setEditing(undefined)
            if (editing === null) {
              reload()
            } else {
              replaceItem((item) => item.employeeId === saved.employeeId, saved)
            }
          }}
        />
      )}

      {statusTarget && (
        <ConfirmDialog
          title={statusTarget.isActive ? 'Khóa hồ sơ nhân viên' : 'Mở khóa hồ sơ nhân viên'}
          confirmLabel={statusTarget.isActive ? 'Khóa' : 'Mở khóa'}
          tone={statusTarget.isActive ? 'danger' : 'primary'}
          onConfirm={confirmStatusChange}
          onClose={() => setStatusTarget(null)}
        >
          <p>
            {statusTarget.isActive
              ? `Khóa hồ sơ của ${statusTarget.fullName ?? 'nhân viên này'}? Nhân viên bị khóa sẽ không bán hàng được tại POS.`
              : `Mở khóa hồ sơ của ${statusTarget.fullName ?? 'nhân viên này'}?`}
          </p>
          <p className="text-amber-700">
            Thao tác này chỉ thay đổi hồ sơ nhân viên, không khóa hoặc mở khóa tài khoản đăng nhập. Tài khoản do Quản trị viên quản lý.
          </p>
        </ConfirmDialog>
      )}
    </>
  )
}

export default EmployeesPage
