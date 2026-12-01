import type { ReactNode } from 'react'

export type PillTone = 'draft' | 'success' | 'muted' | 'warning' | 'danger' | 'info'

const TONES: Record<PillTone, string> = {
  draft: 'bg-sky-50 text-sky-800 ring-sky-200',
  success: 'bg-emerald-50 text-emerald-800 ring-emerald-200',
  muted: 'bg-slate-100 text-slate-600 ring-slate-200',
  warning: 'bg-amber-50 text-amber-800 ring-amber-200',
  danger: 'bg-rose-50 text-rose-700 ring-rose-200',
  info: 'bg-indigo-50 text-indigo-700 ring-indigo-200',
}

/** Small coloured label for statuses such as DRAFT/CONFIRMED or expiry states. */
export function Pill({ tone, children }: { tone: PillTone; children: ReactNode }) {
  return (
    <span className={`inline-flex items-center whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-medium ring-1 ${TONES[tone]}`}>
      {children}
    </span>
  )
}
