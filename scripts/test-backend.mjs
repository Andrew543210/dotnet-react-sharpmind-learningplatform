import { existsSync } from 'node:fs'
import { enterRoot, run } from './process.mjs'

enterRoot()
if (existsSync('.env')) process.loadEnvFile('.env')
process.env.SHARPMIND_TEST_CONNECTION ??= process.env.ConnectionStrings__Database
if (!process.env.SHARPMIND_TEST_CONNECTION)
  throw new Error('Set SHARPMIND_TEST_CONNECTION or run local setup first.')
run('dotnet', ['test', '--no-restore', ...process.argv.slice(2)])
