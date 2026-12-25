import { beforeEach, describe, expect, it } from 'vitest'
import { h } from 'vue'
import { mountApp } from '@/test/mountApp'
import ImportSourcePanel from './ImportSourcePanel.vue'

const draft = {
  method: 'DocumentText',
  title: 'Stew',
  notes: [],
  aiFilled: {},
  ingredientGroups: [],
  stepGroups: [],
  completeness: { hasName: true, hasIngredients: true, hasSteps: true, hasImage: false },
} as never

beforeEach(() => {
  document.body.innerHTML = ''
})

describe('the file panel of an import from Google Drive', () => {
  it('says the file came from Google Drive', () => {
    const page = mountApp(() => h(ImportSourcePanel, { draft, importId: 'abc', sourceUrl: '', pastedText: 'text', fileName: 'Stew.docx', driveFileId: 'abc' }))

    expect(page.root.querySelector('[data-source-drive]')!.textContent).toBe('From Google Drive')
  })

  it('says nothing of Drive for an uploaded file', () => {
    const page = mountApp(() => h(ImportSourcePanel, { draft, importId: 'abc', sourceUrl: '', pastedText: 'text', fileName: 'Stew.pdf' }))

    expect(page.root.querySelector('[data-source-drive]')).toBeNull()
  })
})
