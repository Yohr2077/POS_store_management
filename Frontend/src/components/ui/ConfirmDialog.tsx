import { useRef, useState, type ReactNode } from 'react'
import { Button } from './Button'
import { Modal } from './Modal'

interface ConfirmDialogProps {
  title: string
  children: ReactNode
  confirmLabel: string
  pendingLabel?: string
  tone?: 'primary' | 'danger'
  /** Runs once per click; further clicks are ignored until it settles. */
  onConfirm: () => Promise<void>
  onClose: () => void
}

/** Confirmation dialog that guards against double submission. */
export function ConfirmDialog({
  title,
  children,
  confirmLabel,
  pendingLabel = 'Đang xử lý...',
  tone = 'primary',
  onConfirm,
  onClose,
}: ConfirmDialogProps) {
  const [isPending, setIsPending] = useState(false)
  const inFlight = useRef(false)

  async function handleConfirm() {
    if (inFlight.current) return
    inFlight.current = true
    setIsPending(true)
    try {
      await onConfirm()
    } finally {
      inFlight.current = false
      setIsPending(false)
    }
  }

  return (
    <Modal
      title={title}
      onClose={onClose}
      busy={isPending}
      footer={
        <>
          <Button variant="secondary" onClick={onClose} disabled={isPending}>
            Quay lại
          </Button>
          <Button variant={tone === 'danger' ? 'danger' : 'primary'} onClick={handleConfirm} disabled={isPending}>
            {isPending ? pendingLabel : confirmLabel}
          </Button>
        </>
      }
    >
      <div className="space-y-3 text-sm text-slate-600">{children}</div>
    </Modal>
  )
}
