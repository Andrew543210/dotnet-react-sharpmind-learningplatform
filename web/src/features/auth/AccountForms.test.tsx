import { screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { person, renderPage } from '../../test/page'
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
