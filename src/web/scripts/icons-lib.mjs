import { readdirSync, readFileSync } from 'node:fs'
import { join } from 'node:path'
import { loadConfigFromFile } from 'vite'

export const root = new URL('../', import.meta.url).pathname

const load = (plugin, id) => (plugin.load.handler ?? plugin.load).call({}, id)

export const toName = (icon) => {
  const id = icon.replace(/^i[-:]/, '')
  const at = id.includes(':') ? id.indexOf(':') : id.indexOf('-')
  return at > 0 ? `${id.slice(0, at)}:${id.slice(at + 1)}` : id
}

/** Reads what Nuxt UI will bundle and the default icons it expects to find. */
export async function inspectPlugins(plugins) {
  const flat = plugins.flat(Infinity).filter(Boolean)
  const iconsPlugin = flat.find((p) => p.name === 'nuxt:ui:icons')
  const configPlugin = flat.find((p) => p.name === 'nuxt:ui:app-config')
  if (!iconsPlugin || !configPlugin) {
    throw new Error('Nuxt UI plugins "nuxt:ui:icons" and "nuxt:ui:app-config" not found; update scripts/icons-lib.mjs for this Nuxt UI version')
  }
  await iconsPlugin.configResolved?.({ root, command: 'build' })

  const bundleCode = String(await load(iconsPlugin, 'virtual:nuxt-ui-icons'))
  const literal = /JSON\.parse\(("(?:[^"\\]|\\.)*")\)/.exec(bundleCode)?.[1]
  const collections = literal ? JSON.parse(JSON.parse(literal)) : []
  const bundled = new Set(
    collections.flatMap((c) => Object.keys(c.icons).map((name) => `${c.prefix}:${name}`)),
  )

  const configCode = String(await load(configPlugin, 'virtual:nuxt-ui-app-config'))
  const appConfig = JSON.parse(configCode.replace(/^\s*export default\s*/, '').trim())
  const defaults = Object.entries(appConfig.ui?.icons ?? {})
    .filter(([, icon]) => typeof icon === 'string')
    .map(([slot, icon]) => ({ slot, name: toName(icon) }))

  return { bundled, defaults }
}

export async function loadRealPlugins() {
  const loaded = await loadConfigFromFile({ command: 'build', mode: 'production' }, undefined, root)
  if (!loaded) throw new Error('vite.config.ts not found')
  return loaded.config.plugins
}

export const findMissingDefaults = ({ bundled, defaults }) =>
  defaults.filter((d) => !bundled.has(d.name))

const iconPattern = /(?<![\w-])(?:i-)?lucide[:-][a-z0-9]+(?:-[a-z0-9]+)*(?![\w-])/g

export function findUnbundledReferences(text, bundled) {
  return [...text.matchAll(iconPattern)].map((m) => toName(m[0])).filter((n) => !bundled.has(n))
}

export function listSourceFiles(dir = join(root, 'src')) {
  return readdirSync(dir, { withFileTypes: true }).flatMap((e) =>
    e.isDirectory()
      ? listSourceFiles(join(dir, e.name))
      : /\.(vue|ts)$/.test(e.name)
        ? [join(dir, e.name)]
        : [],
  )
}

export async function findProjectProblems() {
  const problems = []
  let result
  try {
    result = await inspectPlugins(await loadRealPlugins())
  } catch (e) {
    return [`Nuxt UI could not bundle the icons in src/ui/icons.ts: ${e.message}`]
  }
  for (const d of findMissingDefaults(result)) {
    problems.push(`Nuxt UI default icon "${d.slot}" is ${d.name}, which is not bundled`)
  }
  for (const file of listSourceFiles()) {
    for (const name of findUnbundledReferences(readFileSync(file, 'utf8'), result.bundled)) {
      problems.push(`${file.slice(root.length)} uses ${name}, which is not bundled`)
    }
  }
  return problems
}
