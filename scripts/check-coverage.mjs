import { readFileSync, readdirSync } from 'node:fs'
import { join } from 'node:path'

const [directory, minimum = '80'] = process.argv.slice(2)
if (!directory)
  throw new Error('Usage: node scripts/check-coverage.mjs <results directory> [minimum percent]')
const reports = readdirSync(directory, { recursive: true }).filter((file) =>
  file.endsWith('coverage.cobertura.xml'),
)
if (reports.length === 0) throw new Error(`No coverage report in ${directory}.`)
const report = readFileSync(join(directory, reports[0]), 'utf8')
let failed = false
for (const kind of ['line', 'branch']) {
  const percent = Number(new RegExp(`${kind}-rate="([0-9.]+)"`).exec(report)?.[1]) * 100
  console.log(`${kind} coverage: ${percent.toFixed(1)}% (minimum ${minimum}%)`)
  if (Number.isNaN(percent) || percent < Number(minimum)) failed = true
}
process.exit(failed ? 1 : 0)
