import { loadEnvironment } from './environment.mjs'
import { enterRoot, run } from './process.mjs'

const [mode, ...args] = process.argv.slice(2)
const api = ['run', '--project', 'src/SharpMind.Api', '--no-launch-profile']
const modes = {
  api: () => run('dotnet', [...api, ...args]),
  web: () => run('npm', ['run', 'dev', '--prefix', 'web', '--', '--host', '127.0.0.1']),
  'db-task': () => run('dotnet', [...api, '--', ...args]),
}
if (!Object.hasOwn(modes, mode ?? ''))
  throw new Error('Usage: node scripts/run.mjs api|web|db-task [arguments]')
enterRoot()
loadEnvironment()
modes[mode]()
