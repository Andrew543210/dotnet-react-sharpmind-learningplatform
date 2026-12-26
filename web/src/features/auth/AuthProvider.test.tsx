import { useState } from 'react'
import { act, render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { api, sessionExpiredEvent } from '../../shared/api'
import { Protected } from './Protected'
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
          {
            path: '/support',
            element: (
              <Protected>
                <Draft />
              </Protected>
            ),
          },
          { path: '/login', element: <h1>Вхід</h1> },
        ],
      },
    ],
    { initialEntries: [path] },
  )
  render(<RouterProvider router={router} />)
}

it('keeps unsaved work on the page when the session expires and resumes after a new sign-in', async () => {
  const user = userEvent.setup()
  const me = vi.spyOn(api, 'get').mockResolvedValue(student)
  renderApp('/support')
  await user.type(await screen.findByRole('textbox', { name: 'Чернетка' }), 'Незбережена відповідь')
  act(() => {
    window.dispatchEvent(new Event(sessionExpiredEvent))
  })
  expect(await screen.findByText(/Сесія завершилась/)).toBeInTheDocument()
  expect(screen.getByRole('textbox', { name: 'Чернетка' })).toHaveValue('Незбережена відповідь')
  me.mockResolvedValueOnce(null)
  await user.click(screen.getByRole('button', { name: 'Продовжити' }))
  expect(await screen.findByText('Вхід ще не виконано.')).toBeInTheDocument()
  me.mockResolvedValueOnce(student)
  await user.click(screen.getByRole('button', { name: 'Продовжити' }))
  expect(screen.queryByText(/Сесія завершилась/)).not.toBeInTheDocument()
  expect(screen.getByRole('textbox', { name: 'Чернетка' })).toHaveValue('Незбережена відповідь')
})

it('sends no change into the account another tab has signed in to', async () => {
  const fetch = vi.fn(async (path: string) =>
    Response.json(path.endsWith('/csrf') ? { token: 't-1', userId: 's2' } : student),
  )
  vi.stubGlobal('fetch', fetch)
  renderApp('/support')
  expect(await screen.findByRole('textbox', { name: 'Чернетка' })).toBeInTheDocument()
  await act(() => expect(api.send('/support', {})).rejects.toMatchObject({ status: 401 }))
  expect(screen.getByText(/Сесія завершилась/)).toBeInTheDocument()
  expect(fetch.mock.calls.map(([path]) => path)).toEqual(['/api/auth/me', '/api/auth/csrf'])
  vi.unstubAllGlobals()
})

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
