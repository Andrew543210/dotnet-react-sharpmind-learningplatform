import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'

export function Sidebar() {
  return (
    <aside className="sidebar" aria-label="Бічна панель">
      <Link to="/" className="brand">
        <img className="brand-icon" src="/brand-mark.svg" alt="" width="38" height="38" />
        <span>
          SharpMind<span className="brand-sub">навчання з практикою</span>
        </span>
      </Link>
      <div className="sidebar-note">
        <span className="little-rule" />
        <strong>
          Знати. Спробувати.
          <br />
          Зрозуміти.
        </strong>
        <p>
          Теорія набуває сенсу,
          <br />
          коли стає вашим рішенням.
        </p>
        <Link to="/about">
          Як це працює <ArrowUpRight size={15} />
        </Link>
      </div>
    </aside>
  )
}
