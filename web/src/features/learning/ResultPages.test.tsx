import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import type { User } from '../../shared/contracts'
import { course, person, renderPage } from '../../test/page'
import { CertificatePage } from './CertificatePage'
import { DashboardPage } from './DashboardPage'
import { RankingPage } from './RankingPage'

const dashboard = (rows: unknown) =>
  renderPage(<DashboardPage />, {
    at: '/my-learning',
    user: person('Student'),
    answers: { '/courses/mine': rows },
  })
const certificate = (user: User | null) =>
  renderPage(<CertificatePage />, {
    at: '/certificates/c-1',
    route: '/certificates/:id',
    user,
    answers: {
      '/certificates/c-1': {
        id: 'c-1',
        fullName: 'Марія Шевченко',
        courseTitle: 'React',
        mentorName: 'Ірина Мельник',
        finalScore: 90,
        issuedAt: '2026-12-01T10:00:00Z',
      },
    },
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
  expect(screen.getByRole('link', { name: 'Сертифікат' })).toHaveAttribute(
    'href',
    '/certificates/c-1',
  )
  expect(screen.getByText('Спершу основи.')).toBeInTheDocument()
})

it('marks the reader in the ranking', async () => {
  renderPage(<RankingPage />, {
    at: '/courses/3/ranking',
    route: '/courses/:id/ranking',
    user: person('Student'),
    answers: {
      '/courses/3/ranking': [
        { rank: 1, alias: 'Учасник 1', isMe: false, points: 300 },
        { rank: 2, alias: 'Учасник 2', isMe: true, points: 250 },
      ],
    },
  })
  const rows = await screen.findAllByRole('row')
  expect(rows[2]).toHaveTextContent('Учасник 2 · це ви')
  expect(rows[1]).not.toHaveTextContent('це ви')
})

it('says so when a ranking has no results', async () => {
  renderPage(<RankingPage />, {
    at: '/courses/3/ranking',
    route: '/courses/:id/ranking',
    answers: { '/courses/3/ranking': [] },
  })
  expect(await screen.findByText('Результатів ще немає')).toBeInTheDocument()
})

it.each([
  [null, 'До каталогу', '/'],
  [person('Student'), 'Моє навчання', '/my-learning'],
  [person('Mentor'), 'До майстерні', '/studio'],
])('verifies a certificate and leads each reader back', async (user, name, href) => {
  certificate(user)
  expect(await screen.findByText('Справжність підтверджено · № c-1')).toBeInTheDocument()
  expect(screen.getByRole('link', { name })).toHaveAttribute('href', href)
})

it('copies the certificate link or explains how to', async () => {
  const user = userEvent.setup()
  const print = vi.fn()
  vi.stubGlobal('print', print)
  const copy = vi.spyOn(navigator.clipboard, 'writeText').mockRejectedValueOnce(new Error('denied'))
  certificate(null)
  const button = await screen.findByRole('button', { name: 'Посилання для перевірки' })
  await user.click(button)
  expect(screen.getByRole('alert')).toHaveTextContent('Копіювання недоступне')
  copy.mockResolvedValue()
  await user.click(button)
  expect(await screen.findByText('Посилання скопійовано.')).toBeInTheDocument()
  expect(screen.getByRole('alert')).toBeEmptyDOMElement()
  await user.click(screen.getByRole('button', { name: 'Друк / зберегти PDF' }))
  expect(print).toHaveBeenCalledOnce()
  vi.unstubAllGlobals()
})
