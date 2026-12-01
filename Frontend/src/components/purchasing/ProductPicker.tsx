import { useEffect, useState } from 'react'
import { Button } from '../ui/Button'
import { useDebouncedValue } from '../../hooks/useDebouncedValue'
import { toApiError } from '../../services/apiErrors'
import { listProducts } from '../../services/catalog/productService'
import type { Product } from '../../types/catalog'
import { formatCurrency } from '../../utils/format'

interface ProductPickerProps {
  selectedProductIds: ReadonlySet<string>
  onAdd: (product: Product) => void
  disabled?: boolean
}

const RESULT_LIMIT = 8

/** Searches active products (name or SKU) and adds them to a purchase. */
export function ProductPicker({ selectedProductIds, onAdd, disabled = false }: ProductPickerProps) {
  const [search, setSearch] = useState('')
  const debouncedSearch = useDebouncedValue(search.trim())
  const [result, setResult] = useState<{ term: string; items: Product[]; error: string | null }>({
    term: '',
    items: [],
    error: null,
  })

  useEffect(() => {
    if (!debouncedSearch) return
    let isCurrent = true
    listProducts({ page: 1, pageSize: RESULT_LIMIT, search: debouncedSearch, isActive: true }).then(
      (page) => {
        if (isCurrent) setResult({ term: debouncedSearch, items: page.items, error: null })
      },
      (reason: unknown) => {
        if (isCurrent) setResult({ term: debouncedSearch, items: [], error: toApiError(reason).message })
      },
    )
    return () => {
      isCurrent = false
    }
  }, [debouncedSearch])

  const showResults = Boolean(debouncedSearch)
  const isSearching = showResults && result.term !== debouncedSearch

  return (
    <div className="rounded-xl border border-dashed border-slate-300 bg-slate-50/60 p-4">
      <label htmlFor="purchase-product-search" className="mb-1.5 block text-sm font-medium text-slate-700">
        Thêm sản phẩm
      </label>
      <input
        id="purchase-product-search"
        type="search"
        value={search}
        maxLength={100}
        disabled={disabled}
        onChange={(event) => setSearch(event.target.value)}
        placeholder="Nhập tên hoặc SKU sản phẩm đang kinh doanh"
        className="h-10 w-full rounded-xl border border-slate-300 bg-white px-3.5 text-sm outline-none transition placeholder:text-slate-400 focus:border-emerald-600 focus:ring-4 focus:ring-emerald-100"
      />
      {showResults && (
        <div className="mt-3">
          {isSearching ? (
            <p role="status" className="text-sm text-slate-500">Đang tìm...</p>
          ) : result.error ? (
            <p role="alert" className="text-sm text-rose-700">{result.error}</p>
          ) : result.items.length === 0 ? (
            <p className="text-sm text-slate-500">Không tìm thấy sản phẩm đang kinh doanh phù hợp.</p>
          ) : (
            <ul aria-label="Kết quả tìm sản phẩm" className="divide-y divide-slate-100 overflow-hidden rounded-xl bg-white ring-1 ring-slate-200">
              {result.items.map((product) => {
                const isAdded = selectedProductIds.has(product.productId)
                return (
                  <li key={product.productId} className="flex items-center justify-between gap-3 px-3.5 py-2.5">
                    <div className="min-w-0">
                      <p className="truncate text-sm font-medium text-slate-900">{product.name}</p>
                      <p className="text-xs text-slate-500">
                        <span className="font-mono">{product.sku}</span> · {product.unitName ?? '—'} · Giá bán {formatCurrency(product.sellingPrice)}
                      </p>
                    </div>
                    <Button
                      size="sm"
                      variant={isAdded ? 'secondary' : 'primary'}
                      disabled={isAdded || disabled}
                      onClick={() => onAdd(product)}
                      aria-label={isAdded ? `${product.name} đã có trong phiếu` : `Thêm ${product.name}`}
                    >
                      {isAdded ? 'Đã thêm' : 'Thêm'}
                    </Button>
                  </li>
                )
              })}
            </ul>
          )}
        </div>
      )}
    </div>
  )
}
