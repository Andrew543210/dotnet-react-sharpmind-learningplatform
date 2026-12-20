import { cpSync, existsSync, mkdirSync } from 'node:fs'
import { resolve } from 'node:path'
import { loadEnvironment } from './environment.mjs'
import { compose, enterRoot, read } from './process.mjs'

enterRoot()
loadEnvironment()
const stamp = new Date().toISOString().replaceAll(/[:.]/g, '-')
const directory = resolve('data/backups', stamp)
const dump = '/tmp/sharpmind-backup.dump'
mkdirSync(directory, { recursive: true, mode: 0o700 })

try {
  compose('exec', '-T', 'db', 'pg_dump', '-U', 'sharpmind', '-d', 'sharpmind', '-Fc', '-f', dump)
  compose('cp', `db:${dump}`, `${directory}/database.dump`)
} finally {
  compose('exec', '-T', 'db', 'rm', '-f', dump)
}
// The files are taken from where the application runs: its container, or the folders of a local API.
const inContainer = read('docker', ['compose', 'ps', '-q', 'app']) !== ''
const folders = {
  media: process.env.Media__RootPath,
  keys: process.env.DataProtection__KeyPath,
}
for (const [name, folder] of Object.entries(folders)) {
  if (inContainer) compose('cp', `app:/app/data/${name}`, `${directory}/${name}`)
  else if (existsSync(folder)) cpSync(folder, `${directory}/${name}`, { recursive: true })
  else console.warn(`Not in this backup: there is no ${name} folder at ${folder}.`)
}
console.log(
  `Backup of the database and the files of ${inContainer ? 'the app container' : 'the local API'} created at ${directory}. Keep it access-restricted and copy it to encrypted storage outside this machine.`,
)
