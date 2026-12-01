import { Link } from 'react-router-dom'
import { PageHeader } from '../components/ui/PageHeader'
import { useAuth } from '../contexts/AuthContext'
import { NAV_ITEMS, visibleNavItems } from '../layouts/navigation'
import { NavIconGlyph } from '../layouts/NavIconGlyph'

const DESCRIPTIONS: Record<string, string> = {
  '/products': 'Thêm, chỉnh sửa và ngừng kinh doanh sản phẩm, giá bán.',
  '/categories': 'Quản lý danh mục và quy định hạn sử dụng.',
  '/suppliers': 'Thông tin liên hệ và trạng thái hợp tác.',
  '/purchasing': 'Đơn nhập, nhận hàng theo lô và hạn sử dụng.',
  '/inventory': 'Tồn kho theo sản phẩm, lô và hạn sử dụng.',
  '/pos': 'Bán hàng tại quầy, thanh toán tiền mặt hoặc QR.',
  '/sales': 'Tra cứu đơn hàng đã bán.',
  '/employees': 'Hồ sơ nhân viên: thêm, sửa và khóa hồ sơ.',
  '/accounts': 'Tài khoản đăng nhập: tạo, đổi email, vai trò, khóa và đặt lại mật khẩu.',
}

function DashboardPage() {
  const { roleCode } = useAuth()
  // Same role rules as the sidebar (GET /auth/me), so no card links to a forbidden module.
  const modules = visibleNavItems(roleCode).filter((item) => item.path !== '/dashboard')

  return (
    <>
      <PageHeader
        title="Tổng quan"
        description="Chọn một khu vực để bắt đầu làm việc."
      />
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        {modules.map((item) =>
          item.available ? (
            <Link
              key={item.path}
              to={item.path}
              className="group rounded-2xl bg-white p-5 shadow-sm ring-1 ring-slate-200 transition hover:-translate-y-0.5 hover:shadow-md hover:ring-emerald-300 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-700"
            >
              <ModuleCardContent label={item.label} icon={item.icon} description={DESCRIPTIONS[item.path]} />
            </Link>
          ) : (
            <div key={item.path} className="rounded-2xl border border-dashed border-slate-300 bg-white/60 p-5">
              <ModuleCardContent
                label={item.label}
                icon={item.icon}
                description={DESCRIPTIONS[item.path]}
                badge="Sắp có"
              />
            </div>
          ),
        )}
      </div>
    </>
  )
}

function ModuleCardContent({
  label,
  icon,
  description,
  badge,
}: {
  label: string
  icon: (typeof NAV_ITEMS)[number]['icon']
  description?: string
  badge?: string
}) {
  return (
    <div className="flex items-start gap-4">
      <span
        className={`flex size-11 shrink-0 items-center justify-center rounded-xl ${
          badge ? 'bg-slate-100 text-slate-400' : 'bg-emerald-50 text-emerald-700'
        }`}
      >
        <NavIconGlyph icon={icon} />
      </span>
      <div>
        <p className="flex items-center gap-2 text-sm font-semibold text-slate-900">
          {label}
          {badge && (
            <span className="rounded-md bg-slate-100 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-slate-500">
              {badge}
            </span>
          )}
        </p>
        {description && <p className="mt-1 text-sm text-slate-500">{description}</p>}
      </div>
    </div>
  )
}

export default DashboardPage
