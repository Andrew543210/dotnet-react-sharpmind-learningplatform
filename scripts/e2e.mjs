import { randomBytes } from 'node:crypto'
import { existsSync, mkdtempSync, rmSync } from 'node:fs'
import { createRequire } from 'node:module'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { enterRoot, run } from './process.mjs'

enterRoot()
const require = createRequire(new URL('../web/package.json', import.meta.url))
const { Client } = require('pg')
if (existsSync('.env')) process.loadEnvFile('.env')
const { env } = process
const options = {
  host: env.PGHOST ?? 'localhost',
  port: Number(env.PGPORT ?? env.POSTGRES_PORT ?? 54329),
  user: env.PGUSER ?? 'sharpmind',
  password: env.PGPASSWORD ?? env.POSTGRES_PASSWORD,
  database: 'postgres',
}
if (!options.password)
  throw new Error('Configure PGHOST/PGPORT/PGUSER/PGPASSWORD or run local setup.')

const database = `sharpmind_e2e_${randomBytes(10).toString('hex')}`
const password = options.password.replaceAll('"', '""')
env.ConnectionStrings__Database = `Host=${options.host};Port=${options.port};Database=${database};Username=${options.user};Password="${password}"`
env.ASPNETCORE_ENVIRONMENT = 'Testing'
env.Demo__Password = randomBytes(24).toString('base64url')
env.Content__MentorEmail = 'mentor@demo.sharpmind.test'
// The browser opens the built client served by the API, the way it is released.
env.ASPNETCORE_WEBROOT = resolve('web/dist')
const files = mkdtempSync(join(tmpdir(), 'sharpmind-e2e-'))
env.Media__RootPath = join(files, 'media')
env.DataProtection__KeyPath = join(files, 'keys')

const db = new Client(options)
await db.connect()
await db.query(`CREATE DATABASE "${database}"`)
try {
  run('npm', ['run', 'build', '--prefix', 'web'])
  const tasks = ['--migrate', '--seed-demo', '--seed-content']
  run('dotnet', ['run', '--project', 'src/SharpMind.Api', '--no-launch-profile', '--', ...tasks])
  const cli = require.resolve('@playwright/test/cli')
  run(process.execPath, [cli, 'test', ...process.argv.slice(2)], { cwd: 'web' })
} finally {
  await db.query(`DROP DATABASE "${database}" WITH (FORCE)`)
  await db.end()
  rmSync(files, { recursive: true, force: true })
}
