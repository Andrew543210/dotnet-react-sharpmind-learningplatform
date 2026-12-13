import type { ReactNode } from 'react'
import { Link, useLocation } from 'react-router-dom'
import { AlertCircle, BookOpen, RotateCw } from 'lucide-react'
import type { Query } from './hooks'

export function Loading() {
  return (
    <div className="state" role="status">
      <span className="spinner" />
      Завантажуємо дані…
    </div>
  )
}
const refusals: Record<number, string> = {
  401: 'Потрібно увійти',
  403: 'Немає доступу',
  404: 'Сторінку не знайдено або доступ закрито',
}
export function ErrorState({
  error,
  retry,
  status = 0,
  page = false,
}: {
  error: string
  page?: boolean
  retry?: () => void
  status?: number
}) {
  const location = useLocation()
  const Heading = page ? 'h1' : 'h2'
  // A refusal is not fixed by retrying, so it gets a destination instead of a retry button.
  const refusal = refusals[status]
  return (
    <div className="state" role="alert">
      <AlertCircle size={28} />
      <Heading>{refusal ?? 'Не вдалося відкрити дані'}</Heading>
      <p>{error}</p>
      <div className="actions">
        {retry && !refusal && (
          <button className="button secondary" onClick={retry}>
            <RotateCw size={16} />
            Повторити
          </button>
        )}
        {status === 401 && (
          <Link
            to={`/login?next=${encodeURIComponent(location.pathname + location.search)}`}
            className="button"
          >
            Увійти
          </Link>
        )}
        {refusal && status !== 401 && (
          <Link to="/" className="text-link">
            До каталогу
          </Link>
        )}
      </div>
    </div>
  )
}
// A part of a page that waits for its own data while the rest of the page is already there.
export function Loaded<T>({
  query,
  children,
}: {
  query: Query<T>
  children: (data: T) => ReactNode
}) {
  if (query.loading) return <Loading />
  if (query.data === null)
    return <ErrorState error={query.error} status={query.status} retry={query.refresh} />
  return <>{children(query.data)}</>
}
// "page" marks a state that stands in for the whole page, so its title is the page heading that names the tab and
// takes the focus.
export function Empty({
  title,
  children,
  page = false,
}: {
  title: string
  children?: ReactNode
  page?: boolean
}) {
  const Heading = page ? 'h1' : 'h2'
  return (
    <div className="state empty">
      <BookOpen size={30} />
      <Heading>{title}</Heading>
      {children}
    </div>
  )
}
// The live regions exist before any message, because screen readers announce only changes inside a region they
// already know; while empty they take no room in the layout.
export function Notice({ error, success }: { error?: string; success?: string }) {
  return (
    <>
      <div className="live" role="alert">
        {error && <p className="notice error">{error}</p>}
      </div>
      <div className="live" role="status">
        {success && <p className="notice success">{success}</p>}
      </div>
    </>
  )
}
export function Progress({ value }: { value: number }) {
  return (
    <div className="progress-wrap">
      <progress value={value} max={100} aria-label={`Прогрес ${value}%`} />
      <span>{value}%</span>
    </div>
  )
}
