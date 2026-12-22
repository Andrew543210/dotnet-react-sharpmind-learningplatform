import {
  CatalogPage,
  AuthPage,
  AccountPage,
  CoursePage,
  DashboardPage,
  LessonPage,
  QuizPage,
  CertificatePage,
  RankingPage,
  SupportPage,
  StudioPage,
  CourseEditorPage,
  AdminPage,
  AboutPage,
} from './pages'
import { createBrowserRouter, Link, Outlet } from 'react-router-dom'
import type { RouteObject } from 'react-router-dom'
import type { Role } from '../shared/contracts'
import { AuthProvider } from '../features/auth/AuthProvider'
import { Shell } from './Shell'
import { Empty } from '../shared/ui'
import { Protected } from '../features/auth/Protected'

const signedIn = (roles: Role[] | undefined, children: RouteObject[]): RouteObject => ({
  element: (
    <Protected roles={roles}>
      <Outlet />
    </Protected>
  ),
  children,
})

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
        <p>
          Оновіть сторінку або поверніться до каталогу. Незавершена чернетка практики залишиться в
          цій вкладці.
        </p>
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
      { path: '/courses/:id', element: <CoursePage /> },
      { path: '/certificates/:id', element: <CertificatePage /> },
      signedIn(undefined, [
        { path: '/support', element: <SupportPage /> },
        { path: '/account', element: <AccountPage /> },
      ]),
      signedIn(
        ['Student'],
        [
          { path: '/my-learning', element: <DashboardPage /> },
          { path: '/learn/:id/:key', element: <LessonPage /> },
          { path: '/quiz/:id/:key', element: <QuizPage /> },
          { path: '/courses/:id/ranking', element: <RankingPage /> },
        ],
      ),
      signedIn(
        ['Mentor', 'Admin'],
        [
          { path: '/studio', element: <StudioPage /> },
          { path: '/studio/courses/:id', element: <CourseEditorPage /> },
        ],
      ),
      signedIn(['Admin'], [{ path: '/admin', element: <AdminPage /> }]),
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
