import { Link, NavLink } from 'react-router-dom'
import {
  ArrowUpRight,
  BookOpen,
  CircleHelp,
  GraduationCap,
  LayoutDashboard,
  LogOut,
  Settings,
  ShieldCheck,
  UserRound,
} from 'lucide-react'
import { useAuth } from '../features/auth/AuthContext'
import { roles } from '../shared/labels'

export function Sidebar({ leaving, onLogout }: { leaving: boolean; onLogout: () => void }) {
  const { user } = useAuth()
  const isStaff = user !== null && user.role !== 'Student'
  return (
    <aside className="sidebar">
      <Link to="/" className="brand" aria-label="SharpMind — каталог">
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
        {!isStaff && (
          <NavLink to="/my-learning">
            <GraduationCap size={19} />
            Моє навчання
          </NavLink>
        )}
        {isStaff && (
          <NavLink to="/studio">
            <LayoutDashboard size={19} />
            Майстерня ментора
          </NavLink>
        )}
        {user?.role === 'Admin' && (
          <NavLink to="/admin">
            <ShieldCheck size={19} />
            Користувачі
          </NavLink>
        )}
        <NavLink to="/support">
          <CircleHelp size={19} />
          Підтримка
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
      <div className="sidebar-account">
        {user ? (
          <>
            <Link to="/account" className="account-link">
              <span className="avatar">{user.fullName.slice(0, 1)}</span>
              <span>
                <strong>{user.fullName}</strong>
                <small>{roles[user.role]}</small>
              </span>
              <Settings size={16} />
            </Link>
            <button className="logout" disabled={leaving} onClick={onLogout}>
              <LogOut size={16} />
              Вийти
            </button>
          </>
        ) : (
          <Link to="/login" className="account-link">
            <UserRound size={20} />
            <span>Увійти в кабінет</span>
            <ArrowUpRight size={17} />
          </Link>
        )}
      </div>
    </aside>
  )
}
