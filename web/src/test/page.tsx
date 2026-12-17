import { render } from '@testing-library/react'
import type { ReactNode } from 'react'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { vi } from 'vitest'
import { api } from '../shared/api'
import type { Course, EditableCourse, LearningStatus, Role, User } from '../shared/contracts'
import { Account } from './Account'
import { rules } from './rules'

export const person = (role: Role): User => ({
  id: `${role}-1`,
  fullName: 'Марія Шевченко',
  email: 'maria@example.test',
  role,
})

export const course: Course = {
  id: 3,
  slug: 'react',
  title: 'React',
  description: 'Опис курсу',
  topic: 'WebDevelopment',
  level: 'Beginner',
  mentorName: 'Ірина Мельник',
  moduleCount: 2,
  minutes: 90,
  isPublished: true,
  isArchived: false,
  version: 1,
}

// The same course as its mentor edits it.
export const editable: EditableCourse = {
  id: 5,
  slug: 'react-forms',
  title: 'React і форми',
  description: 'Курс про стан компонентів і форми з перевіркою.',
  topic: 'WebDevelopment',
  level: 'Beginner',
  isPublished: false,
  isArchived: false,
  version: 3,
  content: { outcomes: ['Стан'], prerequisites: 'JavaScript', modules: [], finalQuestions: [] },
  contentLocked: false,
  mentorId: 'm1',
}

export const status = (changes: Partial<LearningStatus> = {}): LearningStatus => ({
  modules: [
    { key: 'state', read: true, quizScore: 90, practiceGrade: 80 },
    { key: 'forms', read: false, quizScore: 0, practiceGrade: 0 },
  ],
  finalScore: 0,
  finalUnlocked: false,
  canCertify: false,
  progress: 42,
  certificateId: null,
  attempts: [],
  submissions: [],
  ...changes,
})

type Answers = Record<string, unknown>

// Renders one page the way the router does. An answer is found by the start of its address; a function is called on
// every read, so a test can change what the server returns after an action.
export function renderPage(
  element: ReactNode,
  {
    at,
    route = '*',
    user = null,
    answers = {},
  }: {
    at: string
    route?: string
    user?: User | null
    answers?: Answers
  },
) {
  const known: Answers = { '/courses/rules': rules, ...answers }
  const get = vi.spyOn(api, 'get').mockImplementation(async (path: string) => {
    const key = Object.keys(known)
      .filter((start) => path.startsWith(start))
      .sort((a, b) => b.length - a.length)[0]
    if (key === undefined) throw new Error(`No answer for ${path}`)
    const answer = known[key]
    return (typeof answer === 'function' ? answer() : answer) as never
  })
  const setUser = vi.fn()
  const router = createMemoryRouter(
    [
      { path: route, element },
      { path: '*', element: <h1>Інша сторінка</h1> },
    ],
    { initialEntries: [at] },
  )
  render(
    <Account user={user} setUser={setUser}>
      <RouterProvider router={router} />
    </Account>,
  )
  return { get, router, setUser }
}
