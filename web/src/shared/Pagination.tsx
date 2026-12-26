import { useEffect } from 'react'

// Staff lists show 50 rows a page; the catalog shows 12 cards.
export function Pagination({
  page,
  total,
  onChange,
  size = 50,
}: {
  page: number
  total: number
  onChange: (page: number, options?: { replace: boolean }) => void
  size?: number
}) {
  const last = Math.ceil(total / size)
  // The rows of the last page may have been decided or removed; Back must not return to the empty page.
  useEffect(() => {
    if (last > 0 && page > last) onChange(last, { replace: true })
  }, [page, last, onChange])
  if (total <= size && page === 1) return null
  return (
    <nav className="pagination" aria-label="Сторінки списку">
      <button disabled={page === 1} onClick={() => onChange(page - 1)}>
        Попередня
      </button>
      <span>
        {page} · Усього {total}
      </span>
      <button disabled={page >= last} onClick={() => onChange(page + 1)}>
        Наступна
      </button>
    </nav>
  )
}
