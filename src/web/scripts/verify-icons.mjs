import { problemsInProject } from './icons-lib.mjs'

const problems = await problemsInProject()
for (const p of problems) console.error(`FAIL ${p}`)
if (problems.length === 0) console.log('ok   every icon is bundled')
process.exit(problems.length ? 1 : 0)
