import { expect, it } from 'vitest'
import { nextPath } from './nextPath'

it.each([
  ['/quiz/3/final?from=mail#top', '/quiz/3/final?from=mail#top'],
  ['/', '/'],
])('returns to a page of this site: %s', (next, path) => {
  expect(nextPath(next)).toBe(path)
})

it.each([
  null,
  '',
  'https://evil.example',
  'javascript:alert(1)',
  '//evil.example',
  '/\\evil.example',
  '/\t/evil.example',
  '/login?next=/login',
  '/register',
])('drops an address that leaves the site or loops: %s', (next) => {
  expect(nextPath(next)).toBeNull()
})
