import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import type { ModulePage } from '../../shared/contracts'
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
const open = (answer: unknown, tab = '') =>
  renderPage(<LessonPage />, {
    at: `/learn/3/forms${tab}`,
    route: '/learn/:id/:key',
    user: person('Student'),
    answers: { '/learning/3/modules/forms': answer },
  })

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
