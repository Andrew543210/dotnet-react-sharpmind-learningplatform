import { fireEvent, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import type { EditableCourse } from '../../shared/contracts'
import { editable, person, renderPage } from '../../test/page'
import { CourseEditorPage } from './CourseEditorPage'

const course: EditableCourse = editable
const open = (answer: unknown, at = '/studio/courses/5') =>
  renderPage(<CourseEditorPage />, {
    at,
    route: '/studio/courses/:id',
    user: person('Mentor'),
    answers: { '/staff/courses/5': answer },
  })
const set = (name: string | RegExp, value: string) =>
  fireEvent.change(screen.getByLabelText(name), { target: { value } })
const save = () => userEvent.click(screen.getByRole('button', { name: 'Зберегти курс' }))

it('creates a draft and opens it for editing', async () => {
  const send = vi.spyOn(api, 'send').mockResolvedValue({ id: 5 })
  const { router } = open(course, '/studio/courses/new')
  expect(screen.getByRole('heading', { level: 1, name: 'Почнімо з ідеї' })).toBeInTheDocument()
  set('Назва', '  Новий курс ')
  set('Коротка адреса курсу', 'new-course')
  set('Напрям', 'DevOps')
  set('Рівень', 'Advanced')
  set('Опис', 'Опис нового курсу, достатньо довгий для перевірки.')
  await save()
  await waitFor(() => expect(router.state.location.pathname).toBe('/studio/courses/5'))
  expect(await screen.findByText(/Чернетку курсу створено/)).toBeInTheDocument()

  const [path, sent] = send.mock.calls[0] as [string, EditableCourse]
  expect(path).toBe('/staff/courses')
  expect(sent).toMatchObject({
    title: 'Новий курс',
    slug: 'new-course',
    topic: 'DevOps',
    level: 'Advanced',
  })
})
