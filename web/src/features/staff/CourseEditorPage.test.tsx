import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import type { EditableCourse } from '../../shared/contracts'
import { editable as course, person, renderPage } from '../../test/page'
import { CourseEditorPage } from './CourseEditorPage'

const mentors = [
  { id: 'm1', fullName: 'Олександр Коваль' },
  { id: 'm2', fullName: 'Ірина Мельник' },
]

function renderEditor(server: () => EditableCourse) {
  const { get } = renderPage(<CourseEditorPage />, {
    at: '/studio/courses/5',
    route: '/studio/courses/:id',
    user: person('Admin'),
    answers: {
      '/admin/mentors': mentors,
      '/media/course/5': [],
      '/staff/courses/5': () => structuredClone(server()),
    },
  })
  // Each finished action reloads the course; the count tells a test that the new version has arrived.
  return () => get.mock.calls.filter(([path]) => path === '/staff/courses/5').length
}

it('keeps unsaved edits when assigning a mentor gives the course a new version', async () => {
  const user = userEvent.setup()
  let server = course
  const loads = renderEditor(() => server)
  const title = await screen.findByRole('textbox', { name: 'Назва' })
  await user.clear(title)
  await user.type(title, 'React, стан і форми')
  const send = vi.spyOn(api, 'send').mockImplementation(async (path: string) => {
    if (path.endsWith('/mentor')) server = { ...course, mentorId: 'm2', version: 4 }
    return { version: 5 } as never
  })
  await user.selectOptions(
    await screen.findByRole('combobox', { name: 'Відповідальний ментор' }),
    'm2',
  )
  await user.click(screen.getByRole('button', { name: 'Призначити' }))
  await waitFor(() => expect(loads()).toBe(2))
  expect(screen.getByRole('textbox', { name: 'Назва' })).toHaveValue('React, стан і форми')
  expect(screen.getByText('Є незбережені зміни')).toBeInTheDocument()
  await user.click(screen.getByRole('button', { name: 'Зберегти курс' }))
  await waitFor(() =>
    expect(send).toHaveBeenCalledWith(
      '/staff/courses/5',
      expect.objectContaining({ title: 'React, стан і форми', version: 4, mentorId: 'm2' }),
      'PUT',
    ),
  )
})

it('saves again although the page could not be reloaded after the first time', async () => {
  const user = userEvent.setup()
  let reachable = true
  const loads = renderEditor(() => {
    if (!reachable) throw new Error('Немає з’єднання')
    return course
  })
  const title = await screen.findByRole('textbox', { name: 'Назва' })
  const send = vi.spyOn(api, 'send').mockResolvedValue({ version: 4 })
  reachable = false
  await user.type(title, '!')
  await user.click(screen.getByRole('button', { name: 'Зберегти курс' }))
  await waitFor(() => expect(loads()).toBe(2))
  await user.type(title, '!')
  await user.click(screen.getByRole('button', { name: 'Зберегти курс' }))
  await waitFor(() => expect(send).toHaveBeenCalledTimes(2))
  expect(send).toHaveBeenLastCalledWith(
    '/staff/courses/5',
    expect.objectContaining({ version: 4 }),
    'PUT',
  )
})

it('keeps the old version when someone else changed the content, so saving reports the conflict', async () => {
  const user = userEvent.setup()
  let server = course
  const loads = renderEditor(() => server)
  await user.type(await screen.findByRole('textbox', { name: 'Назва' }), '!')
  const send = vi.spyOn(api, 'send').mockImplementation(async (path: string) => {
    if (path.endsWith('/mentor'))
      server = { ...course, title: 'Змінено іншим автором', mentorId: 'm2', version: 5 }
    return { version: 6 } as never
  })
  await user.click(await screen.findByRole('button', { name: 'Призначити' }))
  await waitFor(() => expect(loads()).toBe(2))
  await user.click(screen.getByRole('button', { name: 'Зберегти курс' }))
  await waitFor(() =>
    expect(send).toHaveBeenCalledWith(
      '/staff/courses/5',
      expect.objectContaining({ version: 3 }),
      'PUT',
    ),
  )
})
