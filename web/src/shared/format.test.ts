import { expect, it } from 'vitest'
import { duration, mebibytes, noun, plural } from './format'

it('writes Ukrainian decimals and noun forms', () => {
  expect(duration(90)).toBe('1,5 год')
  expect(duration(120)).toBe('2 год')
  expect(mebibytes(2.25 * 1048576)).toBe('2,25 МіБ')
  expect(plural(1, 'курс', 'курси', 'курсів')).toBe('1 курс')
  expect(plural(3, 'курс', 'курси', 'курсів')).toBe('3 курси')
  expect(plural(11, 'курс', 'курси', 'курсів')).toBe('11 курсів')
  expect(noun(21, 'заявка', 'заявки', 'заявок')).toBe('заявка')
})
