import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
import { StudioPage } from './StudioPage'

const open = (tab: string, answers: Record<string, unknown>) =>
  renderPage(<StudioPage />, { at: `/studio${tab}`, user: person('Mentor'), answers })
const list = (...items: unknown[]) => ({ items, total: items.length })
const request = {
  id: 7,
  courseId: 3,
  courseTitle: 'React',
  studentName: 'Марія',
  status: 'Pending',
  decisionReason: '',
  requestedAt: '2026-12-01T10:00:00Z',
}

it('opens the courses when the address names no known tab', async () => {
  open('?tab=constructor', { '/staff/courses': list() })
  expect(await screen.findByText('Майстерня починається з програми')).toBeInTheDocument()
})

it('shows each course with its state and numbers', async () => {
  const row = { id: 1, students: 2, pending: 1, certificates: 5, mentorName: 'Ірина', version: 1 }
  open('', {
    '/staff/courses': list(
      { ...row, title: 'Перший', isPublished: true, isArchived: false },
      { ...row, id: 2, title: 'Другий', isPublished: false, isArchived: false },
      { ...row, id: 3, title: 'Третій', isPublished: false, isArchived: true },
    ),
  })
  expect(await screen.findByText('Опубліковано')).toBeInTheDocument()
  expect(screen.getByText('Чернетка')).toBeInTheDocument()
  expect(screen.getByText('Архів')).toBeInTheDocument()
  expect(screen.getAllByText('студенти')).toHaveLength(3)
})

it('starts an empty studio with a hint', async () => {
  open('', { '/staff/courses': list() })
  expect(await screen.findByText('Майстерня починається з програми')).toBeInTheDocument()
})

it('refuses a request only with an explanation', async () => {
  let rows = list(request)
  const send = vi.spyOn(api, 'send').mockImplementation(async () => {
    rows = list()
    return undefined as never
  })
  const { router } = open('', { '/staff/courses': list(), '/staff/enrollments': () => rows })
  await userEvent.click(await screen.findByRole('button', { name: 'Заявки студентів' }))
  expect(router.state.location.search).toBe('?tab=enrollments')
  const refuse = await screen.findByRole('button', { name: 'Відхилити з поясненням' })
  expect(refuse).toBeDisabled()
  await userEvent.type(screen.getByRole('textbox'), 'Спершу основи JS')
  await userEvent.click(refuse)
  expect(await screen.findByText('Нових заявок немає')).toBeInTheDocument()
  expect(send).toHaveBeenCalledExactlyOnceWith('/staff/enrollments/7/decision', {
    status: 'Rejected',
    reason: 'Спершу основи JS',
  })
})

it('keeps the comment when approving fails and shows decided requests on demand', async () => {
  vi.spyOn(api, 'send').mockRejectedValue(new Error('Рішення вже прийнято.'))
  const { get } = open('?tab=enrollments', {
    '/staff/enrollments?page=1&all=false': list(request),
    '/staff/enrollments?page=1&all=true': list({
      ...request,
      status: 'Rejected',
      decisionReason: 'Немає основ.',
    }),
  })
  await userEvent.type(await screen.findByRole('textbox'), 'Вітаю')
  await userEvent.click(screen.getByRole('button', { name: 'Схвалити' }))
  await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Рішення вже прийнято.'))
  expect(screen.getByRole('textbox')).toHaveValue('Вітаю')
  await userEvent.click(screen.getByRole('checkbox'))
  expect(await screen.findByText('Немає основ.')).toBeInTheDocument()
  expect(get).toHaveBeenCalledWith('/staff/enrollments?page=1&all=true', expect.anything())
})
