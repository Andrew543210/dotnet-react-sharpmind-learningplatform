// Staff lists show 50 rows a page; the catalog shows 12 cards.
export function Pagination({
  page,
  total,
  onChange,
  size = 50,
}: {
  page: number
  total: number
  onChange: (page: number) => void
  size?: number
}) {
  if (total <= size && page === 1) return null
  return (
    <nav className="pagination" aria-label="Сторінки списку">
      <button disabled={page === 1} onClick={() => onChange(page - 1)}>
        Попередня
      </button>
      <span>
        {page} · Усього {total}
      </span>
      <button disabled={page * size >= total} onClick={() => onChange(page + 1)}>
        Наступна
      </button>
    </nav>
  )
}
