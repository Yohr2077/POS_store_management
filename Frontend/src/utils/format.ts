const currencyFormatter = new Intl.NumberFormat('vi-VN', {
  style: 'currency',
  currency: 'VND',
  minimumFractionDigits: 0,
  maximumFractionDigits: 2,
})

export function formatCurrency(value: number): string {
  return currencyFormatter.format(value)
}

/** Largest price the form accepts: 13 integer digits keep 2 decimals exact in a JS number. */
export const MAX_PRICE = 9_999_999_999_999.99

/**
 * Parses a price typed by staff ("25000", "12500.5" or "12500,5"). Thousands separators
 * are not accepted to avoid confusing "1.000" with one thousand or one.
 */
export function parsePrice(input: string): number | null {
  const normalized = input.trim().replace(',', '.')
  if (!/^\d{1,13}(\.\d{1,2})?$/.test(normalized)) {
    return null
  }
  const value = Number(normalized)
  return Number.isFinite(value) && value >= 0 && value <= MAX_PRICE ? value : null
}
