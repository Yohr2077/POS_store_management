import { Navigate, Route, Routes } from 'react-router-dom'
import { AppLayout } from '../layouts/AppLayout'
import CategoriesPage from '../pages/CategoriesPage'
import DashboardPage from '../pages/DashboardPage'
import AccountsPage from '../pages/AccountsPage'
import EmployeesPage from '../pages/EmployeesPage'
import InventoryPage from '../pages/InventoryPage'
import LoginPage from '../pages/LoginPage'
import ProductsPage from '../pages/ProductsPage'
import SuppliersPage from '../pages/SuppliersPage'
import PosPage from '../pages/pos/PosPage'
import PurchaseDetailPage from '../pages/purchasing/PurchaseDetailPage'
import PurchaseFormPage from '../pages/purchasing/PurchaseFormPage'
import PurchasesPage from '../pages/purchasing/PurchasesPage'
import SalesOrderDetailPage from '../pages/sales/SalesOrderDetailPage'
import SalesPage from '../pages/sales/SalesPage'
import { ACCOUNT_MANAGER_ROLES, EMPLOYEE_MANAGER_ROLES } from '../services/auth/permissions'
import { ProtectedRoute } from './ProtectedRoute'
import { RequireRole } from './RequireRole'

export function AppRoutes() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route element={<ProtectedRoute />}>
        <Route element={<AppLayout />}>
          <Route path="/dashboard" element={<DashboardPage />} />
          <Route path="/products" element={<ProductsPage />} />
          <Route path="/categories" element={<CategoriesPage />} />
          <Route path="/suppliers" element={<SuppliersPage />} />
          <Route path="/purchasing" element={<PurchasesPage />} />
          <Route path="/purchasing/new" element={<PurchaseFormPage key="new" />} />
          <Route path="/purchasing/:purchaseId" element={<PurchaseDetailPage />} />
          <Route path="/purchasing/:purchaseId/edit" element={<PurchaseFormPage key="edit" />} />
          <Route path="/inventory" element={<InventoryPage />} />
          <Route path="/pos" element={<PosPage />} />
          <Route path="/sales" element={<SalesPage />} />
          <Route path="/sales/:saleId" element={<SalesOrderDetailPage />} />
          <Route
            path="/employees"
            element={
              <RequireRole roles={EMPLOYEE_MANAGER_ROLES} title="Nhân viên">
                <EmployeesPage />
              </RequireRole>
            }
          />
          <Route
            path="/accounts"
            element={
              <RequireRole roles={ACCOUNT_MANAGER_ROLES} title="Tài khoản">
                <AccountsPage />
              </RequireRole>
            }
          />
        </Route>
      </Route>
      <Route path="/" element={<Navigate to="/dashboard" replace />} />
      <Route path="*" element={<Navigate to="/dashboard" replace />} />
    </Routes>
  )
}
