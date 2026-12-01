import { useEffect, useState } from 'react'
import { ProductFormModal } from '../components/catalog/ProductFormModal'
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
import { listCategories } from '../services/catalog/categoryService'
import { listProducts, setProductActive } from '../services/catalog/productService'
import type { Category, Product } from '../types/catalog'
import { formatCurrency } from '../utils/format'

const PAGE_SIZE = 20
/** The category API allows at most 100 items per page. */
const CATEGORY_PAGE_SIZE = 100

function ProductsPage() {
  const { showSuccess, showError } = useToast()
  const [search, setSearch] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [status, setStatus] = useState('')
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<Product | null | undefined>(undefined)
  const [pendingId, setPendingId] = useState<string | null>(null)
  // null: not available (e.g. the account lacks ManageProducts); undefined: loading.
  const [categories, setCategories] = useState<Category[] | null | undefined>(undefined)
  const debouncedSearch = useDebouncedValue(search)
  const isActive = parseStatusFilter(status)

  const { data, isLoading, error, reload, replaceItem } = usePagedList(
    () =>
      listProducts({
        page,
        pageSize: PAGE_SIZE,
        search: debouncedSearch,
        isActive,
        categoryId: categoryId || undefined,
      }),
    JSON.stringify([page, debouncedSearch, status, categoryId]),
  )

  useEffect(() => {
    let isCurrent = true
    listCategories({ page: 1, pageSize: CATEGORY_PAGE_SIZE })
      .then((result) => {
        if (isCurrent) setCategories(result.items)
      })
      .catch(() => {
        if (isCurrent) setCategories(null)
      })
    return () => {
      isCurrent = false
    }
  }, [])

  async function toggleStatus(product: Product) {
    setPendingId(product.productId)
    try {
      const updated = await setProductActive(product.productId, !product.isActive)
      showSuccess(updated.isActive ? 'Đã kích hoạt sản phẩm.' : 'Đã ngừng kinh doanh sản phẩm.')
      if (isActive === undefined) {
        replaceItem((item) => item.productId === updated.productId, updated)
      } else {
        reload()
      }
    } catch (reason) {
      showError(toApiError(reason).message)
    } finally {
      setPendingId(null)
    }
  }

  const hasFilters = Boolean(search || status || categoryId)

  return (
    <>
      <PageHeader
        title="Sản phẩm"
        description="Danh sách sản phẩm, giá bán và trạng thái kinh doanh."
        actions={<Button onClick={() => setEditing(null)}>Thêm sản phẩm</Button>}
      />
      <Panel>
        <Toolbar>
          <SearchInput
            label="Tìm sản phẩm"
            placeholder="Tìm theo tên hoặc SKU"
            value={search}
            onChange={(value) => {
              setSearch(value)
              setPage(1)
            }}
          />
          {categories && (
            <FilterSelect
              label="Lọc theo danh mục"
              value={categoryId}
              options={[
                { value: '', label: 'Tất cả danh mục' },
                ...categories.map((category) => ({ value: category.categoryId, label: category.name })),
              ]}
              onChange={(value) => {
                setCategoryId(value)
                setPage(1)
              }}
            />
          )}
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
            title={hasFilters ? 'Không có sản phẩm phù hợp' : 'Chưa có sản phẩm nào'}
            description={hasFilters ? 'Thử thay đổi từ khóa hoặc bộ lọc.' : 'Thêm sản phẩm đầu tiên để bắt đầu bán hàng.'}
          />
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="min-w-full text-left text-sm">
                <thead className="bg-slate-50 text-xs font-semibold uppercase tracking-wide text-slate-500">
                  <tr>
                    <th scope="col" className="px-5 py-3">SKU</th>
                    <th scope="col" className="px-5 py-3">Tên sản phẩm</th>
                    <th scope="col" className="px-5 py-3">Danh mục</th>
                    <th scope="col" className="px-5 py-3">Đơn vị</th>
                    <th scope="col" className="px-5 py-3 text-right">Giá bán</th>
                    <th scope="col" className="px-5 py-3">Trạng thái</th>
                    <th scope="col" className="px-5 py-3 text-right">Thao tác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {data.items.map((product) => (
                    <tr key={product.productId} className="transition-colors hover:bg-slate-50/70">
                      <td className="whitespace-nowrap px-5 py-3.5 font-mono text-xs text-slate-700">{product.sku}</td>
                      <td className="px-5 py-3.5">
                        <p className="font-medium text-slate-900">{product.name}</p>
                        {product.barcode && <p className="mt-0.5 text-xs text-slate-500">Mã vạch: {product.barcode}</p>}
                      </td>
                      <td className="px-5 py-3.5 text-slate-600">{product.categoryName}</td>
                      <td className="px-5 py-3.5 text-slate-600">{product.unitName ?? '—'}</td>
                      <td className="whitespace-nowrap px-5 py-3.5 text-right font-medium tabular-nums text-slate-900">
                        {formatCurrency(product.sellingPrice)}
                      </td>
                      <td className="px-5 py-3.5">
                        <StatusBadge active={product.isActive} activeLabel="Đang kinh doanh" inactiveLabel="Ngừng kinh doanh" />
                      </td>
                      <td className="px-5 py-3.5">
                        <div className="flex justify-end gap-2">
                          <Button variant="secondary" size="sm" onClick={() => setEditing(product)} aria-label={`Sửa sản phẩm ${product.name}`}>
                            Sửa
                          </Button>
                          <Button
                            variant={product.isActive ? 'danger' : 'secondary'}
                            size="sm"
                            disabled={pendingId === product.productId}
                            onClick={() => toggleStatus(product)}
                            aria-label={`${product.isActive ? 'Ngừng' : 'Kích hoạt'} sản phẩm ${product.name}`}
                          >
                            {product.isActive ? 'Ngừng' : 'Kích hoạt'}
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
        <ProductFormModal
          product={editing}
          categories={categories}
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

export default ProductsPage
