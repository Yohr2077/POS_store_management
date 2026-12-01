import type { PosProduct } from '../../types/sales'
import { lineTotal, parseQuantity, sumAmounts } from '../../utils/inventoryFormat'

/** Maximum distinct products per checkout (CheckoutRequest MaxLength). */
export const MAX_CART_LINES = 200

export interface CartLine {
  productId: string
  /** Product data as last returned by GET /pos/products. */
  product: PosProduct
  quantityText: string
}

export function cartLineQuantity(line: CartLine): number | null {
  return parseQuantity(line.quantityText)
}

/**
 * Checks a line against the latest sellable stock returned by the Backend. The Backend
 * re-checks everything at checkout; this only prevents obviously invalid carts.
 */
export function validateCartLine(line: CartLine, product: PosProduct = line.product): string | null {
  const quantity = cartLineQuantity(line)
  if (quantity === null) return 'Số lượng phải lớn hơn 0, tối đa 3 chữ số thập phân.'
  if (product.availableQuantity <= 0) return 'Sản phẩm đã hết hàng có thể bán.'
  if (quantity > product.availableQuantity) return `Chỉ còn ${product.availableQuantity} ${product.unitName} có thể bán.`
  return null
}

/** Display-only line total; the Backend computes the real amount. */
export function cartLineTotal(line: CartLine, product: PosProduct = line.product): number | null {
  const quantity = cartLineQuantity(line)
  return quantity === null ? null : lineTotal(quantity, product.sellingPrice)
}

export function cartTotal(lines: CartLine[], latest: (line: CartLine) => PosProduct): number {
  return sumAmounts(lines.map((line) => cartLineTotal(line, latest(line)) ?? 0))
}

/** Adds one unit, or returns null when that would exceed the sellable stock. */
export function addOne(quantityText: string, available: number): string | null {
  const current = parseQuantity(quantityText) ?? 0
  const next = Math.round((current + 1) * 1000) / 1000
  return next > available ? null : String(next)
}

/** Removes one unit, or returns null when the result would be 0 or less. */
export function removeOne(quantityText: string): string | null {
  const current = parseQuantity(quantityText)
  if (current === null) return null
  const next = Math.round((current - 1) * 1000) / 1000
  return next > 0 ? String(next) : null
}
