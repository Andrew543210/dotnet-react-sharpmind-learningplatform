import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join } from 'node:path'

const [directory, minimum = '80'] = process.argv.slice(2)
if (!directory)
  throw new Error('Usage: node scripts/check-coverage.mjs <results directory> [minimum percent]')
// Every test run adds a folder with a random name, so an old report may come first.
const [newest] = readdirSync(directory, { recursive: true })
  .filter((file) => file.endsWith('coverage.cobertura.xml'))
  .map((file) => join(directory, file))
  .sort((a, b) => statSync(b).mtimeMs - statSync(a).mtimeMs)
if (!newest) throw new Error(`No coverage report in ${directory}.`)
const report = readFileSync(newest, 'utf8')
let failed = false
for (const kind of ['line', 'branch']) {
  const percent = Number(new RegExp(`${kind}-rate="([0-9.]+)"`).exec(report)?.[1]) * 100
  console.log(`${kind} coverage: ${percent.toFixed(1)}% (minimum ${minimum}%)`)
  if (Number.isNaN(percent) || percent < Number(minimum)) failed = true
}
process.exit(failed ? 1 : 0)
