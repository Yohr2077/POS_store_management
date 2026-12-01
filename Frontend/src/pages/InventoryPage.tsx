import { Fragment, useEffect, useState } from 'react'
import { MovementHistoryModal } from '../components/inventory/MovementHistoryModal'
import { Button } from '../components/ui/Button'
import { EmptyState, ErrorState, LoadingState } from '../components/ui/DataState'
import { FilterSelect, PageHeader, Panel, SearchInput, Toolbar } from '../components/ui/PageHeader'
import { Pagination } from '../components/ui/Pagination'
import { Pill } from '../components/ui/Pill'
import { useDebouncedValue } from '../hooks/useDebouncedValue'
import { usePagedList } from '../hooks/usePagedList'
import { getProduct } from '../services/catalog/productService'
import { listInventory } from '../services/inventory/inventoryService'
import type { InventoryItem, InventoryLotBalance } from '../types/inventory'
import {
  formatDateOnly,
  formatDateTime,
  formatQuantity,
  getExpiryState,
  storeToday,
  type ExpiryState,
} from '../utils/inventoryFormat'

const PAGE_SIZE = 20
const LOT_FILTERS = [
  { value: '', label: 'Tất cả lô' },
  { value: 'valid', label: 'Lô còn hạn' },
  { value: 'expired', label: 'Lô hết hạn' },
  { value: 'none', label: 'Lô không có HSD' },
]

const EXPIRY_PILL: Record<ExpiryState, { tone: 'success' | 'danger' | 'muted'; label: string }> = {
  valid: { tone: 'success', label: 'Còn hạn' },
  expired: { tone: 'danger', label: 'Hết hạn' },
  none: { tone: 'muted', label: 'Không có HSD' },
}

function InventoryPage() {
  const [search, setSearch] = useState('')
  const [lotFilter, setLotFilter] = useState('')
  const [page, setPage] = useState(1)
  const [expanded, setExpanded] = useState<ReadonlySet<string>>(new Set())
  const [history, setHistory] = useState<InventoryItem | null>(null)
  // productId -> unit name; the inventory API does not return units.
  const [units, setUnits] = useState<ReadonlyMap<string, string | null>>(new Map())
  const debouncedSearch = useDebouncedValue(search)
  const today = storeToday()

  const { data, isLoading, error, reload } = usePagedList(
    () => listInventory({ page, pageSize: PAGE_SIZE, search: debouncedSearch }),
    JSON.stringify([page, debouncedSearch]),
  )

  useEffect(() => {
    const missing = (data?.items ?? []).map((item) => item.productId).filter((id) => !units.has(id))
    if (missing.length === 0) return
    let isCurrent = true
    Promise.all(
      missing.map((id) =>
        getProduct(id).then(
          (product) => [id, product.unitName] as const,
          () => [id, null] as const,
        ),
      ),
    ).then((entries) => {
      if (isCurrent) setUnits((current) => new Map([...current, ...entries]))
    })
    return () => {
      isCurrent = false
    }
  }, [data, units])

  function toggle(productId: string) {
    setExpanded((current) => {
      const next = new Set(current)
      if (next.has(productId)) next.delete(productId)
      else next.add(productId)
      return next
    })
  }

  function visibleLots(item: InventoryItem): InventoryLotBalance[] {
    return item.lots.filter((lot) => !lotFilter || getExpiryState(lot.expiryDate, today) === lotFilter)
  }

  return (
    <>
      <PageHeader title="Tồn kho" description="Số lượng tồn theo sản phẩm và theo lô. Tồn kho chỉ thay đổi qua nhận hàng và bán hàng." />
      <Panel>
        <Toolbar>
          <SearchInput
            label="Tìm sản phẩm trong kho"
            placeholder="Tìm theo tên hoặc SKU"
            value={search}
            onChange={(value) => {
              setSearch(value)
              setPage(1)
            }}
          />
          <FilterSelect label="Lọc lô theo hạn sử dụng" value={lotFilter} options={LOT_FILTERS} onChange={setLotFilter} />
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
            title={search ? 'Không có sản phẩm phù hợp' : 'Kho chưa có hàng'}
            description={search ? 'Thử từ khóa khác.' : 'Tồn kho xuất hiện sau khi xác nhận nhận hàng.'}
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">SKU</th>
                    <th scope="col" className="px-5 py-3">Sản phẩm</th>
                    <th scope="col" className="px-5 py-3">Đơn vị</th>
                    <th scope="col" className="px-5 py-3 text-right">Tổng tồn</th>
                    <th scope="col" className="px-5 py-3">Lô</th>
                    <th scope="col" className="px-5 py-3">Cập nhật</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((item) => {
                    const isOpen = expanded.has(item.productId)
                    const expiredStock = item.lots.filter(
                      (lot) => lot.quantityOnHand > 0 && getExpiryState(lot.expiryDate, today) === 'expired',
                    ).length
                    const lots = visibleLots(item)
                    return (
                      <Fragment key={item.productId}>
                        <tr className="transition-colors hover:bg-slate-50/70">
                          <td className="whitespace-nowrap px-5 py-3.5 font-mono text-xs text-slate-700">{item.sku}</td>
                          <td className="px-5 py-3.5 font-medium text-slate-900">{item.productName}</td>
                          <td className="px-5 py-3.5 text-slate-600">{units.get(item.productId) ?? '—'}</td>
                          <td className="whitespace-nowrap px-5 py-3.5 text-right font-semibold tabular-nums text-slate-900">
                            {formatQuantity(item.quantityOnHand)}
                          </td>
                          <td className="px-5 py-3.5">
                            <span className="flex items-center gap-2 text-slate-600">
                              {item.lots.length} lô
                              {expiredStock > 0 && <Pill tone="danger">{expiredStock} lô hết hạn còn tồn</Pill>}
                            </span>
                          </td>
                          <td className="whitespace-nowrap px-5 py-3.5 text-slate-500">{formatDateTime(item.updatedAt)}</td>
                          <td className="px-5 py-3.5">
                            <div className="flex justify-end gap-2">
                              <Button
                                variant="secondary"
                                size="sm"
                                onClick={() => toggle(item.productId)}
                                aria-expanded={isOpen}
                                aria-label={`${isOpen ? 'Ẩn' : 'Xem'} lô của ${item.productName}`}
                              >
                                {isOpen ? 'Ẩn lô' : 'Xem lô'}
                              </Button>
                              <Button variant="ghost" size="sm" onClick={() => setHistory(item)} aria-label={`Lịch sử nhập xuất ${item.productName}`}>
                                Lịch sử
                              </Button>
                            </div>
                          </td>
                        </tr>
                        {isOpen && (
                          <tr className="bg-slate-50/60">
                            <td colSpan={7} className="px-5 py-4">
                              {lots.length === 0 ? (
                                <p className="text-sm text-slate-500">Không có lô phù hợp bộ lọc.</p>
                              ) : (
                                <table aria-label={`Lô của ${item.productName}`} className="min-w-full overflow-hidden rounded-xl bg-white text-left text-sm ring-1 ring-slate-200">
                                  <thead className="text-xs font-semibold uppercase tracking-wide text-slate-500">
                                    <tr>
                                      <th scope="col" className="px-4 py-2.5">Mã lô</th>
                                      <th scope="col" className="px-4 py-2.5">Hạn sử dụng</th>
                                      <th scope="col" className="px-4 py-2.5">Tình trạng</th>
                                      <th scope="col" className="px-4 py-2.5 text-right">Số lượng</th>
                                      <th scope="col" className="px-4 py-2.5">Cập nhật</th>
                                    </tr>
                                  </thead>
                                  <tbody className="divide-y divide-slate-100">
                                    {lots.map((lot) => {
                                      const state = EXPIRY_PILL[getExpiryState(lot.expiryDate, today)]
                                      return (
                                        <tr key={lot.lotId ?? 'legacy'}>
                                          <td className="px-4 py-2.5 font-mono text-xs">{lot.lotCode ?? 'Không có lô (dữ liệu cũ)'}</td>
                                          <td className="px-4 py-2.5">{formatDateOnly(lot.expiryDate)}</td>
                                          <td className="px-4 py-2.5"><Pill tone={state.tone}>{state.label}</Pill></td>
                                          <td className="px-4 py-2.5 text-right tabular-nums">{formatQuantity(lot.quantityOnHand)}</td>
                                          <td className="px-4 py-2.5 text-slate-500">{formatDateTime(lot.updatedAt)}</td>
                                        </tr>
                                      )
                                    })}
                                  </tbody>
                                </table>
                              )}
                            </td>
                          </tr>
                        )}
                      </Fragment>
                    )
                  })}
                </tbody>
              </table>
            </div>
            <Pagination page={data.page} totalPages={data.totalPages} totalItems={data.totalItems} onPageChange={setPage} />
          </>
        )}
      </Panel>

      {history && (
        <MovementHistoryModal productId={history.productId} productName={history.productName} onClose={() => setHistory(null)} />
      )}
    </>
  )
}

export default InventoryPage
