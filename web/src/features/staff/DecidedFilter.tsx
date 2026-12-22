import type { ReactNode } from 'react'
import type { useListParams } from '../../shared/hooks'

// Work lists open on what still waits for the mentor; this adds what is already done.
export function DecidedFilter({
  list: { params, update },
  children,
}: {
  list: ReturnType<typeof useListParams>
  children: ReactNode
}) {
  return (
    <label className="check-label">
      <input
        type="checkbox"
        checked={params.get('all') === 'true'}
        onChange={(e) => update({ all: e.target.checked ? 'true' : null })}
      />
      {children}
    </label>
  )
}
