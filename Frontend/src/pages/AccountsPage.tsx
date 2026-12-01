import { useState } from 'react'
import { AccountModal } from '../components/accounts/AccountModal'
import { CreateAccountModal } from '../components/accounts/CreateAccountModal'
import { Button } from '../components/ui/Button'
import { ConfirmDialog } from '../components/ui/ConfirmDialog'
import { EmptyState, ErrorState, LoadingState } from '../components/ui/DataState'
import { PageHeader, Panel } from '../components/ui/PageHeader'
import { Pagination } from '../components/ui/Pagination'
import { Pill } from '../components/ui/Pill'
import { StatusBadge } from '../components/ui/StatusBadge'
import { useAuth } from '../contexts/AuthContext'
import { useToast } from '../contexts/ToastContext'
import { usePagedList } from '../hooks/usePagedList'
import { listAccounts, setAccountActive } from '../services/accounts/accountService'
import { toApiError } from '../services/apiErrors'
import { roleLabel } from '../services/auth/permissions'
import type { Account } from '../types/employees'

const PAGE_SIZE = 20

function rolePill(roleCode: string) {
  const tone = roleCode === 'ADMIN' ? 'danger' : roleCode === 'MANAGER' ? 'info' : 'muted'
  return <Pill tone={tone}>{roleLabel(roleCode)}</Pill>
}

/** Login accounts (ADMIN only; the route is guarded by RequireRole). */
function AccountsPage() {
  const { user } = useAuth()
  const { showSuccess, showError } = useToast()
  const [page, setPage] = useState(1)
  const [isCreating, setIsCreating] = useState(false)
  const [managedUserId, setManagedUserId] = useState<string | null>(null)
  const [statusTarget, setStatusTarget] = useState<Account | null>(null)
  const signedInEmail = user?.email.trim().toLowerCase() ?? ''

  const { data, isLoading, error, reload, replaceItem } = usePagedList(
    () => listAccounts({ page, pageSize: PAGE_SIZE }),
    String(page),
  )

  async function confirmStatusChange() {
    if (!statusTarget) return
    try {
      const updated = await setAccountActive(statusTarget.userId, !statusTarget.isActive)
      showSuccess(updated.isActive ? 'Đã mở khóa tài khoản.' : 'Đã khóa tài khoản.')
      replaceItem((item) => item.userId === updated.userId, updated)
    } catch (reason) {
      showError(toApiError(reason).message)
    } finally {
      setStatusTarget(null)
    }
  }

  return (
    <>
      <PageHeader
        title="Tài khoản"
        description="Tài khoản đăng nhập của nhân viên. Hồ sơ nhân viên do Quản lý quản lý riêng."
        actions={<Button onClick={() => setIsCreating(true)}>Tạo tài khoản</Button>}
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
          <EmptyState title="Chưa có tài khoản nào" description="Tạo tài khoản cho một hồ sơ nhân viên đang hoạt động." />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Nhân viên</th>
                    <th scope="col" className="px-5 py-3">Email đăng nhập</th>
                    <th scope="col" className="px-5 py-3">Vai trò</th>
                    <th scope="col" className="px-5 py-3">Trạng thái tài khoản</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((account) => {
                    const name = account.fullName ?? 'Chưa có họ tên'
                    const isSelf = account.email.toLowerCase() === signedInEmail
                    return (
                      <tr key={account.userId} className="transition-colors hover:bg-slate-50/70">
                        <td className="px-5 py-3.5">
                          <p className={`font-medium ${account.fullName ? 'text-slate-900' : 'italic text-slate-400'}`}>
                            {name}
                            {isSelf && <span className="ml-2 text-xs font-normal not-italic text-emerald-700">(Bạn)</span>}
                          </p>
                          <p className="mt-0.5 font-mono text-[11px] text-slate-400">Mã NV: {account.employeeId}</p>
                        </td>
                        <td className="px-5 py-3.5 text-slate-600">{account.email}</td>
                        <td className="px-5 py-3.5">{rolePill(account.roleCode)}</td>
                        <td className="px-5 py-3.5">
                          <StatusBadge active={account.isActive} activeLabel="Đang hoạt động" inactiveLabel="Đã khóa" />
                        </td>
                        <td className="px-5 py-3.5">
                          <div className="flex justify-end gap-2">
                            <Button variant="secondary" size="sm" onClick={() => setManagedUserId(account.userId)} aria-label={`Quản lý tài khoản ${account.email}`}>
                              Quản lý
                            </Button>
                            {!isSelf && (
                              <Button
                                variant={account.isActive ? 'danger' : 'secondary'}
                                size="sm"
                                onClick={() => setStatusTarget(account)}
                                aria-label={`${account.isActive ? 'Khóa' : 'Mở khóa'} tài khoản ${account.email}`}
                              >
                                {account.isActive ? 'Khóa' : 'Mở khóa'}
                              </Button>
                            )}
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

      {isCreating && (
        <CreateAccountModal
          onClose={() => setIsCreating(false)}
          onCreated={() => {
            setIsCreating(false)
            reload()
          }}
          onEmployeeConflict={reload}
        />
      )}

      {managedUserId && <AccountModal userId={managedUserId} onClose={() => setManagedUserId(null)} onChanged={reload} />}

      {statusTarget && (
        <ConfirmDialog
          title={statusTarget.isActive ? 'Khóa tài khoản' : 'Mở khóa tài khoản'}
          confirmLabel={statusTarget.isActive ? 'Khóa' : 'Mở khóa'}
          tone={statusTarget.isActive ? 'danger' : 'primary'}
          onConfirm={confirmStatusChange}
          onClose={() => setStatusTarget(null)}
        >
          <p>
            {statusTarget.isActive
              ? `Khóa tài khoản ${statusTarget.email}? Tài khoản sẽ không đăng nhập được nữa.`
              : `Mở khóa tài khoản ${statusTarget.email}? Tài khoản sẽ đăng nhập được trở lại.`}
          </p>
          <p className="text-slate-500">Thao tác này chỉ thay đổi tài khoản đăng nhập, không thay đổi hồ sơ nhân viên.</p>
          {statusTarget.isActive && statusTarget.roleCode === 'ADMIN' && (
            <p className="text-amber-700">Hệ thống không cho khóa ADMIN cuối cùng đang hoạt động.</p>
          )}
        </ConfirmDialog>
      )}
    </>
  )
}

export default AccountsPage
