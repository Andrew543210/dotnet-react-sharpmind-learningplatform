// Deep equality that skips any branch both sides share by reference. Form edits copy only the path they change, so
// comparing a large course after a keystroke walks that path instead of serializing the whole programme.
export function same(a: unknown, b: unknown): boolean {
  if (a === b) return true
  if (typeof a !== 'object' || typeof b !== 'object' || a === null || b === null) return false
  if (Array.isArray(a) !== Array.isArray(b)) return false
  if (Array.isArray(a) && Array.isArray(b))
    return a.length === b.length && a.every((item, i) => same(item, b[i]))
  const left = Object.keys(a)
  const right = b as Record<string, unknown>
  return (
    left.length === Object.keys(b).length &&
    left.every((key) => key in right && same((a as Record<string, unknown>)[key], right[key]))
  )
}
