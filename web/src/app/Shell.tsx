import { Suspense, useRef } from 'react'
import { Link, Outlet, ScrollRestoration, useLocation } from 'react-router-dom'
import { ArrowUpRight, LogOut, UserRound } from 'lucide-react'
import { useAuth } from '../features/auth/AuthContext'
import { api, statusOf } from '../shared/api'
import { hasUnsavedChanges, useAction, useUnsavedNavigation } from '../shared/hooks'
import { Loading, Notice } from '../shared/ui'
import { RefreshFailed } from './RefreshFailed'
import { SessionExpired } from './SessionExpired'
import { Sidebar } from './Sidebar'
import { usePageHeading } from './usePageHeading'

const sections = [
  [/^\/(my-learning|learn|quiz)\b/, 'Моє навчання'],
  [/^\/studio\b/, 'Майстерня'],
  [/^\/admin\b/, 'Адміністрування'],
  [/^\/(login|register|account)\b/, 'Обліковий запис'],
  [/^\/certificates\b/, 'Сертифікат'],
  [/^\/support\b/, 'Підтримка'],
  [/^\/about\b/, 'Про навчання'],
] as const
const sectionOf = (pathname: string) =>
  sections.find(([address]) => address.test(pathname))?.[1] ?? 'Каталог'

export function Shell() {
  useUnsavedNavigation()
  const { user, setUser } = useAuth()
  const { pathname } = useLocation()
  const main = useRef<HTMLElement>(null)
  usePageHeading(main)
  const action = useAction()
  const logout = () => {
    if (
      hasUnsavedChanges() &&
      !window.confirm('Є незбережені зміни. Вийти й видалити локальні чернетки?')
    )
      return
    action.run(async () => {
      // An already expired session is still a successful logout for the user.
      await api.send('/auth/logout').catch((error: unknown) => {
        if (statusOf(error) !== 401) throw error
      })
      sessionStorage.clear()
      setUser(null)
    })
  }
  return (
    <div className="app-shell">
      <a className="skip-link" href="#main">
        Перейти до вмісту
      </a>
      <Sidebar leaving={action.pending} onLogout={logout} />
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
            {user && (
              <div className="mobile-account">
                <Link to="/account" aria-label="Налаштування облікового запису">
                  <UserRound size={17} />
                </Link>
                <button aria-label="Вийти" disabled={action.pending} onClick={logout}>
                  <LogOut size={17} />
                </button>
              </div>
            )}
          </div>
        </header>
        <ScrollRestoration getKey={(place) => place.pathname} />
        <main id="main" ref={main} tabIndex={-1}>
          <Notice error={action.error} />
          <RefreshFailed />
          <SessionExpired />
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
