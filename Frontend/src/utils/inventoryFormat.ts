export const STORE_TIME_ZONE = 'Asia/Ho_Chi_Minh'

const storeDateFormatter = new Intl.DateTimeFormat('en-CA', {
  timeZone: STORE_TIME_ZONE,
  year: 'numeric',
  month: '2-digit',
  day: '2-digit',
})

const dateTimeFormatter = new Intl.DateTimeFormat('vi-VN', {
  timeZone: STORE_TIME_ZONE,
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
})

const quantityFormatter = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 3 })

/** Today's date (yyyy-MM-dd) in the store time zone, the same rule the Backend uses. */
export function storeToday(now: Date = new Date()): string {
  return storeDateFormatter.format(now)
}

/** yyyy-MM-dd -> dd/MM/yyyy without any time-zone conversion. */
export function formatDateOnly(value: string | null): string {
  if (!value) return '—'
  const [year, month, day] = value.split('-')
  return year && month && day ? `${day}/${month}/${year}` : value
}

/** dd/MM/yyyy HH:mm in the store time zone. */
export function formatDateTime(value: string | null): string {
  if (!value) return '—'
  const date = new Date(value)
  if (Number.isNaN(date.getTime())) return '—'
  const parts = Object.fromEntries(dateTimeFormatter.formatToParts(date).map((part) => [part.type, part.value]))
  return `${parts.day}/${parts.month}/${parts.year} ${parts.hour}:${parts.minute}`
}

export function formatQuantity(value: number): string {
  return quantityFormatter.format(value)
}

export type ExpiryState = 'valid' | 'expired' | 'none'

/** A lot expiring today is still sellable, matching the Backend FEFO rule. */
export function getExpiryState(expiryDate: string | null, today: string = storeToday()): ExpiryState {
  if (!expiryDate) return 'none'
  return expiryDate < today ? 'expired' : 'valid'
}

/** Short, readable reference for a GUID (the API has no purchase number). */
export function shortCode(prefix: string, id: string): string {
  return `${prefix}-${id.replace(/-/g, '').slice(0, 8).toUpperCase()}`
}

export const MAX_QUANTITY = 999_999_999_999.999

/** Parses a quantity with at most 3 decimals ("1,5" allowed). Returns null when invalid. */
export function parseQuantity(input: string, { allowZero = false } = {}): number | null {
  const normalized = input.trim().replace(',', '.')
  if (!/^\d{1,12}(\.\d{1,3})?$/.test(normalized)) return null
  const value = Number(normalized)
  if (!Number.isFinite(value) || value > MAX_QUANTITY) return null
  return value > 0 || (allowZero && value === 0) ? value : null
}

/**
 * Display-only line total: quantity x unit cost rounded to 2 decimals, midpoint away from
 * zero, using integer arithmetic. The Backend recalculates and stores the real values.
 */
export function lineTotal(quantity: number, unitCost: number): number {
  const quantityMilli = Math.round(quantity * 1000)
  const costCents = Math.round(unitCost * 100)
  // quantityMilli * costCents is in units of 1e-5; round to 1e-2.
  const scaled = quantityMilli * costCents
  return Math.round(scaled / 1000 + Number.EPSILON) / 100
}

/** Sums 2-decimal amounts without floating-point drift. */
export function sumAmounts(values: number[]): number {
  return values.reduce((total, value) => total + Math.round(value * 100), 0) / 100
}

/** Sums 3-decimal quantities without floating-point drift. */
export function sumQuantities(values: number[]): number {
  return values.reduce((total, value) => total + Math.round(value * 1000), 0) / 1000
}
