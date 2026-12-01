import { useState } from 'react'
import { SupplierFormModal } from '../components/catalog/SupplierFormModal'
import { Button } from '../components/ui/Button'
import { EmptyState, ErrorState, LoadingState } from '../components/ui/DataState'
import { FilterSelect, PageHeader, Panel, SearchInput, Toolbar } from '../components/ui/PageHeader'
import { Pagination } from '../components/ui/Pagination'
import { StatusBadge } from '../components/ui/StatusBadge'
import { STATUS_FILTER_OPTIONS, parseStatusFilter } from '../components/ui/formStyles'
import { useToast } from '../contexts/ToastContext'
import { useDebouncedValue } from '../hooks/useDebouncedValue'
import { usePagedList } from '../hooks/usePagedList'
import { toApiError } from '../services/apiErrors'
import { listSuppliers, setSupplierActive } from '../services/catalog/supplierService'
import type { Supplier } from '../types/catalog'

const PAGE_SIZE = 20

function SuppliersPage() {
  const { showSuccess, showError } = useToast()
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<Supplier | null | undefined>(undefined)
  const [pendingId, setPendingId] = useState<string | null>(null)
  const debouncedSearch = useDebouncedValue(search)
  const isActive = parseStatusFilter(status)

  const { data, isLoading, error, reload, replaceItem } = usePagedList(
    () => listSuppliers({ page, pageSize: PAGE_SIZE, search: debouncedSearch, isActive }),
    JSON.stringify([page, debouncedSearch, status]),
  )

  async function toggleStatus(supplier: Supplier) {
    setPendingId(supplier.supplierId)
    try {
      const updated = await setSupplierActive(supplier.supplierId, !supplier.isActive)
      showSuccess(updated.isActive ? 'Đã kích hoạt nhà cung cấp.' : 'Đã ngừng hợp tác với nhà cung cấp.')
      if (isActive === undefined) {
        replaceItem((item) => item.supplierId === updated.supplierId, updated)
      } else {
        reload()
      }
    } catch (reason) {
      showError(toApiError(reason).message)
    } finally {
      setPendingId(null)
    }
  }

  const hasFilters = Boolean(search || status)

  return (
    <>
      <PageHeader
        title="Nhà cung cấp"
        description="Thông tin liên hệ và trạng thái hợp tác của nhà cung cấp."
        actions={<Button onClick={() => setEditing(null)}>Thêm nhà cung cấp</Button>}
      />
      <Panel>
        <Toolbar>
          <SearchInput
            label="Tìm nhà cung cấp"
            placeholder="Tìm theo tên, người liên hệ, email, SĐT"
            value={search}
            onChange={(value) => {
              setSearch(value)
              setPage(1)
            }}
          />
          <FilterSelect
            label="Lọc theo trạng thái"
            value={status}
            options={STATUS_FILTER_OPTIONS}
            onChange={(value) => {
              setStatus(value)
              setPage(1)
            }}
          />
          {isLoading && data && (
            <span role="status" className="text-xs text-slate-500">
              Đang cập nhật...
            </span>
          )}
        </Toolbar>
        {isLoading && !data ? (
          <LoadingState />
        ) : error ? (
          <ErrorState message={error.message} onRetry={error.status === 403 ? undefined : reload} />
        ) : !data || data.items.length === 0 ? (
          <EmptyState
            title={hasFilters ? 'Không có nhà cung cấp phù hợp' : 'Chưa có nhà cung cấp nào'}
            description={hasFilters ? 'Thử thay đổi từ khóa hoặc bộ lọc.' : 'Thêm nhà cung cấp để bắt đầu nhập hàng.'}
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Nhà cung cấp</th>
                    <th scope="col" className="px-5 py-3">Người liên hệ</th>
                    <th scope="col" className="px-5 py-3">Số điện thoại</th>
                    <th scope="col" className="px-5 py-3">Email</th>
                    <th scope="col" className="px-5 py-3">Địa chỉ</th>
                    <th scope="col" className="px-5 py-3">Trạng thái</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((supplier) => (
                    <tr key={supplier.supplierId} className="transition-colors hover:bg-slate-50/70">
                      <td className="px-5 py-3.5 font-medium text-slate-900">{supplier.name}</td>
                      <td className="px-5 py-3.5 text-slate-600">{supplier.contactName ?? '—'}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 tabular-nums text-slate-600">{supplier.phoneNumber ?? '—'}</td>
                      <td className="px-5 py-3.5 text-slate-600">{supplier.email ?? '—'}</td>
                      <td className="max-w-xs truncate px-5 py-3.5 text-slate-500">{supplier.address ?? '—'}</td>
                      <td className="px-5 py-3.5">
                        <StatusBadge active={supplier.isActive} activeLabel="Đang hợp tác" inactiveLabel="Ngừng hợp tác" />
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="flex justify-end gap-2">
                          <Button variant="secondary" size="sm" onClick={() => setEditing(supplier)} aria-label={`Sửa nhà cung cấp ${supplier.name}`}>
                            Sửa
                          </Button>
                          <Button
                            variant={supplier.isActive ? 'danger' : 'secondary'}
                            size="sm"
                            disabled={pendingId === supplier.supplierId}
                            onClick={() => toggleStatus(supplier)}
                            aria-label={`${supplier.isActive ? 'Ngừng' : 'Kích hoạt'} nhà cung cấp ${supplier.name}`}
                          >
                            {supplier.isActive ? 'Ngừng' : 'Kích hoạt'}
                          </Button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination page={data.page} totalPages={data.totalPages} totalItems={data.totalItems} onPageChange={setPage} />
          </>
        )}
      </Panel>

      {editing !== undefined && (
        <SupplierFormModal
          supplier={editing}
          onClose={() => setEditing(undefined)}
          onSaved={() => {
            setEditing(undefined)
            reload()
          }}
        />
      )}
    </>
  )
}

export default SuppliersPage
