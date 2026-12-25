import type { CookbookActivityEntry } from './cookbookActivitySource'

export const newWord = 'New'

export const whatsNew = "What's new"

export const nothingYet = 'Nothing yet.'

export const formatNewCount = (count: number) => `${count} new`

export const formatPhoneLine = (count: number) => `${count} new in shared cookbooks`

export const formatTabAccessibleName = (label: string, count: number) => `${label}, ${count} new in cookbooks`

export const formatNavAccessibleName = (label: string, count: number) => `${label}, ${count} new`

export const describeActivityKind = (kind: CookbookActivityEntry['kind']) =>
  ({ Added: 'added', Changed: 'changed', Commented: 'commented on' })[kind]
