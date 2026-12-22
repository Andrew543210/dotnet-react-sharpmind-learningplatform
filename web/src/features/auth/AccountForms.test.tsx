import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
import { AccountPage } from './AccountPage'
import { AuthPage } from './AuthPage'

const password = 'довга унікальна фраза'

it('registers a student and opens the page they came for', async () => {
  const student = person('Student')
  const send = vi.spyOn(api, 'send').mockResolvedValue(student)
  const { router, setUser } = renderPage(<AuthPage register />, {
    at: '/register?next=/courses/3',
    route: '/register',
  })
  await userEvent.type(screen.getByLabelText('Повне ім’я'), student.fullName)
  await userEvent.type(screen.getByLabelText('Електронна пошта'), student.email)
  await userEvent.type(screen.getByLabelText('Пароль', { exact: true }), password)
  await userEvent.click(screen.getByRole('button', { name: 'Створити акаунт' }))
  await waitFor(() => expect(router.state.location.pathname).toBe('/courses/3'))
  expect(setUser).toHaveBeenCalledWith(student)
  expect(send).toHaveBeenCalledWith('/auth/register', {
    email: student.email,
    password,
    fullName: student.fullName,
  })
})

it.each([
  ['Student', '/my-learning'],
  ['Mentor', '/studio'],
] as const)('sends a %s home instead of to another site', async (role, home) => {
  vi.spyOn(api, 'send').mockResolvedValue(person(role))
  const { router } = renderPage(<AuthPage />, {
    at: `/login?next=${encodeURIComponent('/\\evil.example')}`,
    route: '/login',
  })
  await userEvent.type(screen.getByLabelText('Електронна пошта'), 'maria@example.test')
  await userEvent.type(screen.getByLabelText('Пароль', { exact: true }), 'secret')
  await userEvent.click(screen.getByRole('button', { name: 'Показати пароль' }))
  expect(screen.getByLabelText('Пароль', { exact: true })).toHaveAttribute('type', 'text')
  await userEvent.click(screen.getByRole('button', { name: 'Увійти' }))
  await waitFor(() => expect(router.state.location.pathname).toBe(home))
})

it('offers a signed-in person their own space', () => {
  renderPage(<AuthPage />, { at: '/login', user: person('Mentor') })
  expect(screen.getByRole('link', { name: 'До свого простору' })).toHaveAttribute('href', '/studio')
})

it('changes the password and empties the form only after success', async () => {
  const send = vi.spyOn(api, 'send').mockRejectedValueOnce(new Error('Поточний пароль невірний.'))
  renderPage(<AccountPage />, { at: '/account', user: person('Student') })
  const current = screen.getByLabelText('Поточний пароль')
  await userEvent.type(current, 'старий пароль')
  await userEvent.type(screen.getByLabelText('Новий пароль'), password)
  await userEvent.click(screen.getByRole('button', { name: 'Змінити пароль' }))
  await waitFor(() =>
    expect(screen.getByRole('alert')).toHaveTextContent('Поточний пароль невірний.'),
  )
  expect(current).toHaveValue('старий пароль')
  send.mockResolvedValue(undefined)
  await userEvent.click(screen.getByRole('button', { name: 'Змінити пароль' }))
  expect(await screen.findByText(/Пароль змінено/)).toBeInTheDocument()
  expect(current).toHaveValue('')
  expect(send).toHaveBeenLastCalledWith('/auth/password', {
    currentPassword: 'старий пароль',
    newPassword: password,
  })
})
