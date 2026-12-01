import { useState } from 'react'
import { CategoryFormModal } from '../components/catalog/CategoryFormModal'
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
import { listCategories, setCategoryActive } from '../services/catalog/categoryService'
import type { Category } from '../types/catalog'

const PAGE_SIZE = 20

function CategoriesPage() {
  const { showSuccess, showError } = useToast()
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<Category | null | undefined>(undefined)
  const [pendingId, setPendingId] = useState<string | null>(null)
  const debouncedSearch = useDebouncedValue(search)
  const isActive = parseStatusFilter(status)

  const { data, isLoading, error, reload, replaceItem } = usePagedList(
    () => listCategories({ page, pageSize: PAGE_SIZE, search: debouncedSearch, isActive }),
    JSON.stringify([page, debouncedSearch, status]),
  )

  async function toggleStatus(category: Category) {
    setPendingId(category.categoryId)
    try {
      const updated = await setCategoryActive(category.categoryId, !category.isActive)
      showSuccess(updated.isActive ? 'Đã kích hoạt danh mục.' : 'Đã ngừng hoạt động danh mục.')
      if (isActive === undefined) {
        replaceItem((item) => item.categoryId === updated.categoryId, updated)
      } else {
        reload()
      }
    } catch (reason) {
      showError(toApiError(reason).message)
    } finally {
      setPendingId(null)
    }
  }

  return (
    <>
      <PageHeader
        title="Danh mục"
        description="Nhóm sản phẩm và quy định hạn sử dụng khi nhập hàng."
        actions={<Button onClick={() => setEditing(null)}>Thêm danh mục</Button>}
      />
      <Panel>
        <Toolbar>
          <SearchInput
            label="Tìm danh mục"
            placeholder="Tìm theo tên danh mục"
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
            title={search || status ? 'Không có danh mục phù hợp' : 'Chưa có danh mục nào'}
            description={search || status ? 'Thử thay đổi từ khóa hoặc bộ lọc.' : 'Thêm danh mục đầu tiên để phân loại sản phẩm.'}
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">Tên danh mục</th>
                    <th scope="col" className="px-5 py-3">Mô tả</th>
                    <th scope="col" className="px-5 py-3">Hạn sử dụng</th>
                    <th scope="col" className="px-5 py-3">Trạng thái</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((category) => (
                    <tr key={category.categoryId} className="transition-colors hover:bg-slate-50/70">
                      <td className="px-5 py-3.5 font-medium text-slate-900">{category.name}</td>
                      <td className="max-w-xs truncate px-5 py-3.5 text-slate-500">{category.description ?? '—'}</td>
                      <td className="px-5 py-3.5">
                        {category.requiresExpiryDate ? (
                          <span className="rounded-full bg-amber-50 px-2.5 py-1 text-xs font-medium text-amber-800 ring-1 ring-amber-200">
                            Bắt buộc
                          </span>
                        ) : (
                          <span className="text-xs text-slate-500">Không bắt buộc</span>
                        )}
                      </td>
                      <td className="px-5 py-3.5">
                        <StatusBadge active={category.isActive} />
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="flex justify-end gap-2">
                          <Button variant="secondary" size="sm" onClick={() => setEditing(category)} aria-label={`Sửa danh mục ${category.name}`}>
                            Sửa
                          </Button>
                          <Button
                            variant={category.isActive ? 'danger' : 'secondary'}
                            size="sm"
                            disabled={pendingId === category.categoryId}
                            onClick={() => toggleStatus(category)}
                            aria-label={`${category.isActive ? 'Ngừng' : 'Kích hoạt'} danh mục ${category.name}`}
                          >
                            {category.isActive ? 'Ngừng' : 'Kích hoạt'}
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
        <CategoryFormModal
          category={editing}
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

export default CategoriesPage
