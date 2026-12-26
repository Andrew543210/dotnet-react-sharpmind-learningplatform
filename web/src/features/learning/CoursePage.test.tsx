import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import type { CourseDetail, User } from '../../shared/contracts'
import { course, person, renderPage, status } from '../../test/page'
import { rules } from '../../test/rules'
import { CoursePage } from './CoursePage'

const detail: CourseDetail = {
  course,
  outcomes: ['Керувати станом'],
  prerequisites: 'JavaScript',
  modules: [
    { key: 'state', title: 'Стан', minutes: 45 },
    { key: 'forms', title: 'Форми', minutes: 45 },
  ],
  enrollment: null,
  status: null,
  rules,
}
const open = (answer: unknown, user: User | null) =>
  renderPage(<CoursePage />, {
    at: '/courses/3',
    route: '/courses/:id',
    user,
    answers: { '/courses/3': answer },
  })
const approved = { id: 1, status: 'Approved', decisionReason: '' } as const

it('asks a visitor to sign in and return to the course', async () => {
  open(detail, null)
  expect(await screen.findByRole('link', { name: 'Увійти й подати заявку' })).toHaveAttribute(
    'href',
    '/login?next=/courses/3',
  )
  expect(screen.getAllByText('Відкриється після схвалення заявки')).toHaveLength(2)
})

it('sends staff to the studio instead of an application', async () => {
  open(detail, person('Mentor'))
  expect(await screen.findByRole('link', { name: 'До майстерні' })).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Подати заявку' })).not.toBeInTheDocument()
})

it('applies for a course and then shows the request as waiting', async () => {
  let server = detail
  const send = vi.spyOn(api, 'send').mockImplementation(async () => {
    server = { ...detail, enrollment: { id: 1, status: 'Pending', decisionReason: '' } }
    return undefined as never
  })
  open(() => server, person('Student'))
  await userEvent.click(await screen.findByRole('button', { name: 'Подати заявку' }))
  expect(await screen.findByText(/Заявка на розгляді/)).toBeInTheDocument()
  expect(send).toHaveBeenCalledExactlyOnceWith('/courses/3/enroll')
})

it('shows the decision on a closed course without offering to apply', async () => {
  open(
    {
      ...detail,
      course: { ...course, isPublished: false, isArchived: true },
      enrollment: { id: 1, status: 'Rejected', decisionReason: 'Курс перенесено в архів.' },
    },
    person('Student'),
  )
  expect(await screen.findByText(/Курс перенесено в архів/)).toBeInTheDocument()
  expect(screen.getByText('Курс більше не приймає заявки.')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Подати заявку/ })).not.toBeInTheDocument()
})

it('explains a refusal and lets the student apply again', async () => {
  open(
    { ...detail, enrollment: { id: 1, status: 'Rejected', decisionReason: 'Спершу основи JS.' } },
    person('Student'),
  )
  expect(await screen.findByText(/Спершу основи JS\./)).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Подати заявку повторно' })).toBeEnabled()
})

it('continues with the first unfinished module and keeps the exam locked', async () => {
  open({ ...detail, enrollment: approved, status: status() }, person('Student'))
  expect(await screen.findByRole('link', { name: 'Продовжити навчання' })).toHaveAttribute(
    'href',
    '/learn/3/forms',
  )
  expect(screen.getByText('Модуль 1 завершено')).toBeInTheDocument()
  expect(screen.queryByText('Модуль 2 завершено')).not.toBeInTheDocument()
  expect(screen.getByText('Відкриється після завершення всіх модулів')).toBeInTheDocument()
})

it('leads to the exam when only the exam is left', async () => {
  open(
    { ...detail, enrollment: approved, status: status({ finalUnlocked: true }) },
    person('Student'),
  )
  expect(await screen.findByRole('link', { name: 'До фінального іспиту' })).toHaveAttribute(
    'href',
    '/quiz/3/final',
  )
})

it('issues the certificate and opens it', async () => {
  vi.spyOn(api, 'send').mockResolvedValue({ id: 'c-1' })
  const { router } = open(
    {
      ...detail,
      enrollment: approved,
      status: status({ canCertify: true, finalUnlocked: true, finalScore: 90 }),
    },
    person('Student'),
  )
  expect(await screen.findByRole('link', { name: 'Скласти' })).toHaveAttribute(
    'href',
    '/quiz/3/final',
  )
  await userEvent.click(screen.getByRole('button', { name: 'Отримати сертифікат' }))
  await waitFor(() => expect(router.state.location.pathname).toBe('/certificates/c-1'))
})

it('links an issued certificate instead of issuing another', async () => {
  open(
    { ...detail, enrollment: approved, status: status({ canCertify: true, certificateId: 'c-9' }) },
    person('Student'),
  )
  expect(await screen.findByRole('link', { name: 'Ваш сертифікат' })).toHaveAttribute(
    'href',
    '/certificates/c-9',
  )
  expect(screen.queryByRole('button', { name: 'Отримати сертифікат' })).not.toBeInTheDocument()
})
