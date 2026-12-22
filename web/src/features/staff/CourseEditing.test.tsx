import { fireEvent, screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import type { EditableCourse } from '../../shared/contracts'
import { editable, person, renderPage } from '../../test/page'
import { CourseEditorPage } from './CourseEditorPage'

const lesson = (key: string, title: string) => ({
  key,
  title,
  minutes: 60,
  lesson: `Урок ${title}`,
  practice: `Практика ${title}`,
  questions: [],
})
const course: EditableCourse = {
  ...editable,
  content: { ...editable.content, modules: [lesson('a', 'Стан'), lesson('b', 'Форми')] },
}
const open = (answer: unknown, at = '/studio/courses/5') =>
  renderPage(<CourseEditorPage />, {
    at,
    route: '/studio/courses/:id',
    user: person('Mentor'),
    answers: { '/staff/courses/5': answer, '/media/course/5': [] },
  })
const set = (name: string | RegExp, value: string) =>
  fireEvent.change(screen.getByLabelText(name), { target: { value } })
const save = () => userEvent.click(screen.getByRole('button', { name: 'Зберегти курс' }))

it('creates a draft with a module and its test and opens it for editing', async () => {
  const send = vi.spyOn(api, 'send').mockResolvedValue({ id: 5 })
  const { router } = open(course, '/studio/courses/new')
  expect(screen.getByRole('heading', { level: 1, name: 'Почнімо з ідеї' })).toBeInTheDocument()
  set('Назва', '  Новий курс ')
  set('Коротка адреса курсу', 'new-course')
  set('Напрям', 'DevOps')
  set('Рівень', 'Advanced')
  set('Опис', 'Опис нового курсу, достатньо довгий для перевірки.')
  set('Що студент уже має знати', 'Основи')
  set('Результати навчання (кожен з нового рядка)', 'Перший\n\n Другий ')
  // The rules say how many questions a test has, so the button appears once they arrive.
  await userEvent.click(await screen.findByRole('button', { name: 'Підготувати 10 питань' }))
  await userEvent.click(screen.getByRole('button', { name: 'Додати модуль' }))
  await userEvent.click(screen.getByText('1. Новий модуль'))
  set('Назва модуля', 'Вступ')
  set('Час із практикою, хвилини', '45')
  set(/Матеріал уроку/, '# Урок')
  set(/Практична робота: вимоги/, 'Завдання')
  const module = within(screen.getByText('1. Вступ').closest('details')!)
  await userEvent.click(module.getByText('Питання 1: додайте формулювання'))
  set('Питання', 'Що таке стан?')
  set('Варіант 2', 'Дані компонента')
  set('Правильний варіант', '1')
  set('Пояснення правильної відповіді', 'Стан належить компоненту.')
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
    content: { outcomes: ['Перший', 'Другий'], prerequisites: 'Основи' },
  })
  expect(sent.content.finalQuestions).toHaveLength(10)
  expect(sent.content.modules).toHaveLength(1)
  expect(sent.content.modules[0]).toMatchObject({
    title: 'Вступ',
    minutes: 45,
    lesson: '# Урок',
    practice: 'Завдання',
  })
  expect(sent.content.modules[0]!.questions[0]).toMatchObject({
    text: 'Що таке стан?',
    options: ['', 'Дані компонента', '', ''],
    correct: 1,
    explanation: 'Стан належить компоненту.',
  })
})

it('reorders modules and removes one only after a confirmation', async () => {
  const send = vi.spyOn(api, 'send').mockResolvedValue(undefined)
  const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValue(true)
  open(course)
  await userEvent.click(await screen.findByText('1. Стан'))
  expect(screen.getByRole('button', { name: 'Перемістити модуль вище' })).toBeDisabled()
  await userEvent.click(screen.getByRole('button', { name: 'Перемістити модуль нижче' }))
  expect(screen.getByText('1. Форми')).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Перемістити модуль нижче' })).toBeDisabled()
  await userEvent.click(screen.getByRole('button', { name: 'Перемістити модуль вище' }))
  expect(screen.getByText('1. Стан')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Видалити' }))
  expect(screen.getByText('2. Форми')).toBeInTheDocument()
  await userEvent.click(screen.getByRole('button', { name: 'Видалити' }))
  expect(screen.queryByText('1. Стан')).not.toBeInTheDocument()
  expect(confirm).toHaveBeenCalledTimes(2)
  await save()
  await waitFor(() => expect(send).toHaveBeenCalledOnce())
  const sent = send.mock.calls[0]![1] as EditableCourse
  expect(sent.content.modules.map((m) => m.key)).toEqual(['b'])
})

it('publishes, archives after a confirmation and restores a course', async () => {
  let server = course
  const send = vi.spyOn(api, 'send').mockImplementation(async (path: string) => {
    const on = path.endsWith('=true')
    server = path.includes('/publish')
      ? { ...server, isPublished: on, version: server.version + 1 }
      : { ...server, isArchived: on, isPublished: false, version: server.version + 1 }
    return undefined as never
  })
  vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValue(true)
  open(() => server)
  await userEvent.click(await screen.findByRole('button', { name: 'Опублікувати' }))
  expect(await screen.findByText('Курс опубліковано.')).toBeInTheDocument()
  const archive = await screen.findByRole('button', { name: 'Архівувати' })
  await waitFor(() => expect(screen.getByText('Опубліковано')).toBeInTheDocument())
  await userEvent.click(archive)
  expect(send).toHaveBeenCalledOnce()
  await userEvent.click(archive)
  expect(await screen.findByText('Курс перенесено в архів.')).toBeInTheDocument()
  await userEvent.click(await screen.findByRole('button', { name: 'Відновити з архіву' }))
  expect(await screen.findByText(/Курс відновлено як прихований/)).toBeInTheDocument()
  expect(send.mock.calls.map(([path]) => path)).toEqual([
    '/staff/courses/5/publish?version=3&published=true',
    '/staff/courses/5/archive?version=4&archived=true',
    '/staff/courses/5/archive?version=5&archived=false',
  ])
})

it('protects a programme that has students but previews it', async () => {
  open({ ...course, contentLocked: true })
  expect(await screen.findByText(/За програмою вже навчаються/)).toBeInTheDocument()
  expect(screen.getByRole('button', { name: 'Додати модуль' })).toBeDisabled()
  expect(screen.getByLabelText('Назва')).toBeEnabled()
  await userEvent.click(screen.getByRole('button', { name: 'Переглянути матеріали' }))
  await userEvent.click(screen.getByText('Форми'))
  expect(screen.getByText('Урок Форми')).toBeInTheDocument()
})

it('prepares the test of a module that has no questions yet', async () => {
  open(course)
  await userEvent.click(await screen.findByText('1. Стан'))
  const module = within(screen.getByText('1. Стан').closest('details')!)
  await userEvent.click(await module.findByRole('button', { name: 'Підготувати 10 питань' }))
  expect(module.getAllByText(/^Питання \d+: додайте формулювання$/)).toHaveLength(10)
})
