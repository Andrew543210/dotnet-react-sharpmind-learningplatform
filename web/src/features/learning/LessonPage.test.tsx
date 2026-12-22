import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import type { ModulePage, Submission } from '../../shared/contracts'
import { person, renderPage, status } from '../../test/page'
import { rules } from '../../test/rules'
import { LessonPage } from './LessonPage'

const page = (changes: Partial<ModulePage> = {}): ModulePage => ({
  key: 'forms',
  title: 'Форми',
  lesson: '# Матеріал уроку',
  practice: 'Умова практики',
  course: { id: 3, title: 'React' },
  modules: [
    { key: 'forms', title: 'Форми', minutes: 45 },
    { key: 'state', title: 'Стан', minutes: 45 },
  ],
  rules,
  status: status(),
  media: [],
  ...changes,
})
const work = (grade: number | null, feedback = ''): Submission => ({
  id: 's-1',
  moduleKey: 'forms',
  answer: 'Попереднє рішення',
  grade,
  feedback,
  rubric: [10, 10, 10, 5],
  submittedAt: '2026-12-01T10:00:00Z',
})
const open = (answer: unknown, tab = '') =>
  renderPage(<LessonPage />, {
    at: `/learn/3/forms${tab}`,
    route: '/learn/:id/:key',
    user: person('Student'),
    answers: { '/learning/3/modules/forms': answer },
  })
const answerField = () => screen.findByRole('textbox', { name: 'Код, пояснення та перевірки' })

it('marks the lesson as read once', async () => {
  let server = page()
  const send = vi.spyOn(api, 'send').mockImplementation(async () => {
    server = page({
      status: status({ modules: [{ key: 'forms', read: true, quizScore: 0, practiceGrade: 0 }] }),
    })
    return undefined as never
  })
  open(() => server)
  await userEvent.click(await screen.findByRole('button', { name: 'Позначити прочитаним' }))
  expect(await screen.findByRole('button', { name: 'Прочитано' })).toBeDisabled()
  expect(send).toHaveBeenCalledExactlyOnceWith('/learning/3/modules/forms/complete')
  expect(screen.getByRole('link', { name: /НАСТУПНИЙ МОДУЛЬ/ })).toHaveAttribute(
    'href',
    '/learn/3/state',
  )
})

it('sends the work with one request id and clears the draft only after success', async () => {
  const send = vi.spyOn(api, 'send').mockRejectedValueOnce(new Error('Немає зв’язку'))
  open(page(), '?tab=practice')
  const text = 'Рішення з поясненням і перевірками. '.repeat(3)
  fireEvent.change(await answerField(), { target: { value: text } })
  await userEvent.click(screen.getByRole('button', { name: 'Надіслати ментору' }))
  await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Немає зв’язку'))
  expect(await answerField()).toHaveValue(text)
  send.mockResolvedValue(undefined)
  await userEvent.click(screen.getByRole('button', { name: 'Надіслати ментору' }))
  await waitFor(async () => expect(await answerField()).toHaveValue(''))
  // The retry carries the same id, so work that did reach the server is not stored twice.
  const [first, second] = send.mock.calls.map(([, body]) => body as { requestId: string })
  expect(second).toEqual(first)
})

it('waits for the mentor while the work is unchecked', async () => {
  open(page({ status: status({ submissions: [work(null)] }) }), '?tab=practice')
  expect(await screen.findByText(/Робота в черзі перевірки/)).toBeInTheDocument()
  expect(screen.queryByRole('button', { name: 'Надіслати ментору' })).not.toBeInTheDocument()
})

it('shows the feedback and accepts a new version below the pass mark', async () => {
  open(page({ status: status({ submissions: [work(35, 'Додайте перевірки.')] }) }), '?tab=practice')
  expect(await screen.findByText('Додайте перевірки.')).toBeInTheDocument()
  expect(screen.getByText(/35\/100 — Потребує доопрацювання/)).toBeInTheDocument()
  expect(screen.getByText('Критерії: 10 / 10 / 10 / 5 балів')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Надіслати ментору' })).toBeEnabled()
})

it('closes the form after the practice is passed', async () => {
  open(page({ status: status({ submissions: [work(60, 'Добре.')] }) }))
  await userEvent.click(await screen.findByRole('button', { name: 'Практична робота' }))
  expect(screen.getByText(/60\/100 — Зараховано/)).toBeInTheDocument()
  expect(screen.getByText(/Практику зараховано/)).toBeInTheDocument()
})
