import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
import { rules } from '../../test/rules'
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
const review = {
  id: 's-1',
  moduleKey: 'forms',
  answer: 'Рішення студента',
  grade: null,
  feedback: '',
  rubric: [],
  submittedAt: '2026-12-01T10:00:00Z',
  courseId: 3,
  courseTitle: 'React',
  moduleTitle: 'Форми',
  studentName: 'Марія',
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

it('returns to the page that still has requests after the last one of its page is decided', async () => {
  let decided = false
  vi.spyOn(api, 'send').mockImplementation(async () => {
    decided = true
    return undefined as never
  })
  const { router } = open('?tab=enrollments&page=2', {
    '/staff/enrollments?page=1': { items: [{ ...request, studentName: 'Олег' }], total: 50 },
    '/staff/enrollments?page=2': () =>
      decided ? { items: [], total: 50 } : { items: [request], total: 51 },
  })
  await userEvent.click(await screen.findByRole('button', { name: 'Схвалити' }))
  expect(await screen.findByText('Олег')).toBeInTheDocument()
  expect(router.state.location.search).toBe('?tab=enrollments')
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

it('grades work by the rubric of the server', async () => {
  let rows = list(review)
  const send = vi.spyOn(api, 'send').mockImplementation(async () => {
    rows = list()
    return undefined as never
  })
  open('?tab=submissions', { '/staff/submissions': () => rows })
  const marks = [
    ['Коректність / 40', '35'],
    ['Обґрунтування / 25', '20'],
    ['Перевірки / 25', '15'],
    ['Зрозумілість / 10', '8'],
  ] as const
  expect(await screen.findByText(/React · Форми · /)).toBeInTheDocument()
  // An untouched criterion is empty, so the browser asks for it instead of saving a zero.
  for (const field of screen.getAllByRole('spinbutton')) expect(field).toBeInvalid()
  for (const [name, value] of marks)
    fireEvent.change(await screen.findByRole('spinbutton', { name }), { target: { value } })
  expect(screen.getByText('Разом: 78/100')).toBeInTheDocument()
  expect(screen.getByText(/Для зарахування — 60 балів/)).toBeInTheDocument()
  const feedback = 'Рішення працює, додайте перевірку помилок.'
  await userEvent.type(screen.getByRole('textbox', { name: /Відгук/ }), feedback)
  await userEvent.click(screen.getByRole('button', { name: 'Зберегти оцінку й відгук' }))
  expect(await screen.findByText('Черга перевірки порожня')).toBeInTheDocument()
  expect(send).toHaveBeenCalledExactlyOnceWith('/staff/submissions/s-1/grade', {
    correctness: 35,
    reasoning: 20,
    testing: 15,
    clarity: 8,
    feedback,
  })
})

it('shows checked work without a form', async () => {
  open('?tab=submissions&all=true', {
    '/staff/submissions': list({ ...review, grade: 78, feedback: 'Добра робота.' }),
  })
  expect(await screen.findByText('78/100')).toBeInTheDocument()
  expect(screen.getByText('Добра робота.')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Зберегти оцінку/ })).not.toBeInTheDocument()
})

it('offers no grading until the rubric is known, because a saved grade is final', async () => {
  const second = { ...review, id: 's-2', studentName: 'Олег' }
  let failing = true
  const { get } = open('?tab=submissions', {
    '/staff/submissions': list(review, second),
    '/courses/rules': () => {
      if (failing) throw new Error('Немає з’єднання')
      return rules
    },
  })
  expect(await screen.findByText('Немає з’єднання')).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: /Зберегти оцінку/ })).not.toBeInTheDocument()
  failing = false
  await userEvent.click(screen.getByRole('button', { name: 'Повторити' }))
  expect(await screen.findAllByRole('spinbutton', { name: 'Коректність / 40' })).toHaveLength(2)
  expect(get.mock.calls.filter(([path]) => path === '/courses/rules')).toHaveLength(2)
})
