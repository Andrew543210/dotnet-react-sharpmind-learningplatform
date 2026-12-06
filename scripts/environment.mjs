import { randomBytes } from 'node:crypto'
import { existsSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'

const folders = () => ({
  Media__RootPath: resolve('data/media'),
  DataProtection__KeyPath: resolve('data/keys'),
})

// An .env written by hand may leave the folders out. Without them the API keeps its files inside its own project,
// where a build or a backup does not expect them.
export function loadEnvironment() {
  if (existsSync('.env')) process.loadEnvFile('.env')
  for (const [name, folder] of Object.entries(folders())) process.env[name] ||= folder
}

export function ensureEnvironment() {
  if (existsSync('.env')) return
  const password = randomBytes(24).toString('hex')
  const settings = {
    POSTGRES_PASSWORD: password,
    POSTGRES_PORT: 54329,
    ConnectionStrings__Database: `Host=localhost;Port=54329;Database=sharpmind;Username=sharpmind;Password=${password}`,
    ASPNETCORE_ENVIRONMENT: 'Development',
    ASPNETCORE_URLS: 'http://localhost:5080',
    ...folders(),
    Demo__Password: randomBytes(18).toString('base64url'),
    Content__MentorEmail: 'mentor@demo.sharpmind.test',
  }
  const lines = Object.entries(settings).map(([name, value]) => `${name}=${value}\n`)
  writeFileSync('.env', lines.join(''), { mode: 0o600 })
  console.log(
    'Created ignored .env with random local credentials. Existing configuration is never overwritten.',
  )
}
