import { render, screen } from '@testing-library/react'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it } from 'vitest'
import { Protected } from './Protected'
import { Account } from '../../test/Account'

it('returns to the same filtered page after signing in from a protected page', () => {
  const router = createMemoryRouter(
    [{ path: '/support', element: <Protected>Private</Protected> }],
    { initialEntries: ['/support?page=2'] },
  )
  render(
    <Account>
      <RouterProvider router={router} />
    </Account>,
  )
  expect(screen.getByRole('link', { name: 'Увійти' })).toHaveAttribute(
    'href',
    '/login?next=%2Fsupport%3Fpage%3D2',
  )
})
