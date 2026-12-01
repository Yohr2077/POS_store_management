import type { Category, Product, Supplier } from '../types/catalog'
import type { Purchase, Receiving } from '../types/purchasing'
import { storeToday } from '../utils/inventoryFormat'

/** yyyy-MM-dd shifted by whole days from the store's today. */
export function storeDate(offsetDays: number): string {
  const [year, month, day] = storeToday().split('-').map(Number)
  const date = new Date(Date.UTC(year, month - 1, day + offsetDays))
  return date.toISOString().slice(0, 10)
}

export const supplier: Supplier = {
  supplierId: '0e0e0e0e-0000-4000-8000-000000000001',
  name: 'Công ty Sữa Việt',
  contactName: null,
  phoneNumber: null,
  email: null,
  address: null,
  isActive: true,
}

export const dairy: Category = {
  categoryId: '0c0c0c0c-0000-4000-8000-000000000001',
  name: 'Sữa',
  description: null,
  requiresExpiryDate: true,
  isActive: true,
}

export const snacks: Category = {
  categoryId: '0c0c0c0c-0000-4000-8000-000000000002',
  name: 'Bánh kẹo',
  description: null,
  requiresExpiryDate: false,
  isActive: true,
}

export const milk: Product = {
  productId: '0a0a0a0a-0000-4000-8000-000000000001',
  sku: 'MILK-001',
  barcode: null,
  name: 'Sữa tươi',
  description: null,
  categoryId: dairy.categoryId,
  categoryName: dairy.name,
  sellingPrice: 32000,
  unitName: 'hộp',
  isActive: true,
}

export const candy: Product = {
  productId: '0a0a0a0a-0000-4000-8000-000000000002',
  sku: 'CANDY-001',
  barcode: null,
  name: 'Kẹo dừa',
  description: null,
  categoryId: snacks.categoryId,
  categoryName: snacks.name,
  sellingPrice: 15000,
  unitName: 'gói',
  isActive: true,
}

export const draftPurchase: Purchase = {
  purchaseId: '0b0b0b0b-1234-4000-8000-000000000001',
  supplierId: supplier.supplierId,
  supplierName: supplier.name,
  status: 'DRAFT',
  lines: [
    {
      purchaseLineId: '0d0d0d0d-0000-4000-8000-000000000001',
      productId: milk.productId,
      productName: milk.name,
      sku: milk.sku,
      orderedQuantity: 10,
      unitCost: 25000,
      lineTotal: 250000,
    },
    {
      purchaseLineId: '0d0d0d0d-0000-4000-8000-000000000002',
      productId: candy.productId,
      productName: candy.name,
      sku: candy.sku,
      orderedQuantity: 5,
      unitCost: 10000,
      lineTotal: 50000,
    },
  ],
  totalAmount: 300000,
  receivingId: null,
  createdAt: '2026-12-01T03:00:00Z',
  createdBy: '0f0f0f0f-0000-4000-8000-000000000001',
}

export function receivingFor(purchase: Purchase, overrides: Partial<Receiving> = {}): Receiving {
  return {
    receivingId: '0e0e0e0e-9999-4000-8000-000000000001',
    purchaseId: purchase.purchaseId,
    supplierName: purchase.supplierName,
    status: 'DRAFT',
    lines: [
      {
        receivingLineId: '01010101-0000-4000-8000-000000000001',
        purchaseLineId: purchase.lines[0].purchaseLineId,
        productId: purchase.lines[0].productId,
        productName: purchase.lines[0].productName,
        sku: purchase.lines[0].sku,
        orderedQuantity: purchase.lines[0].orderedQuantity,
        actualReceivedQuantity: 10,
        lotCode: 'L-01',
        expiryDate: storeDate(30),
      },
    ],
    createdAt: '2026-12-01T04:00:00Z',
    createdBy: purchase.createdBy,
    confirmedAt: null,
    confirmedBy: null,
    ...overrides,
  }
}
