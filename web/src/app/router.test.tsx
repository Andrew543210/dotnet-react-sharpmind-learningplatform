import { act, render, screen } from '@testing-library/react'
import { beforeAll, beforeEach, expect, it, vi } from 'vitest'
import { api } from '../shared/api'
import type { Role } from '../shared/contracts'
import { person } from '../test/page'
import { router } from './router'
import { RouterProvider } from 'react-router-dom'

// Pages load on demand, so an address that names a missing page fails only when it is opened. The server refuses every
// page here: what matters is that the right page asks it.
// Loading the code of a page takes seconds on a busy machine, so it is done once here and counts against no test.
beforeAll(async () => {
  const pages = import.meta.glob(['../features/*/*Page.tsx', './AboutPage.tsx'])
  await Promise.all(Object.values(pages).map((load) => load()))
}, 60_000)
beforeEach(() => {
  vi.spyOn(window, 'scrollTo').mockImplementation(() => {})
})
async function visit(path: string, role: Role | null) {
  const get = vi.spyOn(api, 'get').mockImplementation(async (address: string) => {
    if (address === '/auth/me') return (role && person(role)) as never
    throw new Error('Дані недоступні')
  })
  await act(() => router.navigate(path))
  render(<RouterProvider router={router} />)
  return get
}

it.each([
  ['/', null, '/courses?'],
  ['/courses/3', null, '/courses/3'],
  ['/certificates/c-1', null, '/certificates/c-1'],
  ['/my-learning', 'Student', '/courses/mine'],
  ['/learn/3/forms', 'Student', '/learning/3/modules/forms'],
  ['/quiz/3/final', 'Student', '/learning/3/quizzes/final'],
  ['/courses/3/ranking', 'Student', '/courses/3/ranking'],
  ['/support', 'Student', '/support?'],
  ['/studio', 'Mentor', '/staff/courses?'],
  ['/studio/courses/3', 'Mentor', '/staff/courses/3'],
  ['/admin', 'Admin', '/admin/users?'],
] as const)('opens %s with its data', async (path, role, address) => {
  const get = await visit(path, role)
  expect(await screen.findByText('Дані недоступні', {}, { timeout: 5000 })).toBeInTheDocument()
  expect(get.mock.calls.some(([asked]) => asked.startsWith(address))).toBe(true)
})

it.each([
  ['/login', null, 'Увійти в SharpMind'],
  ['/register', null, 'Створити акаунт'],
  ['/account', 'Student', 'Ваш обліковий запис'],
  ['/about', null, /./],
] as const)('opens %s', async (path, role, name) => {
  await visit(path, role)
  expect(
    await screen.findByRole('heading', { level: 1, name }, { timeout: 5000 }),
  ).toBeInTheDocument()
})

it('keeps a student out of the studio and answers an unknown address', async () => {
  const get = await visit('/studio', 'Student')
  expect(
    await screen.findByRole('heading', { level: 1, name: 'Ця сторінка для іншої ролі' }),
  ).toBeInTheDocument()
  expect(get.mock.calls.some(([asked]) => asked.startsWith('/staff'))).toBe(false)
  await act(() => router.navigate('/nothing-here'))
  expect(
    await screen.findByRole('heading', { level: 1, name: 'Сторінку не знайдено' }),
  ).toBeInTheDocument()
})
