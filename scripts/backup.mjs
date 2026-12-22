import { cpSync, existsSync, mkdirSync } from 'node:fs'
import { resolve } from 'node:path'
import { compose, enterRoot, read } from './process.mjs'

enterRoot()
if (existsSync('.env')) process.loadEnvFile('.env')
const stamp = new Date().toISOString().replaceAll(/[:.]/g, '-')
const directory = resolve('data/backups', stamp)
const dump = '/tmp/sharpmind-backup.dump'
mkdirSync(directory, { recursive: true, mode: 0o700 })

compose('exec', '-T', 'db', 'pg_dump', '-U', 'sharpmind', '-d', 'sharpmind', '-Fc', '-f', dump)
compose('cp', `db:${dump}`, `${directory}/database.dump`)
if (read('docker', ['compose', 'ps', '-a', '-q', 'app'])) {
  compose('cp', 'app:/app/data/media', `${directory}/media`)
  compose('cp', 'app:/app/data/keys', `${directory}/keys`)
} else {
  const local = {
    media: process.env.Media__RootPath ?? 'data/media',
    keys: process.env.DataProtection__KeyPath ?? 'data/keys',
  }
  for (const [name, source] of Object.entries(local))
    if (existsSync(source)) cpSync(source, `${directory}/${name}`, { recursive: true })
}
console.log(
  `Backup created at ${directory}. Keep it access-restricted and copy it to encrypted storage outside this machine.`,
)
