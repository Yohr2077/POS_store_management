export interface InventoryLotBalance {
  /** null only for legacy rows without a lot. */
  lotId: string | null
  lotCode: string | null
  /** yyyy-MM-dd */
  expiryDate: string | null
  supplierId: string | null
  quantityOnHand: number
  updatedAt: string
}

export interface InventoryItem {
  productId: string
  sku: string
  productName: string
  quantityOnHand: number
  updatedAt: string | null
  lots: InventoryLotBalance[]
}

export type StockMovementType = 'RECEIPT' | 'SALE'

export interface StockMovement {
  stockMovementId: string
  productId: string
  sku: string
  productName: string
  receivingId: string | null
  /** Always positive; movementType gives the direction. */
  quantityChange: number
  createdBy: string
  createdAt: string
  lotId: string | null
  lotCode: string | null
  expiryDate: string | null
  movementType: StockMovementType
  salesOrderId: string | null
}

export interface InventoryQuery {
  page?: number
  pageSize?: number
  /** Matches SKU or product name. */
  search?: string
}

export interface MovementQuery {
  page?: number
  pageSize?: number
  productId?: string
  receivingId?: string
}
