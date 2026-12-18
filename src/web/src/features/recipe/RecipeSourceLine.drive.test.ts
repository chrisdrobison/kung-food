import { beforeEach, describe, expect, it } from 'vitest'
import { h } from 'vue'
import { soup } from '@/test/recipeFakes'
import { mountApp } from '@/test/mountApp'
import RecipeSourceLine from './RecipeSourceLine.vue'
import { recipeFromApi } from './recipeFromApi'

const provenance = {
  importId: 'i1',
  importedAt: '2026-12-09T00:00:00Z',
  parserVersion: 1,
  method: 'DocumentText' as const,
  sourceUrl: null,
  kind: 'File' as const,
  fileName: 'Family cookbook.docx',
}

beforeEach(() => {
  document.body.innerHTML = ''
})

describe('a recipe imported from Google Drive', () => {
  it('keeps the Drive file in its source', () => {
    const recipe = recipeFromApi({ ...soup, provenance: { ...provenance, driveFileId: 'abc_1-2' } })

    expect(recipe.source).toEqual({ kind: 'file', fileName: 'Family cookbook.docx', driveFileId: 'abc_1-2' })
  })

  it('says where it came from and links to the file in Drive', () => {
    const source = recipeFromApi({ ...soup, provenance: { ...provenance, driveFileId: 'a b&c' } }).source
    const page = mountApp(() => h(RecipeSourceLine, { source }))

    const line = page.root.querySelector('[data-recipe-source]')!
    expect(line.textContent?.replace(/\s+/g, ' ')).toContain('Imported from Google Drive: Family cookbook.docx')
    const link = line.querySelector<HTMLAnchorElement>('a')!
    expect(link.textContent).toContain('Open in Drive')
    expect(link.getAttribute('href')).toBe('https://drive.google.com/open?id=a%20b%26c')
  })

  it('names nothing for a file that did not come from Drive', () => {
    const source = recipeFromApi({ ...soup, provenance }).source
    const page = mountApp(() => h(RecipeSourceLine, { source }))

    expect(page.root.querySelector('[data-recipe-source]')).toBeNull()
  })
})
