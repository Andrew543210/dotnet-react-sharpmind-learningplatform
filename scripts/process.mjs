import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

// A script that calls it works from the repository root, wherever it is started.
export const enterRoot = () => process.chdir(fileURLToPath(new URL('..', import.meta.url)))

// npm is a script on Windows and starts only through a shell, which takes the whole command as one line.
const start = (command, args, options) =>
  process.platform === 'win32' && command === 'npm'
    ? spawnSync([command, ...args].join(' '), { ...options, shell: true })
    : spawnSync(command, args, options)

export function run(command, args, options = {}) {
  const result = start(command, args, { stdio: 'inherit', ...options })
  if (result.error) throw result.error
  if (result.status !== 0) throw new Error(`${command} ${args[0]} failed.`)
}

// "anyStatus" is for commands that report what they found with their exit code.
export function read(command, args, { anyStatus = false } = {}) {
  const result = start(command, args, { encoding: 'utf8' })
  if (result.error) throw result.error
  if (result.status !== 0 && !anyStatus)
    throw new Error(`${command} ${args[0]} failed: ${result.stderr.trim()}`)
  return result.stdout.trim()
}

export const compose = (...args) => run('docker', ['compose', ...args])
