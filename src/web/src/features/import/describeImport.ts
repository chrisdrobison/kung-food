import type { ImportListItem } from '@/api'
import type { AppIconName } from '@/ui/icons'
import { isPhotoName } from './importBox'

export type ImportAction = 'check' | 'choose' | 'paste' | 'chooseAnother'

export interface ImportWords {
  name: string
  kind: 'A photo' | 'A file' | 'A web page' | 'Pasted text'
  icon: AppIconName
  status: string
  tone: 'muted' | 'good' | 'bad'
  action?: ImportAction
}

const webFailures: Partial<Record<string, string>> = {
  BadStatus: "That site didn't give us the page.",
  Unreachable: 'That site could not be reached.',
  TimedOut: 'That site took too long.',
  NothingReadable: 'No recipe found on that page.',
}

function describeKind(item: ImportListItem): Pick<ImportWords, 'kind' | 'icon'> {
  if (item.kind === 'Url') return { kind: 'A web page', icon: 'lucide:link' }
  if (item.kind === 'Text') return { kind: 'Pasted text', icon: 'lucide:clipboard-paste' }
  return isPhotoName(item.fileName ?? '') ? { kind: 'A photo', icon: 'lucide:camera' } : { kind: 'A file', icon: 'lucide:file-text' }
}

/** An import's name, with a web address shortened to what tells it apart. */
export const formatImportName = (name: string) =>
  /^https?:\/\/\S+$/i.test(name) ? name.replace(/^https?:\/\/(www\.)?/i, '').replace(/\?.*$/, '') : name

const countRecipes = (count: number) => (count === 1 ? '1 recipe' : `${count} recipes`)

function describeChoice(item: ImportListItem): string {
  const found = item.recipesFound == null ? null : Number(item.recipesFound)
  const left = Number(item.recipesLeft)
  if (found === null) return 'Several recipes in it'
  if (left === 0) return 'All recipes chosen'
  return left < found ? `${left} more ${left === 1 ? 'recipe' : 'recipes'} in it` : `${countRecipes(found)} in it`
}

function describeState(item: ImportListItem): Pick<ImportWords, 'status' | 'tone' | 'action'> {
  switch (item.state) {
    case 'Queued':
    case 'Fetched':
      return { status: 'Being read', tone: 'muted' }
    case 'Drafted': {
      const lines = Number(item.linesToCheck ?? 0)
      return { status: lines === 0 ? 'Ready to check' : `${lines} ${lines === 1 ? 'line' : 'lines'} to check`, tone: 'good', action: 'check' }
    }
    case 'NeedsChoice':
      return { status: describeChoice(item), tone: 'good', action: 'choose' }
    case 'Failed': {
      const reason = item.failure?.message ?? 'It did not work.'
      if (item.kind === 'Url') return { status: webFailures[item.failure?.code ?? ''] ?? reason, tone: 'bad', action: 'paste' }
      return { status: reason, tone: 'bad', action: item.kind === 'Text' ? 'paste' : 'chooseAnother' }
    }
    case 'Saved':
      return { status: 'Saved as a recipe', tone: 'muted' }
    default:
      return { status: item.state, tone: 'muted' }
  }
}

/** What a row of the queue says about an import, and which button it has; a chosen recipe that failed has none. */
export function describeImport(item: ImportListItem, nested = false): ImportWords {
  const state = describeState(item)
  return {
    name: formatImportName(item.name),
    ...describeKind(item),
    ...state,
    action: nested && item.state === 'Failed' ? undefined : state.action,
  }
}
