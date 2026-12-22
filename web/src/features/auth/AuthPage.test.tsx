import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { describe, it, expect, vi } from 'vitest'
import { AuthPage } from './AuthPage'
import { Account } from '../../test/Account'
import { api } from '../../shared/api'

describe('Sign in', () => {
  it('shows a failed login without losing the entered email', async () => {
    const user = userEvent.setup()
    vi.spyOn(api, 'send').mockRejectedValue(new Error('Невірні дані входу'))
    render(
      <Account>
        <RouterProvider
          router={createMemoryRouter([{ path: '/login', element: <AuthPage /> }], {
            initialEntries: ['/login'],
          })}
        />
      </Account>,
    )
    await user.type(
      screen.getByRole('textbox', { name: 'Електронна пошта' }),
      'learner@example.test',
    )
    const toggle = screen.getByRole('button', { name: 'Показати пароль' })
    expect(toggle.closest('label')).toBeNull()
    await user.type(screen.getByLabelText('Пароль', { exact: true }), 'wrong but long password')
    await user.click(screen.getByRole('button', { name: 'Увійти' }))
    await waitFor(() => expect(screen.getByRole('alert')).toHaveTextContent('Невірні дані входу'))
    expect(screen.getByRole('textbox', { name: 'Електронна пошта' })).toHaveValue(
      'learner@example.test',
    )
  })
})
