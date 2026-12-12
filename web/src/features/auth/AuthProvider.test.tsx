import { useState } from 'react'
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { Shell } from '../../app/Shell'
import { AuthProvider } from './AuthProvider'

const student = {
  id: 's1',
  fullName: 'Марія Шевченко',
  email: 'student@example.test',
  role: 'Student' as const,
}

function Draft() {
  const [value, setValue] = useState('')
  return (
    <label>
      Чернетка
      <input value={value} onChange={(e) => setValue(e.target.value)} />
    </label>
  )
}

function renderApp(path = '/') {
  const router = createMemoryRouter(
    [
      {
        element: (
          <AuthProvider>
            <Shell />
          </AuthProvider>
        ),
        children: [
          { path: '/', element: <Draft /> },
          { path: '/login', element: <h1>Вхід</h1> },
        ],
      },
    ],
    { initialEntries: [path] },
  )
  render(<RouterProvider router={router} />)
}

it('clears the previous account from the page after signing out', async () => {
  const user = userEvent.setup()
  vi.spyOn(api, 'get').mockResolvedValue(student)
  vi.spyOn(api, 'send').mockResolvedValue(undefined)
  vi.spyOn(window, 'confirm').mockReturnValue(true)
  renderApp('/')
  await user.type(await screen.findByRole('textbox', { name: 'Чернетка' }), 'Дані Марії')
  await user.click(screen.getAllByRole('button', { name: 'Вийти' })[0]!)
  expect(await screen.findByRole('link', { name: /Увійти в кабінет/ })).toBeInTheDocument()
  expect(screen.getByRole('textbox', { name: 'Чернетка' })).toHaveValue('')
})
