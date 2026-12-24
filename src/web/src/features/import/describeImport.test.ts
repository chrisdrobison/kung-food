import { describe, expect, it } from 'vitest'
import type { ImportFailureCode, ImportListItem } from '@/api'
import { describeImport } from './describeImport'

const make = (over: Partial<ImportListItem> = {}): ImportListItem => ({
  id: 'a',
  kind: 'File',
  state: 'Drafted',
  name: 'Cornbread',
  startedAt: '2026-12-09T10:00:00Z',
  failure: null,
  parentId: null,
  partIndex: null,
  recipeId: null,
  fileName: null,
  linesToCheck: null,
  recipesFound: null,
  recipesLeft: null,
  ...over,
})
const failed = (kind: ImportListItem['kind'], code: ImportFailureCode) => make({ kind, state: 'Failed', failure: { code, message: 'The server says why.' } })

describe('the kind of an import', () => {
  it.each([
    [{ kind: 'File', fileName: 'card.jpeg' }, 'A photo', 'lucide:camera'],
    [{ kind: 'File', fileName: 'card.HEIC' }, 'A photo', 'lucide:camera'],
    [{ kind: 'File', fileName: 'book.pdf' }, 'A file', 'lucide:file-text'],
    [{ kind: 'Url' }, 'A web page', 'lucide:link'],
    [{ kind: 'Text' }, 'Pasted text', 'lucide:clipboard-paste'],
  ] as const)('is said for %j', (over, kind, icon) => {
    expect(describeImport(make(over))).toMatchObject({ kind, icon })
  })
})

describe('the name of an import', () => {
  it('shows an address without its scheme, www and query', () => {
    const item = make({ kind: 'Url', name: 'https://www.chefsclub.example/lamb-ragu?utm_source=news' })

    expect(describeImport(item).name).toBe('chefsclub.example/lamb-ragu')
  })

  it('keeps a title that is not an address', () => {
    expect(describeImport(make({ name: 'Why? Because pie' })).name).toBe('Why? Because pie')
  })
})

describe('what a row says', () => {
  it.each([
    [{ state: 'Queued' }, 'Being read', 'muted', undefined],
    [{ state: 'Fetched' }, 'Being read', 'muted', undefined],
    [{ linesToCheck: 3 }, '3 lines to check', 'good', 'check'],
    [{ linesToCheck: 1 }, '1 line to check', 'good', 'check'],
    [{ linesToCheck: 0 }, 'Ready to check', 'good', 'check'],
    [{ state: 'NeedsChoice', recipesFound: 3, recipesLeft: 3 }, '3 recipes in it', 'good', 'choose'],
    [{ state: 'NeedsChoice', recipesFound: 3, recipesLeft: 2 }, '2 more recipes in it', 'good', 'choose'],
    [{ state: 'NeedsChoice', recipesFound: 3, recipesLeft: 1 }, '1 more recipe in it', 'good', 'choose'],
    [{ state: 'NeedsChoice', recipesFound: 1, recipesLeft: 1 }, '1 recipe in it', 'good', 'choose'],
    [{ state: 'NeedsChoice', recipesFound: 3, recipesLeft: 0 }, 'All recipes chosen', 'good', 'choose'],
    [{ state: 'NeedsChoice' }, 'Several recipes in it', 'good', 'choose'],
    [{ state: 'Saved' }, 'Saved as a recipe', 'muted', undefined],
  ] as const)('for %j', (over, status, tone, action) => {
    expect(describeImport(make(over))).toMatchObject({ status, tone, action })
  })

  it.each([
    ['BadStatus', "That site didn't give us the page."],
    ['Unreachable', 'That site could not be reached.'],
    ['TimedOut', 'That site took too long.'],
    ['NothingReadable', 'No recipe found on that page.'],
    ['TooLarge', 'The server says why.'],
  ] as const)('for a web page that failed with %s', (code, status) => {
    expect(describeImport(failed('Url', code))).toMatchObject({ status, tone: 'bad', action: 'paste' })
  })

  it.each([
    ['Text', 'paste'],
    ['File', 'chooseAnother'],
  ] as const)('gives the server sentence for %s that failed', (kind, action) => {
    expect(describeImport(failed(kind, 'NothingReadable'))).toMatchObject({ status: 'The server says why.', tone: 'bad', action })
  })

  it('gives a chosen recipe that failed no button', () => {
    expect(describeImport(failed('File', 'NothingReadable'), true).action).toBeUndefined()
  })
})
