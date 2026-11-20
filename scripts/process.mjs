import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

// Every script works from the repository root, wherever it is started.
export const enterRoot = () => process.chdir(fileURLToPath(new URL('..', import.meta.url)))

// npm is a script on Windows and starts only through a shell.
const shellFor = (command) => process.platform === 'win32' && command === 'npm'

export function run(command, args, options = {}) {
  const result = spawnSync(command, args, {
    stdio: 'inherit',
    shell: shellFor(command),
    ...options,
  })
  if (result.error) throw result.error
  if (result.status !== 0) throw new Error(`${command} ${args[0]} failed.`)
}

export function read(command, args) {
  const result = spawnSync(command, args, { encoding: 'utf8', shell: shellFor(command) })
  if (result.error) throw result.error
  return result.stdout.trim()
}

export const compose = (...args) => run('docker', ['compose', ...args])
