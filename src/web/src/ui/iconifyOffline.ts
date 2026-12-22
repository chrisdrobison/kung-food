import { addIcon as addStoredIcon } from '@iconify/vue/offline'

export { Icon, addCollection } from '@iconify/vue/offline'

const loaded = new Set<string>()
const toDashedName = (name: string) => name.replace(':', '-')

export function addIcon(name: string, data: Parameters<typeof addStoredIcon>[1]) {
  addStoredIcon(name, data)
  addStoredIcon(toDashedName(name), data)
  loaded.add(toDashedName(name))
}

export const iconLoaded = (name: string) => loaded.has(toDashedName(name))
