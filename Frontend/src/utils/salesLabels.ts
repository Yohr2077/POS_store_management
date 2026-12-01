const PAYMENT_LABELS: Record<string, string> = {
  CASH: 'Tiền mặt',
  QR: 'Chuyển khoản QR',
}

const ORDER_STATUS_LABELS: Record<string, string> = {
  COMPLETED: 'Hoàn tất',
}

/** Unknown values from the API are shown as-is rather than guessed. */
export function paymentMethodLabel(method: string | null): string {
  if (!method) return '—'
  return PAYMENT_LABELS[method] ?? method
}

export function orderStatusLabel(status: string): string {
  return ORDER_STATUS_LABELS[status] ?? status
}
