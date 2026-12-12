import { Suspense, useRef } from 'react'
import { Link, Outlet, ScrollRestoration, useLocation } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { useAuth } from '../features/auth/AuthContext'
import { useUnsavedNavigation } from '../shared/hooks'
import { Loading } from '../shared/ui'
import { Sidebar } from './Sidebar'
import { usePageHeading } from './usePageHeading'

const sections = [
  [/^\/(login|register)\b/, 'Обліковий запис'],
  [/^\/about\b/, 'Про навчання'],
] as const
const sectionOf = (pathname: string) =>
  sections.find(([address]) => address.test(pathname))?.[1] ?? 'Каталог'

export function Shell() {
  useUnsavedNavigation()
  const { user } = useAuth()
  const { pathname } = useLocation()
  const main = useRef<HTMLElement>(null)
  usePageHeading(main)
  return (
    <div className="app-shell">
      <a className="skip-link" href="#main">
        Перейти до вмісту
      </a>
      <Sidebar />
      <div className="workspace">
        <header className="topbar">
          <span>
            Навчальна платформа <span className="topbar-divider">/</span>{' '}
            <strong>{sectionOf(pathname)}</strong>
          </span>
          <div className="topbar-actions">
            {!user && (
              <Link to="/register" className="button small">
                Створити акаунт <ArrowUpRight size={15} />
              </Link>
            )}
          </div>
        </header>
        <ScrollRestoration getKey={(place) => place.pathname} />
        <main id="main" ref={main} tabIndex={-1}>
          <Suspense fallback={<Loading />}>
            {/* A different account gets fresh pages, so nothing of the previous person stays on screen. */}
            <Outlet key={user?.id ?? 'guest'} />
          </Suspense>
        </main>
        <footer>
          <Link to="/">SharpMind</Link>
          <span>Малі кроки. Відчутний результат.</span>
          <Link to="/about">Про навчання та приватність</Link>
        </footer>
      </div>
    </div>
  )
}
