import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { createMemoryRouter, RouterProvider } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { api } from '../../shared/api'
import { Account } from '../../test/Account'
import { useUnsavedNavigation } from '../../shared/hooks'
import { SupportPage } from './SupportPage'

function Page() {
  useUnsavedNavigation()
  return <SupportPage />
}

it('sends from a later page without a false unsaved-changes warning', async () => {
  const user = userEvent.setup()
  const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false)
  vi.spyOn(api, 'get').mockResolvedValue({ items: [], total: 60 })
  const send = vi.spyOn(api, 'send').mockResolvedValue({ id: 't1' })
  const router = createMemoryRouter([{ path: '/support', element: <Page /> }], {
    initialEntries: ['/support?page=2'],
  })
  const student = {
    id: 's1',
    fullName: 'Марія',
    email: 'student@example.test',
    role: 'Student' as const,
  }
  render(
    <Account user={student}>
      <RouterProvider router={router} />
    </Account>,
  )
  await user.type(await screen.findByRole('textbox', { name: 'Тема' }), 'Доступ до курсу')
  await user.type(
    screen.getByRole('textbox', { name: 'Що трапилося?' }),
    'Не відкривається другий модуль після схвалення.',
  )
  await user.click(screen.getByRole('button', { name: /Надіслати/ }))
  await waitFor(() => expect(router.state.location.search).toBe(''))
  expect(send).toHaveBeenCalledOnce()
  expect(confirm).not.toHaveBeenCalled()
  expect(screen.getByRole('textbox', { name: 'Тема' })).toHaveValue('')
})
