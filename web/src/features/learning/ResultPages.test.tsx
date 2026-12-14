import { screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { course, person, renderPage } from '../../test/page'
import { DashboardPage } from './DashboardPage'

const dashboard = (rows: unknown) =>
  renderPage(<DashboardPage />, {
    at: '/my-learning',
    user: person('Student'),
    answers: { '/courses/mine': rows },
  })

it('invites a new student to the catalog', async () => {
  dashboard([])
  expect(await screen.findByRole('link', { name: 'Перейти до каталогу' })).toHaveAttribute(
    'href',
    '/',
  )
})

it('counts active, finished and waiting courses apart', async () => {
  const row = (id: number, enrollmentStatus: string, status: unknown, decisionReason = '') => ({
    course: { ...course, id, title: `Курс ${id}` },
    enrollmentStatus,
    decisionReason,
    status,
  })
  dashboard([
    row(1, 'Approved', { progress: 40, certificateId: null }),
    row(2, 'Approved', { progress: 100, certificateId: 'c-1' }),
    row(3, 'Pending', null),
    row(4, 'Rejected', null, 'Спершу основи.'),
  ])
  expect((await screen.findByText('активний курс')).parentElement).toHaveTextContent('1')
  expect(screen.getByText('отриманий сертифікат').parentElement).toHaveTextContent('1')
  expect(screen.getByText('заявка на розгляді').parentElement).toHaveTextContent('1')
  expect(screen.getByText('Спершу основи.')).toBeInTheDocument()
})
