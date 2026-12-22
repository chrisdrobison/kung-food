import { spawnSync } from 'node:child_process'
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs'
import { join } from 'node:path'
import ui from '@nuxt/ui/vite'
import {
  inspectPlugins,
  loadRealPlugins,
  findMissingDefaults,
  findProjectProblems,
  root,
  findUnbundledReferences,
} from './icons-lib.mjs'

let failed = false
const check = (name, ok, detail = '') => {
  console.log(`${ok ? 'ok  ' : 'FAIL'} ${name}${ok || !detail ? '' : `: ${detail}`}`)
  if (!ok) failed = true
}

const problems = await findProjectProblems()
check('project: every icon in src/ and every Nuxt UI default icon is bundled', problems.length === 0, problems.join('; '))

const real = await inspectPlugins(await loadRealPlugins())
check('project: the bundle holds our icons and Nuxt UI defaults', real.bundled.size >= real.defaults.length && real.defaults.length > 0)

const quiet = { dts: false, colorMode: false, ui: { colors: { primary: 'green' } } }
const withOptions = (extra) => ui({ ...quiet, ...extra })

let threw = ''
try {
  await inspectPlugins(withOptions({ icon: { clientBundle: { icons: ['lucide:house', 'lucide:not-a-real-icon'] } } }))
} catch (e) {
  threw = e.message
}
check('bad input: a listed icon missing from the collection fails the bundle', /not-a-real-icon/.test(threw), threw || 'no error')

const badDefault = await inspectPlugins(withOptions({ ui: { icons: { close: 'i-lucide-not-a-real-icon' } } }))
check(
  'bad input: a Nuxt UI default icon that is not bundled is reported',
  findMissingDefaults(badDefault).some((d) => d.slot === 'close'),
)

check(
  'bad input: source naming an unbundled icon is reported',
  findUnbundledReferences('<UIcon name="i-lucide-not-a-real-icon" /> lucide:house', real.bundled).join() === 'lucide:not-a-real-icon',
)
check('good input: source naming a bundled icon passes', findUnbundledReferences('lucide:house i-lucide-info', real.bundled).length === 0)

const work = join(root, 'node_modules/.cache/check-icons')
rmSync(work, { recursive: true, force: true })
mkdirSync(work, { recursive: true })
const buildPage = (body) =>
  `<script setup lang="ts">\nimport AppIcon from '@/ui/AppIcon.vue'\nimport AppButton from '@/ui/AppButton.vue'\nimport AppAccordion from '@/ui/AppAccordion.vue'\n</script>\n<template>\n${body}\n</template>\n`
const runTypecheck = () =>
  spawnSync(process.execPath, [join(root, 'node_modules/vue-tsc/bin/vue-tsc.js'), '-p', join(work, 'tsconfig.json'), '--noEmit'], {
    encoding: 'utf8',
  })
const useConfig = (file) =>
  writeFileSync(
    join(work, 'tsconfig.json'),
    JSON.stringify({
      extends: '../../../tsconfig.json',
      compilerOptions: { noUnusedLocals: false },
      include: [],
      files: [file, '../../../src/env.d.ts'],
    }),
  )

writeFileSync(
  join(work, 'Bad.vue'),
  buildPage(
    [
      '<AppIcon name="lucide:not-a-real-icon" />',
      '<AppButton icon="lucide:not-a-real-icon" />',
      `<AppAccordion :items="[{ label: 'a', content: 'b', icon: 'lucide:not-a-real-icon' }]" />`,
    ].join('\n'),
  ),
)
writeFileSync(join(work, 'Good.vue'), buildPage('<AppIcon name="lucide:house" />\n<AppButton icon="lucide:info" />'))

useConfig('Bad.vue')
const bad = runTypecheck()
const hits = ((bad.stdout ?? '').match(/not-a-real-icon/g) ?? []).length
check('bad input: an unknown name on AppIcon, AppButton and AppAccordion fails the type check', bad.status !== 0 && hits >= 3, `exit ${bad.status}, ${hits} mentions`)

useConfig('Good.vue')
const good = runTypecheck()
check('good input: known names pass the type check', good.status === 0, (good.stdout ?? '') + (good.stderr ?? ''))
rmSync(work, { recursive: true, force: true })

const dist = join(root, 'dist')
if (!existsSync(join(dist, 'assets'))) {
  check('dist/assets exists (run npm run build first)', false)
} else {
  const listEveryFile = (dir) =>
    readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
      e.isDirectory() ? listEveryFile(join(dir, e.name)) : [join(dir, e.name)],
    )
  const files = listEveryFile(dist).filter((f) => /\.(js|css|html|map|json|webmanifest)$/.test(f))
  const text = files.map((f) => ({ f, t: readFileSync(f, 'utf8') }))
  const hosts = /api\d*\.iconify\.design|api\.simplesvg\.com|api\.unisvg\.com|simplesvg\.com|unisvg\.com|iconify\.design/i
  const offenders = text.filter(({ t }) => hosts.test(t)).map(({ f }) => f.slice(root.length))
  check('built files naming an icon service host', offenders.length === 0, offenders.join(', '))
  check('built JS carries the bundled icon data', text.some(({ f, t }) => f.endsWith('.js') && t.includes('"prefix":"lucide"')))
  const online = text.filter(({ f, t }) => f.endsWith('.js') && /\bloadIcons?\b|\baddAPIProvider\b|\bsetCustomIconLoader\b/.test(t))
  check('built JS has no Iconify API or loader code', online.length === 0, online.map(({ f }) => f.slice(root.length)).join(', '))
}

process.exit(failed ? 1 : 0)
