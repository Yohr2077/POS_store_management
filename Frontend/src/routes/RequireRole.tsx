import type { ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { EmptyState, LoadingState } from '../components/ui/DataState'
import { PageHeader, Panel } from '../components/ui/PageHeader'
import { useAuth } from '../contexts/AuthContext'
import type { RoleCode } from '../types/employees'

interface RequireRoleProps {
  /** Roles allowed to open the route (role from GET /auth/me). */
  roles: readonly RoleCode[]
  title: string
  children: ReactNode
}

/**
 * Route guard by role. Hiding a menu is not enough: a direct URL is also checked here.
 * The page is not rendered (and calls no API) unless the role is known and allowed; the Backend
 * still enforces every request.
 */
export function RequireRole({ roles, title, children }: RequireRoleProps) {
  const { roleCode, isRoleLoading } = useAuth()

  if (isRoleLoading) {
    return (
      <>
        <PageHeader title={title} />
        <Panel>
          <LoadingState label="Đang kiểm tra quyền truy cập..." />
        </Panel>
      </>
    )
  }

  if (roleCode === null || !roles.includes(roleCode)) {
    return (
      <>
        <PageHeader title={title} />
        <Panel>
          <EmptyState
            title="403 — Bạn không có quyền truy cập trang này"
            description={
              roleCode === null
                ? 'Không xác định được vai trò của tài khoản. Vui lòng tải lại trang hoặc đăng nhập lại.'
                : 'Trang này dành cho vai trò khác. Liên hệ quản trị viên nếu bạn cần quyền truy cập.'
            }
            action={
              <Link to="/dashboard" className="text-sm font-semibold text-emerald-700 transition-colors hover:text-emerald-800">
                Về trang tổng quan
              </Link>
            }
          />
        </Panel>
      </>
    )
  }

  return <>{children}</>
}
