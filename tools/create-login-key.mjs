// Creates the secret key that signs logins and saves it in your user profile, outside the project.
// The key is never shown. Run it once per computer, in your own terminal:
//   node tools/create-login-key.mjs
import { randomBytes } from 'node:crypto'
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const project = fileURLToPath(new URL('../src/IBT.API', import.meta.url))

function secrets(args, input) {
  const run = spawnSync('dotnet', ['user-secrets', ...args, '--project', project], { input, encoding: 'utf8' })
  if (run.error || run.status !== 0) {
    // Do not print the output: it could contain the key.
    console.error('Could not reach the .NET secret store. Is the .NET 8 SDK installed?')
    process.exit(1)
  }
  return run.stdout
}

const current = secrets(['list']).match(/^Jwt:Secret = (.*)$/m)
if (current && current[1].trim().length >= 32) {
  console.log('A login key already exists. Nothing was changed.')
} else {
  // Sent through standard input, so the key does not appear in the command line either.
  secrets(['set'], JSON.stringify({ 'Jwt:Secret': randomBytes(48).toString('base64') }))
  console.log('Login key created. You can start the API now.')
}
