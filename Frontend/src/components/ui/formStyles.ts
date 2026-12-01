/** Shared styling for text inputs, selects and textareas. */
export function inputClass(hasError: boolean): string {
  return `w-full rounded-xl border bg-white px-3.5 py-2.5 text-sm text-slate-900 outline-none transition placeholder:text-slate-400 focus:ring-4 disabled:bg-slate-50 disabled:text-slate-500 ${
    hasError
      ? 'border-rose-400 focus:border-rose-500 focus:ring-rose-100'
      : 'border-slate-300 focus:border-emerald-600 focus:ring-emerald-100'
  }`
}

/** aria attributes linking an input to its error or hint text. */
export function describedBy(id: string, error?: string, hint?: string) {
  return {
    'aria-invalid': Boolean(error),
    'aria-describedby': error ? `${id}-error` : hint ? `${id}-hint` : undefined,
  }
}

export const STATUS_FILTER_OPTIONS = [
  { value: '', label: 'Tất cả trạng thái' },
  { value: 'true', label: 'Đang hoạt động' },
  { value: 'false', label: 'Ngừng hoạt động' },
]

export function parseStatusFilter(value: string): boolean | undefined {
  return value === '' ? undefined : value === 'true'
}

/** Trims a value and turns an empty optional field into null, as the API expects. */
export function optionalText(value: string): string | null {
  const trimmed = value.trim()
  return trimmed ? trimmed : null
}
