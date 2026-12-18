import { render, screen } from '@testing-library/react'
import { expect, it } from 'vitest'
import { Prose } from './Prose'

it('places lesson headings under the page heading', () => {
  render(
    <>
      <h1>Урок</h1>
      <Prose>{'# Вступ\n\n## Приклад\n\n### Деталі'}</Prose>
    </>,
  )
  expect(screen.getAllByRole('heading', { level: 1 })).toHaveLength(1)
  expect(screen.getByRole('heading', { level: 2, name: 'Вступ' })).toHaveClass('md-h1')
  expect(screen.getByRole('heading', { level: 3, name: 'Приклад' })).toBeInTheDocument()
  expect(screen.getByRole('heading', { level: 4, name: 'Деталі' })).toBeInTheDocument()
})
