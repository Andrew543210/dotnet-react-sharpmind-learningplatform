import { CatalogPage, AuthPage, AboutPage } from './pages'
import { createBrowserRouter, Link } from 'react-router-dom'
import { AuthProvider } from '../features/auth/AuthProvider'
import { Shell } from './Shell'
import { Empty } from '../shared/ui'

export const router = createBrowserRouter([
  {
    element: (
      <AuthProvider>
        <Shell />
      </AuthProvider>
    ),
    errorElement: (
      <div className="page">
        <h1>Не вдалося відкрити сторінку</h1>
        <p>Оновіть сторінку або поверніться до каталогу.</p>
        <a className="button" href="/">
          До каталогу
        </a>
      </div>
    ),
    children: [
      { path: '/', element: <CatalogPage /> },
      { path: '/about', element: <AboutPage /> },
      // Separate keys give each form its own state, so an error or typed text does not follow the person to the other one.
      { path: '/login', element: <AuthPage key="login" /> },
      { path: '/register', element: <AuthPage key="register" register /> },
      {
        path: '*',
        element: (
          <Empty page title="Сторінку не знайдено">
            <Link to="/" className="button">
              До каталогу
            </Link>
          </Empty>
        ),
      },
    ],
  },
])
