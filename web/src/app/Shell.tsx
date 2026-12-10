import { useRef } from 'react'
import { Link, Outlet, ScrollRestoration } from 'react-router-dom'
import { useAuth } from '../features/auth/AuthContext'
import { Sidebar } from './Sidebar'
import { usePageHeading } from './usePageHeading'

export function Shell() {
  const { user } = useAuth()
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
          <span>Навчальна платформа</span>
        </header>
        <ScrollRestoration getKey={(place) => place.pathname} />
        <main id="main" ref={main} tabIndex={-1}>
          {/* A different account gets fresh pages, so nothing of the previous person stays on screen. */}
          <Outlet key={user?.id ?? 'guest'} />
        </main>
        <footer>
          <Link to="/">SharpMind</Link>
          <span>Малі кроки. Відчутний результат.</span>
        </footer>
      </div>
    </div>
  )
}
