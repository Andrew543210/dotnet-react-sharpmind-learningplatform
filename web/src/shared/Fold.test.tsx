import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, it } from 'vitest'
import { Fold } from './Fold'

it('renders the content only after the section is opened', async () => {
  render(
    <Fold summary="Модуль 1">
      <input aria-label="Назва модуля" />
    </Fold>,
  )
  expect(screen.queryByRole('textbox', { name: 'Назва модуля' })).not.toBeInTheDocument()
  await userEvent.click(screen.getByText('Модуль 1'))
  await waitFor(() =>
    expect(screen.getByRole('textbox', { name: 'Назва модуля' })).toBeInTheDocument(),
  )
})
