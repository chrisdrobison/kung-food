import type { CookbookActivityEntryItem } from './cookbookActivitySource'

export const newWord = 'New'

export const nothingYet = 'Nothing yet.'

export const newCountText = (count: number) => `${count} new`

export const phoneLineText = (count: number) => `${count} new in shared cookbooks`

export const tabName = (label: string, count: number) => `${label}, ${count} new in cookbooks`

export const navName = (label: string, count: number) => `${label}, ${count} new`

export const verb = (kind: CookbookActivityEntryItem['kind']) =>
  ({ Added: 'added', Changed: 'changed', Commented: 'commented on' })[kind]
