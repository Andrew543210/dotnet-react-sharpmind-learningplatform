import { spawnSync } from 'node:child_process'
import { randomBytes } from 'node:crypto'
import { get } from 'node:http'
import { setTimeout as sleep } from 'node:timers/promises'

// Starts the built image next to its own empty database, the way a new installation does, and removes both afterwards.
const image = process.argv[2] ?? 'sharpmind:ci'
const name = `sharpmind-smoke-${randomBytes(4).toString('hex')}`
const password = randomBytes(16).toString('hex')
// A public name, as production sets it: the health check inside the image has to work with it too.
const host = 'smoke.example.com'
const docker = (...args) => spawnSync('docker', args, { encoding: 'utf8' })
function must(...args) {
  const result = docker(...args)
  if (result.status !== 0)
    throw new Error(`docker ${args[0]} failed: ${result.stderr || result.stdout || result.error}`)
  return result.stdout.trim()
}
async function until(what, check) {
  for (let i = 0; i < 60; i++) {
    if (await check()) return
    await sleep(1000)
  }
  throw new Error(`${what} was not ready in time.`)
}
const settings = [
  '--network',
  name,
  '-e',
  'ASPNETCORE_ENVIRONMENT=Production',
  '-e',
  `AllowedHosts=${host}`,
  '-e',
  `ConnectionStrings__Database=Host=${name}-db;Database=sharpmind;Username=sharpmind;Password=${password}`,
]
try {
  must('network', 'create', name)
  must(
    'run',
    '-d',
    '--name',
    `${name}-db`,
    '--network',
    name,
    '-e',
    'POSTGRES_USER=sharpmind',
    '-e',
    'POSTGRES_DB=sharpmind',
    '-e',
    `POSTGRES_PASSWORD=${password}`,
    'postgres:18.7',
  )
  await until(
    'The database',
    () =>
      docker('exec', `${name}-db`, 'pg_isready', '-h', '127.0.0.1', '-U', 'sharpmind').status === 0,
  )
  must('run', '--rm', ...settings, image, '--migrate')
  must('run', '-d', '--name', `${name}-app`, '-p', '127.0.0.1::8080', ...settings, image)
  await until(
    'The image health check',
    () => must('inspect', '-f', '{{.State.Health.Status}}', `${name}-app`) === 'healthy',
  )
  const port = must('port', `${name}-app`, '8080').split(':').at(-1)
  const status = await new Promise((resolve, reject) => {
    const address = `http://localhost:${port}/api/health/ready`
    get(address, { headers: { host } }, (answer) => resolve(answer.statusCode)).on('error', reject)
  })
  if (status !== 200) throw new Error(`The health address answered ${status}.`)
  if (must('exec', `${name}-app`, 'id', '-u') === '0') throw new Error('The image runs as root.')
  must('exec', `${name}-app`, 'test', '-f', '/app/wwwroot/index.html')
  console.log(`${image} migrated an empty database and is healthy.`)
} catch (error) {
  console.error(error.message)
  console.error(docker('logs', '--tail', '50', `${name}-app`).stdout)
  process.exitCode = 1
} finally {
  docker('rm', '-f', '-v', `${name}-app`, `${name}-db`)
  docker('network', 'rm', name)
}
