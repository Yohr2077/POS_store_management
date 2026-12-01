import type { PosProduct, SalesOrder } from '../types/sales'

export const posMilk: PosProduct = {
  productId: '0a0a0a0a-0000-4000-8000-0000000000a1',
  sku: 'MILK-001',
  barcode: '8930000000017',
  name: 'Sữa tươi',
  categoryName: 'Sữa',
  unitName: 'hộp',
  sellingPrice: 32000,
  availableQuantity: 5,
}

export const posRice: PosProduct = {
  productId: '0a0a0a0a-0000-4000-8000-0000000000a2',
  sku: 'RICE-005',
  barcode: null,
  name: 'Gạo ST25',
  categoryName: 'Gạo',
  unitName: 'kg',
  sellingPrice: 28500,
  availableQuantity: 2,
}

export const posSoldOut: PosProduct = {
  productId: '0a0a0a0a-0000-4000-8000-0000000000a3',
  sku: 'EGG-010',
  barcode: null,
  name: 'Trứng gà',
  categoryName: 'Trứng',
  unitName: 'vỉ',
  sellingPrice: 35000,
  availableQuantity: 0,
}

export const completedOrder: SalesOrder = {
  salesOrderId: '0c0c0c0c-0000-4000-8000-0000000000c1',
  orderCode: 'BM-7f3a9c12d84e4b1a9c2d6e8f12345678',
  employeeId: '0e0e0e0e-0000-4000-8000-0000000000e1',
  employeeName: 'Nguyễn Thu Ngân',
  createdAt: '2026-12-01T03:15:00Z',
  subtotal: 92500,
  totalAmount: 92500,
  status: 'COMPLETED',
  lines: [
    {
      salesOrderLineId: '01010101-0000-4000-8000-0000000000l1',
      productId: posMilk.productId,
      sku: posMilk.sku,
      productName: posMilk.name,
      unitName: posMilk.unitName,
      quantity: 2,
      unitPrice: 32000,
      lineTotal: 64000,
      lots: [
        { lotId: 'lot-1', lotCode: 'L-01', expiryDate: '2026-12-20', quantity: 1 },
        { lotId: 'lot-2', lotCode: 'L-02', expiryDate: '2027-01-15', quantity: 1 },
      ],
    },
    {
      salesOrderLineId: '01010101-0000-4000-8000-0000000000l2',
      productId: posRice.productId,
      sku: posRice.sku,
      productName: posRice.name,
      unitName: posRice.unitName,
      quantity: 1,
      unitPrice: 28500,
      lineTotal: 28500,
      lots: [{ lotId: 'lot-3', lotCode: 'R-01', expiryDate: null, quantity: 1 }],
    },
  ],
  payment: {
    paymentId: '0f0f0f0f-0000-4000-8000-0000000000f1',
    paymentMethod: 'QR',
    amount: 92500,
    paidAt: '2026-12-01T03:15:00Z',
    confirmedByEmployeeId: '0e0e0e0e-0000-4000-8000-0000000000e1',
  },
}
