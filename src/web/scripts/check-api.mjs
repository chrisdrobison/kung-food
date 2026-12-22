import { execFileSync } from 'node:child_process'
import { mkdtempSync, readFileSync, readdirSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

const committed = 'src/api/generated'
const fresh = mkdtempSync(join(tmpdir(), 'kf-api-'))

function listFiles(root) {
  return readdirSync(root, { recursive: true, withFileTypes: true })
    .filter((e) => e.isFile())
    .map((e) => join(e.parentPath, e.name).slice(root.length + 1))
    .sort()
}

try {
  execFileSync('npx', ['openapi-ts', '-o', fresh], { stdio: 'ignore' })
  const want = listFiles(fresh)
  const have = listFiles(committed)
  const stale = [...new Set([...want, ...have])].filter(
    (f) => !want.includes(f) || !have.includes(f) || readFileSync(join(fresh, f), 'utf8') !== readFileSync(join(committed, f), 'utf8'),
  )
  if (stale.length > 0) {
    console.error(`The generated API client is stale against openapi.json: ${stale.join(', ')}`)
    console.error('Run `npm run generate:api` and commit the result.')
    process.exit(1)
  }
  console.log('ok   generated API client matches openapi.json')
} finally {
  rmSync(fresh, { recursive: true, force: true })
}
