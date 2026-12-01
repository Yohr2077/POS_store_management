/** Purchase statuses (Backend PurchaseStatuses). */
export type PurchaseStatus = 'DRAFT' | 'RECEIVED' | 'CANCELLED'

/** Receiving statuses (Backend ReceivingStatuses). */
export type ReceivingStatus = 'DRAFT' | 'CONFIRMED' | 'CANCELLED'

export interface PurchaseListItem {
  purchaseId: string
  supplierId: string
  supplierName: string
  status: PurchaseStatus
  totalAmount: number
  createdAt: string
}

export interface PurchaseLine {
  purchaseLineId: string
  productId: string
  productName: string
  sku: string
  orderedQuantity: number
  unitCost: number
  lineTotal: number
}

export interface Purchase {
  purchaseId: string
  supplierId: string
  supplierName: string
  status: PurchaseStatus
  lines: PurchaseLine[]
  totalAmount: number
  /** Most recent receiving of any status, or null. */
  receivingId: string | null
  createdAt: string
  createdBy: string
}

export interface PurchaseLineInput {
  productId: string
  orderedQuantity: number
  unitCost: number
}

export interface PurchaseInput {
  supplierId: string
  lines: PurchaseLineInput[]
}

export interface PurchaseQuery {
  page?: number
  pageSize?: number
  /** Matches the supplier name only. */
  search?: string
  status?: PurchaseStatus
}

export interface ReceivingLine {
  receivingLineId: string
  purchaseLineId: string
  productId: string
  productName: string
  sku: string
  orderedQuantity: number
  actualReceivedQuantity: number
  lotCode: string | null
  /** yyyy-MM-dd */
  expiryDate: string | null
}

export interface Receiving {
  receivingId: string
  purchaseId: string
  supplierName: string
  status: ReceivingStatus
  /** Only allocations with a positive quantity are stored. */
  lines: ReceivingLine[]
  createdAt: string
  createdBy: string
  confirmedAt: string | null
  confirmedBy: string | null
}

export interface ReceivingLineInput {
  purchaseLineId: string
  actualReceivedQuantity: number
  lotCode: string
  expiryDate: string | null
}
