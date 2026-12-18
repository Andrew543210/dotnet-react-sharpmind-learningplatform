import { useState } from 'react'
import type { ReactNode } from 'react'

// A <details> that renders its content only once opened, so a long closed list costs only its summaries.
export function Fold({
  summary,
  className,
  children,
}: {
  summary: ReactNode
  className?: string
  children: ReactNode
}) {
  const [open, setOpen] = useState(false)
  return (
    <details className={className} open={open} onToggle={(e) => setOpen(e.currentTarget.open)}>
      <summary>{summary}</summary>
      {open && children}
    </details>
  )
}
