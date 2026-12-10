import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router-dom'
import { expect, it, vi } from 'vitest'
import { api } from '../shared/api'
import { rules } from '../test/rules'
import { AboutPage } from './AboutPage'

it('explains the rules with the numbers the server applies', async () => {
  vi.spyOn(api, 'get').mockResolvedValue({ ...rules, finalPass: 85, cooldownSeconds: 90 })
  render(
    <MemoryRouter>
      <AboutPage />
    </MemoryRouter>,
  )
  expect(await screen.findByText(/Результат фінального іспиту від 85%/)).toBeInTheDocument()
  expect(screen.getByText(/пауза 90 секунд/)).toHaveTextContent('до 5 спроб фінального')
  expect(api.get).toHaveBeenCalledWith('/courses/rules', expect.anything())
})
