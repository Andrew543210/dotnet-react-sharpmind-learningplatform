import { Link, Outlet, ScrollRestoration } from 'react-router-dom'
import { Sidebar } from './Sidebar'

export function Shell() {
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
        <main id="main">
          <Outlet />
        </main>
        <footer>
          <Link to="/">SharpMind</Link>
          <span>Малі кроки. Відчутний результат.</span>
        </footer>
      </div>
    </div>
  )
}
