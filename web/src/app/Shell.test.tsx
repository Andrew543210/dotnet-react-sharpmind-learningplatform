import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useEffect, useState } from 'react'
import { createMemoryRouter, Link, RouterProvider } from 'react-router-dom'
import { expect, it } from 'vitest'
import { Shell } from './Shell'
import { Account } from '../test/Account'

function Slow() {
  const [ready, setReady] = useState(false)
  useEffect(() => {
    const timer = setTimeout(() => setReady(true), 20)
    return () => clearTimeout(timer)
  }, [])
  return ready ? <h1>Підтримка</h1> : <p>Завантаження</p>
}

it('names the tab after the page heading and moves focus to it after a navigation', async () => {
  const router = createMemoryRouter([
    {
      element: <Shell />,
      children: [
        {
          path: '/',
          element: (
            <>
              <h1>Каталог курсів</h1>
              <Link to="/support">До підтримки</Link>
            </>
          ),
        },
        { path: '/support', element: <Slow /> },
      ],
    },
  ])
  render(
    <Account>
      <RouterProvider router={router} />
    </Account>,
  )
  await waitFor(() => expect(document.title).toBe('Каталог курсів · SharpMind'))
  expect(document.body).toHaveFocus()
  await userEvent.click(screen.getByRole('link', { name: 'До підтримки' }))
  const heading = await screen.findByRole('heading', { level: 1, name: 'Підтримка' })
  await waitFor(() => expect(heading).toHaveFocus())
  expect(document.title).toBe('Підтримка · SharpMind')
})
