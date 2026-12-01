import type { PurchaseStatus, ReceivingStatus } from '../types/purchasing'

export const PURCHASE_STATUS_LABELS: Record<PurchaseStatus, string> = {
  DRAFT: 'Nháp',
  RECEIVED: 'Đã nhận hàng',
  CANCELLED: 'Đã hủy',
}

export const RECEIVING_STATUS_LABELS: Record<ReceivingStatus, string> = {
  DRAFT: 'Nháp',
  CONFIRMED: 'Đã xác nhận',
  CANCELLED: 'Đã hủy',
}

export type StatusTone = 'draft' | 'success' | 'muted'

export function purchaseStatusTone(status: PurchaseStatus): StatusTone {
  return status === 'RECEIVED' ? 'success' : status === 'DRAFT' ? 'draft' : 'muted'
}

export function receivingStatusTone(status: ReceivingStatus): StatusTone {
  return status === 'CONFIRMED' ? 'success' : status === 'DRAFT' ? 'draft' : 'muted'
}
