import { Link, NavLink } from 'react-router-dom'
import { ArrowUpRight, BookOpen } from 'lucide-react'

export function Sidebar() {
  return (
    <aside className="sidebar" aria-label="Бічна панель">
      <Link to="/" className="brand">
        <img className="brand-icon" src="/brand-mark.svg" alt="" width="38" height="38" />
        <span>
          SharpMind<span className="brand-sub">навчання з практикою</span>
        </span>
      </Link>
      <p className="nav-caption">ВАШ ПРОСТІР</p>
      <nav aria-label="Основна навігація">
        <NavLink to="/" end>
          <BookOpen size={19} />
          Каталог курсів
        </NavLink>
      </nav>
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
