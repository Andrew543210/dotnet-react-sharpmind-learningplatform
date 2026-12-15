import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
import { SupportPage } from './SupportPage'

const ticket = {
  id: 't-1',
  subject: 'Доступ до курсу',
  message: 'Не відкривається модуль.',
  reply: '',
  createdAt: '2026-12-01T10:00:00Z',
  resolvedAt: null as string | null,
  userName: 'Олег Коваль',
}
const open = (role: 'Admin' | 'Student', answer: unknown) =>
  renderPage(<SupportPage />, {
    at: '/support',
    user: person(role),
    answers: { '/support': answer },
  })

it('lets an admin answer and keeps the text when sending fails', async () => {
  let current = ticket
  const send = vi.spyOn(api, 'send').mockRejectedValueOnce(new Error('Немає з’єднання'))
  open('Admin', () => ({ total: 1, items: [current] }))
  const field = await screen.findByRole('textbox', { name: 'Відповідь' })
  const reply = 'Модуль відкрито, спробуйте ще раз.'
  await userEvent.type(field, reply)
  await userEvent.click(screen.getByRole('button', { name: 'Відповісти й закрити' }))
  await waitFor(() => expect(screen.getByText('Немає з’єднання')).toBeInTheDocument())
  expect(field).toHaveValue(reply)
  send.mockImplementation(async () => {
    current = { ...ticket, reply, resolvedAt: '2026-12-02T10:00:00Z' }
    return undefined as never
  })
  await userEvent.click(screen.getByRole('button', { name: 'Відповісти й закрити' }))
  expect(await screen.findByText('Вирішено')).toBeInTheDocument()
  expect(send).toHaveBeenLastCalledWith('/support/t-1/reply', { reply })
  expect(screen.getByText(/Олег Коваль/)).toBeInTheDocument()
})

it('shows a student the request without the reply form', async () => {
  open('Student', { total: 1, items: [ticket] })
  expect(await screen.findByText('Очікує відповіді')).toBeInTheDocument()
  expect(screen.queryByRole('textbox', { name: 'Відповідь' })).not.toBeInTheDocument()
  expect(screen.queryByText(/Олег Коваль/)).not.toBeInTheDocument()
})
