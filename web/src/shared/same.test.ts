import { expect, it } from 'vitest'
import { same } from './same'

it('compares values deeply regardless of key order', () => {
  expect(same({ a: 1, b: [1, { c: 'x' }] }, { b: [1, { c: 'x' }], a: 1 })).toBe(true)
  expect(same({ a: 1 }, { a: 1, b: undefined })).toBe(false)
  expect(same([1, 2], [2, 1])).toBe(false)
  expect(same({ a: [1] }, { a: { 0: 1 } })).toBe(false)
  expect(same(null, {})).toBe(false)
})

it('does not walk branches shared by reference', () => {
  const modules = Array.from({ length: 20 }, (_, i) => ({
    key: `m${i}`,
    lesson: 'x'.repeat(40000),
  }))
  const touched: string[] = []
  const watched = modules.map(
    (m) => new Proxy(m, { get: (t, k) => (touched.push(String(k)), Reflect.get(t, k)) }),
  )
  const before = { title: 'A', modules: watched }
  const after = { ...before, title: 'B' }
  expect(same(before, after)).toBe(false)
  expect(same(before, { ...before })).toBe(true)
  expect(touched).toEqual([])
})
