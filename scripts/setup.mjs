import { parseArgs } from 'node:util'
import { ensureEnvironment, loadEnvironment } from './environment.mjs'
import { compose, enterRoot, run } from './process.mjs'

const { demo, empty } = parseArgs({
  options: { demo: { type: 'boolean' }, empty: { type: 'boolean' } },
}).values
if (demo && empty) throw new Error('Choose --demo or --empty, not both.')
enterRoot()
ensureEnvironment()
loadEnvironment()

compose('up', '-d', '--wait', 'db')
run('dotnet', ['tool', 'restore'])
run('dotnet', ['restore', '--locked-mode'])
run('npm', ['ci', '--prefix', 'web'])
const tasks = demo ? ['--migrate', '--seed-demo', '--seed-content'] : ['--migrate']
run('dotnet', ['run', '--project', 'src/SharpMind.Api', '--no-launch-profile', '--', ...tasks])

console.log(
  'Ready. Run node scripts/run.mjs api and node scripts/run.mjs web in separate terminals.',
)
if (demo) {
  const people = ['admin', 'mentor', 'mentor2', 'mentor3', 'mentor4', 'student']
  const emails = people.map((name) => `${name}@demo.sharpmind.test`).join('; ')
  console.log(`Demo emails: ${emails}. Password: Demo__Password in your local .env.`)
} else
  console.log(
    'No accounts or courses were added. Use --bootstrap-admin after configuring Bootstrap__Email, Bootstrap__FullName and Bootstrap__Password in .env.',
  )
