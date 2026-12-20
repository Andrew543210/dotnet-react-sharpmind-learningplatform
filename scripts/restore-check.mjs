import { randomBytes } from 'node:crypto'
import { existsSync } from 'node:fs'
import { resolve } from 'node:path'
import { compose, enterRoot } from './process.mjs'

const [archive] = process.argv.slice(2)
const source = archive && resolve(archive)
if (!source || !existsSync(source))
  throw new Error('Usage: node scripts/restore-check.mjs path/to/database.dump')
enterRoot()

const name = `sharpmind_restore_${randomBytes(8).toString('hex')}`
const temp = `/tmp/${name}.dump`
const inDb = (...args) => compose('exec', '-T', 'db', ...args)
const counts = ['Courses', 'Certificates', 'CourseMedia']
  .map((table) => `SELECT COUNT(*) AS "${table}" FROM "${table}";`)
  .join(' ')

compose('cp', source, `db:${temp}`)
inDb('createdb', '-U', 'sharpmind', name)
try {
  inDb('pg_restore', '--no-owner', '-U', 'sharpmind', '-d', name, temp)
  inDb('psql', '-U', 'sharpmind', '-d', name, '-v', 'ON_ERROR_STOP=1', '-c', counts)
  console.log(
    'Database archive restored successfully into an isolated check database. Also inspect media files and exercise the restored app before relying on a production recovery plan.',
  )
} finally {
  inDb('dropdb', '-U', 'sharpmind', name)
  inDb('rm', '-f', temp)
}
