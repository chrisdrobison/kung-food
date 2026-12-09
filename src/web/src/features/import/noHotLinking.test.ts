import { describe, expect, it } from 'vitest'

// The page's image address is read from the draft and never used by the web app: its photo is shown from our own copy.
const sources = import.meta.glob(['/src/**/*.vue', '/src/**/*.ts', '!/src/**/*.test.ts', '!/src/api/generated/**'], {
  query: '?raw',
  import: 'default',
  eager: true,
}) as Record<string, string>

const usesImageUrl = (files: Record<string, string>) => Object.keys(files).filter((file) => /\bimageUrl\b/.test(files[file]!))

describe('the draft image address', () => {
  it('is not used anywhere in the web app, so a page image is never hot-linked', () => {
    expect(Object.keys(sources).length).toBeGreaterThan(50)
    expect(usesImageUrl(sources)).toEqual([])
  })

  it('would be caught if a component used it as an image source', () => {
    const offender = { '/src/features/import/Bad.vue': '<img :src="detail.draft.imageUrl" />' }
    expect(usesImageUrl(offender)).toEqual(['/src/features/import/Bad.vue'])
  })
})
