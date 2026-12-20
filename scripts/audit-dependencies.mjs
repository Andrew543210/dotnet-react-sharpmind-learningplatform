import { enterRoot, read } from './process.mjs'

enterRoot()
function audit(scope, ...args) {
  // npm audit exits with an error when it finds something, so the report decides and not the exit code.
  const command = ['audit', '--json', '--prefix', 'web', ...args]
  const report = JSON.parse(read('npm', command, { anyStatus: true }))
  if (report.error) throw new Error(report.error.summary ?? 'Dependency audit unavailable.')
  const packages = Object.keys(report.vulnerabilities ?? {})
  if (packages.length)
    throw new Error(`${scope} dependency advisories require review: ${packages.join(', ')}`)
}
audit('Production', '--omit=dev')
audit('Development')
console.log('npm audit: no reported advisories in production or development dependencies.')
