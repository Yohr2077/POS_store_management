import { useState } from 'react'
import { NavLink, Outlet, useLocation } from 'react-router-dom'
import { useAuth } from '../contexts/AuthContext'
import { ToastProvider } from '../contexts/ToastContext'
import { NAV_ITEMS, visibleNavItems } from './navigation'
import { NavIconGlyph } from './NavIconGlyph'

function BrandMark() {
  return (
    <span className="flex size-9 items-center justify-center rounded-xl bg-emerald-400 text-emerald-950">
      <svg aria-hidden="true" viewBox="0 0 32 32" className="size-5 fill-none">
        <path d="M7.5 12.5h17l-1.4 14h-14l-1.6-14Z" stroke="currentColor" strokeLinecap="round" strokeLinejoin="round" strokeWidth="2.2" />
        <path d="M12 13V9a4 4 0 0 1 8 0v4" stroke="currentColor" strokeLinecap="round" strokeWidth="2.2" />
      </svg>
    </span>
  )
}

function Sidebar({ onNavigate }: { onNavigate: () => void }) {
  const { roleCode } = useAuth()
  return (
    <div className="flex h-full flex-col bg-[#0f2f24] text-emerald-50">
      <div className="flex items-center gap-3 px-5 py-5">
        <BrandMark />
        <div>
          <p className="text-base font-bold tracking-tight text-white">BaoMart</p>
          <p className="text-xs text-emerald-100/60">Quản lý cửa hàng</p>
        </div>
      </div>
      <nav aria-label="Điều hướng chính" className="flex-1 space-y-1 px-3 py-2">
        {visibleNavItems(roleCode).map((item) => (
          <NavLink
            key={item.path}
            to={item.path}
            onClick={onNavigate}
            className={({ isActive }) =>
              `group flex items-center gap-3 rounded-xl px-3 py-2.5 text-sm font-medium transition-colors focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-300 ${
                isActive
                  ? 'bg-emerald-400/15 text-white ring-1 ring-emerald-300/20'
                  : 'text-emerald-50/70 hover:bg-white/5 hover:text-white'
              }`
            }
          >
            <NavIconGlyph icon={item.icon} />
            <span className="flex-1">{item.label}</span>
            {!item.available && (
              <span className="rounded-md bg-white/10 px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wide text-emerald-100/70">
                Sắp có
              </span>
            )}
          </NavLink>
        ))}
      </nav>
      <p className="px-5 py-4 text-xs text-emerald-100/40">© BaoMart</p>
    </div>
  )
}

export function AppLayout() {
  const { user, logout } = useAuth()
  const location = useLocation()
  const [isMenuOpen, setIsMenuOpen] = useState(false)
  const current = NAV_ITEMS.find((item) => location.pathname.startsWith(item.path))
  const email = user?.email ?? ''

  return (
    <div className="min-h-screen bg-slate-50 text-slate-900">
      <aside className="fixed inset-y-0 left-0 z-30 hidden w-64 lg:block print:hidden">
        <Sidebar onNavigate={() => undefined} />
      </aside>

      {isMenuOpen && (
        <div className="fixed inset-0 z-40 lg:hidden print:hidden">
          <div aria-hidden="true" className="absolute inset-0 bg-slate-900/40" onClick={() => setIsMenuOpen(false)} />
          <aside className="relative h-full w-64 shadow-xl">
            <Sidebar onNavigate={() => setIsMenuOpen(false)} />
          </aside>
        </div>
      )}

      <div className="lg:pl-64 print:pl-0">
        <header className="sticky top-0 z-20 flex h-16 print:hidden items-center gap-4 border-b border-slate-200 bg-white/95 px-4 backdrop-blur sm:px-6">
          <button
            type="button"
            onClick={() => setIsMenuOpen(true)}
            aria-label="Mở menu"
            className="rounded-lg p-2 text-slate-600 transition-colors hover:bg-slate-100 lg:hidden"
          >
            <svg aria-hidden="true" viewBox="0 0 24 24" className="size-5 fill-none">
              <path d="M4 7h16M4 12h16M4 17h16" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" />
            </svg>
          </button>
          <p className="flex-1 truncate text-sm font-medium text-slate-500">{current?.label ?? 'BaoMart'}</p>
          <div className="flex items-center gap-3">
            <span
              aria-hidden="true"
              className="hidden size-9 items-center justify-center rounded-full bg-emerald-100 text-sm font-semibold uppercase text-emerald-800 sm:flex"
            >
              {email.charAt(0) || '?'}
            </span>
            <div className="hidden text-right sm:block">
              <p className="text-xs text-slate-500">Đang đăng nhập</p>
              <p className="max-w-56 truncate text-sm font-medium text-slate-800">{email}</p>
            </div>
            <button
              type="button"
              onClick={logout}
              className="rounded-xl border border-slate-300 bg-white px-3.5 py-2 text-sm font-semibold text-slate-700 transition-colors hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-700"
            >
              Đăng xuất
            </button>
          </div>
        </header>
        <main className="mx-auto w-full max-w-7xl px-4 py-6 sm:px-6 lg:px-8 lg:py-8 print:max-w-none print:p-0">
          <ToastProvider>
            <Outlet />
          </ToastProvider>
        </main>
      </div>
    </div>
  )
}
