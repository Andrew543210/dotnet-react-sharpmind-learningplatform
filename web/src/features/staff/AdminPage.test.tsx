import { screen, waitFor, within } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
import { AdminPage } from './AdminPage'

const admin = { ...person('Admin'), isDisabled: false }
const student = { ...person('Student'), fullName: 'Олег Коваль', isDisabled: false }

it('changes the rights of another account but not of the own one', async () => {
  let current = student
  const send = vi.spyOn(api, 'send').mockImplementation(async (_path, body) => {
    current = { ...student, ...(body as object) }
    return undefined as never
  })
  renderPage(<AdminPage />, {
    at: '/admin',
    user: person('Admin'),
    answers: { '/admin/users': () => ({ total: 2, items: [admin, current] }) },
  })
  const own = (await screen.findByText('Марія Шевченко')).closest('form')!
  expect(within(own).getByRole('combobox')).toBeDisabled()
  const other = within(screen.getByText('Олег Коваль').closest('form')!)
  const save = other.getByRole('button', { name: 'Зберегти' })
  expect(save).toBeDisabled()
  await userEvent.selectOptions(other.getByRole('combobox'), 'Mentor')
  await userEvent.click(other.getByRole('checkbox'))
  await userEvent.click(save)
  expect(await other.findByText('Права збережено.')).toBeInTheDocument()
  expect(send).toHaveBeenCalledExactlyOnceWith(
    '/admin/users/Student-1',
    { role: 'Mentor', isDisabled: true, previousRole: 'Student', wasDisabled: false },
    'PUT',
  )
  await waitFor(() => expect(save).toBeDisabled())
})

it('starts a form again when another admin has changed the account', async () => {
  const second = { ...student, id: 'Student-2', fullName: 'Ірина Бондар' }
  let rows = [student, second]
  vi.spyOn(api, 'send').mockImplementation(async () => {
    rows = [
      { ...student, isDisabled: true },
      { ...second, role: 'Mentor' },
    ]
    return undefined as never
  })
  renderPage(<AdminPage />, {
    at: '/admin',
    user: person('Admin'),
    answers: { '/admin/users': () => ({ total: 2, items: rows }) },
  })
  const row = (name: string) => within(screen.getByText(name).closest('form')!)
  await screen.findByText('Олег Коваль')
  await userEvent.selectOptions(row('Олег Коваль').getByRole('combobox'), 'Admin')
  await userEvent.selectOptions(row('Ірина Бондар').getByRole('combobox'), 'Mentor')
  await userEvent.click(row('Ірина Бондар').getByRole('button', { name: 'Зберегти' }))
  await waitFor(() => expect(row('Олег Коваль').getByRole('checkbox')).toBeChecked())
  expect(row('Олег Коваль').getByRole('combobox')).toHaveValue('Student')
  expect(row('Олег Коваль').getByRole('button', { name: 'Зберегти' })).toBeDisabled()
})

it('keeps the search in the address', async () => {
  const { router, get } = renderPage(<AdminPage />, {
    at: '/admin?page=3',
    user: person('Admin'),
    answers: { '/admin/users': { total: 0, items: [] } },
  })
  await userEvent.type(await screen.findByRole('textbox', { name: 'Знайти користувача' }), ' олег ')
  await userEvent.click(screen.getByRole('button', { name: 'Знайти' }))
  expect(await screen.findByText('Користувачів не знайдено')).toBeInTheDocument()
  expect(new URLSearchParams(router.state.location.search).get('search')).toBe('олег')
  await waitFor(() =>
    expect(get).toHaveBeenLastCalledWith(
      `/admin/users?search=${encodeURIComponent('олег')}&page=1`,
      expect.anything(),
    ),
  )
})
