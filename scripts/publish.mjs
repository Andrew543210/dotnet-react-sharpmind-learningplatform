import { cpSync } from 'node:fs'
import { enterRoot, run } from './process.mjs'

enterRoot()
const output = 'data/publish'
run('npm', ['run', 'build', '--prefix', 'web'])
run('dotnet', ['restore', '--locked-mode'])
run('dotnet', ['publish', 'src/SharpMind.Api', '-c', 'Release', '--no-restore', '-o', output])
cpSync('web/dist', `${output}/wwwroot`, { recursive: true })
console.log(
  `Published API and React assets to ignored ${output}. Configure HTTPS, database, media and key paths before deployment.`,
)
