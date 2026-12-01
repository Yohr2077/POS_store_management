import { useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Button } from '../../components/ui/Button'
import { EmptyState, ErrorState, LoadingState } from '../../components/ui/DataState'
import { FilterSelect, PageHeader, Panel, SearchInput, Toolbar } from '../../components/ui/PageHeader'
import { Pagination } from '../../components/ui/Pagination'
import { Pill } from '../../components/ui/Pill'
import { useDebouncedValue } from '../../hooks/useDebouncedValue'
import { usePagedList } from '../../hooks/usePagedList'
import { listPurchases } from '../../services/purchasing/purchaseService'
import type { PurchaseStatus } from '../../types/purchasing'
import { formatCurrency } from '../../utils/format'
import { formatDateTime, shortCode } from '../../utils/inventoryFormat'
import { PURCHASE_STATUS_LABELS, purchaseStatusTone } from '../../utils/statusLabels'

const PAGE_SIZE = 20
const STATUS_OPTIONS = [
  { value: '', label: 'Tất cả trạng thái' },
  { value: 'DRAFT', label: PURCHASE_STATUS_LABELS.DRAFT },
  { value: 'RECEIVED', label: PURCHASE_STATUS_LABELS.RECEIVED },
  { value: 'CANCELLED', label: PURCHASE_STATUS_LABELS.CANCELLED },
]

function PurchasesPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const debouncedSearch = useDebouncedValue(search)

  const { data, isLoading, error, reload } = usePagedList(
    () =>
      listPurchases({
        page,
        pageSize: PAGE_SIZE,
        search: debouncedSearch,
        status: (status || undefined) as PurchaseStatus | undefined,
      }),
    JSON.stringify([page, debouncedSearch, status]),
  )
  const hasFilters = Boolean(search || status)

  return (
    <>
      <PageHeader
        title="Nhập hàng"
        description="Phiếu mua hàng, nhận hàng theo lô và hạn sử dụng."
        actions={<Button onClick={() => navigate('/purchasing/new')}>Tạo phiếu mua hàng</Button>}
      />
      <Panel>
        <Toolbar>
          <SearchInput
            label="Tìm phiếu mua hàng"
            placeholder="Tìm theo tên nhà cung cấp"
            value={search}
            onChange={(value) => {
              setSearch(value)
              setPage(1)
            }}
          />
          <FilterSelect
            label="Lọc theo trạng thái"
            value={status}
            options={STATUS_OPTIONS}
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
            title={hasFilters ? 'Không có phiếu phù hợp' : 'Chưa có phiếu mua hàng nào'}
            description={hasFilters ? 'Thử thay đổi từ khóa hoặc bộ lọc.' : 'Tạo phiếu mua hàng đầu tiên để nhập hàng vào kho.'}
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Mã phiếu</th>
                    <th scope="col" className="px-5 py-3">Nhà cung cấp</th>
                    <th scope="col" className="px-5 py-3">Ngày tạo</th>
                    <th scope="col" className="px-5 py-3 text-right">Tổng tiền</th>
                    <th scope="col" className="px-5 py-3">Trạng thái</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((purchase) => (
                    <tr key={purchase.purchaseId} className="transition-colors hover:bg-slate-50/70">
                      <td className="whitespace-nowrap px-5 py-3.5 font-mono text-xs text-slate-700">
                        {shortCode('PO', purchase.purchaseId)}
                      </td>
                      <td className="px-5 py-3.5 font-medium text-slate-900">{purchase.supplierName}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 text-slate-600">{formatDateTime(purchase.createdAt)}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 text-right font-medium tabular-nums text-slate-900">
                        {formatCurrency(purchase.totalAmount)}
                      </td>
                      <td className="px-5 py-3.5">
                        <Pill tone={purchaseStatusTone(purchase.status)}>{PURCHASE_STATUS_LABELS[purchase.status] ?? purchase.status}</Pill>
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        <Link
                          to={`/purchasing/${purchase.purchaseId}`}
                          aria-label={`Xem phiếu ${shortCode('PO', purchase.purchaseId)}`}
                          className="inline-flex h-8 items-center rounded-lg border border-slate-300 bg-white px-3 text-xs font-semibold text-slate-700 transition-colors hover:bg-slate-50 focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-emerald-700"
                        >
                          Xem
                        </Link>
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
    </>
  )
}

export default PurchasesPage
