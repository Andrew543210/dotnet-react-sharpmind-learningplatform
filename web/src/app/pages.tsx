import { lazy } from 'react'
import type { ComponentType } from 'react'

// Pages are named exports, while lazy() expects a default one.
const page = <Name extends string, Props>(
  load: () => Promise<Record<Name, ComponentType<Props>>>,
  name: Name,
) => lazy(async () => ({ default: (await load())[name] }))

export const CatalogPage = page(() => import('../features/catalog/CatalogPage'), 'CatalogPage')
export const AuthPage = page(() => import('../features/auth/AuthPage'), 'AuthPage')
export const AccountPage = page(() => import('../features/auth/AccountPage'), 'AccountPage')
export const CoursePage = page(() => import('../features/learning/CoursePage'), 'CoursePage')
export const DashboardPage = page(
  () => import('../features/learning/DashboardPage'),
  'DashboardPage',
)
export const LessonPage = page(() => import('../features/learning/LessonPage'), 'LessonPage')
export const QuizPage = page(() => import('../features/learning/QuizPage'), 'QuizPage')
export const CertificatePage = page(
  () => import('../features/learning/CertificatePage'),
  'CertificatePage',
)
export const RankingPage = page(() => import('../features/learning/RankingPage'), 'RankingPage')
export const SupportPage = page(() => import('../features/support/SupportPage'), 'SupportPage')
export const StudioPage = page(() => import('../features/staff/StudioPage'), 'StudioPage')
export const CourseEditorPage = page(
  () => import('../features/staff/CourseEditorPage'),
  'CourseEditorPage',
)
export const AdminPage = page(() => import('../features/staff/AdminPage'), 'AdminPage')
export const AboutPage = page(() => import('./AboutPage'), 'AboutPage')
