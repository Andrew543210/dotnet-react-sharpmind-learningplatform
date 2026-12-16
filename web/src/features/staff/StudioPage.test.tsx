import { screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { person, renderPage } from '../../test/page'
import { StudioPage } from './StudioPage'

const open = (tab: string, answers: Record<string, unknown>) =>
  renderPage(<StudioPage />, { at: `/studio${tab}`, user: person('Mentor'), answers })
const list = (...items: unknown[]) => ({ items, total: items.length })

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
