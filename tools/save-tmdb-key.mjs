// Saves your TMDb key in your user profile, outside the project. Run it in your own terminal:
//   node tools/save-tmdb-key.mjs
// Paste the key when it asks. Only dots are shown. It is checked with TMDb before it is saved.
import { spawnSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'

const project = fileURLToPath(new URL('../src/IBT.API', import.meta.url))

function stop(message) { console.error(message); process.exit(1) }

// Reads one line without showing it
function askHidden(question) {
  if (!process.stdin.isTTY) stop('Run this in a normal terminal window, so the key can be typed without showing it.')
  return new Promise(resolve => {
    let text = ''
    process.stdout.write(question)
    process.stdin.setRawMode(true).setEncoding('utf8').resume()
    process.stdin.on('data', function read(chunk) {
      // Terminals can wrap pasted text in these markers
      for (const c of chunk.replace(/\x1b\[20[01]~/g, '')) {
        if (c === '\x03') { process.stdout.write('\n'); stop('Cancelled. Nothing was saved.') }
        if (c === '\r' || c === '\n') {
          process.stdin.off('data', read).setRawMode(false).pause()
          process.stdout.write('\n')
          return resolve(text.trim())
        }
        if (c === '\b' || c === '\x7f') { if (text) { text = text.slice(0, -1); process.stdout.write('\b \b') } }
        else if (c >= ' ') { text += c; process.stdout.write('•') }
      }
    })
  })
}

const key = await askHidden('Paste your TMDb key and press Enter: ')
if (!/^[\w.-]{20,}$/.test(key)) stop('That does not look like a TMDb key. Nothing was saved.')

// The same rule as in PosterService.cs: long keys are "read access tokens", short ones API keys
let status
try {
  const long = key.length > 40
  const answer = await fetch('https://api.themoviedb.org/3/configuration' + (long ? '' : `?api_key=${key}`),
    { headers: long ? { Authorization: `Bearer ${key}` } : {}, signal: AbortSignal.timeout(15000) })
  status = answer.status
} catch { stop('TMDb cannot be reached. Check your internet connection. Nothing was saved.') }
if (status === 401) stop('TMDb does not accept this key. Nothing was saved.')
if (status !== 200) stop(`TMDb answered with error ${status}. Try again later. Nothing was saved.`)

// Sent through standard input, so the key does not appear in the command line. Output is not shown for the same reason.
const run = spawnSync('dotnet', ['user-secrets', 'set', '--project', project],
  { input: JSON.stringify({ 'Tmdb:ApiKey': key }), encoding: 'utf8' })
if (run.error || run.status !== 0) stop('Could not reach the .NET secret store. Is the .NET 8 SDK installed?')
console.log('TMDb accepts the key, and it is saved. Restart the API to see the posters.')
