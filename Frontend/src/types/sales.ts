/** Payment methods accepted by POST /sales/checkout. */
export type PaymentMethod = 'CASH' | 'QR'

/** GET /pos/products item (PosProductResponse). */
export interface PosProduct {
  productId: string
  sku: string
  barcode: string | null
  name: string
  categoryName: string
  unitName: string
  sellingPrice: number
  /** Sellable stock today: excludes expired lots and lots that violate the expiry rule. */
  availableQuantity: number
}

export interface PosProductQuery {
  page?: number
  pageSize?: number
  /** Contains-match on name or SKU. */
  search?: string
  /** Exact barcode match. */
  barcode?: string
}

/** The whole checkout payload: no prices, totals or employee are sent. */
export interface CheckoutInput {
  lines: Array<{ productId: string; quantity: number }>
  paymentMethod: PaymentMethod
}

export interface SalesOrderLineLot {
  lotId: string
  lotCode: string | null
  /** yyyy-MM-dd */
  expiryDate: string | null
  quantity: number
}

export interface SalesOrderLine {
  salesOrderLineId: string
  productId: string
  sku: string
  productName: string
  unitName: string
  quantity: number
  unitPrice: number
  lineTotal: number
  lots: SalesOrderLineLot[]
}

export interface SalesPayment {
  paymentId: string
  paymentMethod: string
  amount: number
  paidAt: string
  confirmedByEmployeeId: string
}

/** SalesOrderResponse (checkout result and GET /sales/{id}). */
export interface SalesOrder {
  salesOrderId: string
  orderCode: string
  employeeId: string
  employeeName: string | null
  createdAt: string
  subtotal: number
  totalAmount: number
  status: string
  lines: SalesOrderLine[]
  payment: SalesPayment | null
}

/** SalesOrderListItemResponse (GET /sales). */
export interface SalesOrderListItem {
  salesOrderId: string
  orderCode: string
  employeeId: string
  employeeName: string | null
  createdAt: string
  totalAmount: number
  status: string
  paymentMethod: string | null
}

export interface SalesOrderQuery {
  page?: number
  pageSize?: number
}
