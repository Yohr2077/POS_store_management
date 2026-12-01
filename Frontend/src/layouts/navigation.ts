import { ACCOUNT_MANAGER_ROLES, EMPLOYEE_MANAGER_ROLES, NON_BUSINESS_ROLES } from '../services/auth/permissions'
import type { RoleCode } from '../types/employees'

export type NavIcon =
  | 'overview'
  | 'products'
  | 'categories'
  | 'suppliers'
  | 'purchasing'
  | 'inventory'
  | 'pos'
  | 'sales'
  | 'employees'
  | 'accounts'

export interface NavItem {
  label: string
  path: string
  icon: NavIcon
  /** False for modules whose screens are planned for a later task. */
  available: boolean
  /**
   * Allow list: only these roles (from GET /auth/me) see the item. It stays hidden while the
   * role is loading or unknown.
   */
  roles?: readonly RoleCode[]
  /** Deny list: hidden for these roles once the role is known (e.g. ADMIN has no business rights). */
  hiddenFor?: readonly RoleCode[]
}

export const NAV_ITEMS: NavItem[] = [
  { label: 'Tổng quan', path: '/dashboard', icon: 'overview', available: true },
  { label: 'Sản phẩm', path: '/products', icon: 'products', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'Danh mục', path: '/categories', icon: 'categories', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'Nhà cung cấp', path: '/suppliers', icon: 'suppliers', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'Nhập hàng', path: '/purchasing', icon: 'purchasing', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'Tồn kho', path: '/inventory', icon: 'inventory', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'POS', path: '/pos', icon: 'pos', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'Lịch sử bán hàng', path: '/sales', icon: 'sales', available: true, hiddenFor: NON_BUSINESS_ROLES },
  { label: 'Nhân viên', path: '/employees', icon: 'employees', available: true, roles: EMPLOYEE_MANAGER_ROLES },
  { label: 'Tài khoản', path: '/accounts', icon: 'accounts', available: true, roles: ACCOUNT_MANAGER_ROLES },
]

export function visibleNavItems(roleCode: RoleCode | null): NavItem[] {
  return NAV_ITEMS.filter((item) => {
    if (item.roles && (roleCode === null || !item.roles.includes(roleCode))) return false
    if (item.hiddenFor && roleCode !== null && item.hiddenFor.includes(roleCode)) return false
    return true
  })
}
