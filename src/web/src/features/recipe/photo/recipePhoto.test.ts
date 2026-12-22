import { describe, expect, it } from 'vitest'
import type { RecipePhotoDetail } from '@/api'
import { buildPhotoSources } from './recipePhoto'

const photo: RecipePhotoDetail = {
  state: 'Ready',
  width: 1200,
  height: 800,
  placeholder: null,
  version: 'v 1',
  failureReason: null,
  variants: [
    { edge: 640, width: 640, height: 427 },
    { edge: 1200, width: 1200, height: 800 },
  ],
}

describe('photo addresses', () => {
  it('points at the household recipe', () => {
    const sources = buildPhotoSources({ householdId: 'h1', recipeId: 'r1' }, photo)!

    expect(sources.src).toBe('/api/households/h1/recipes/r1/photo/1200.webp?v=v%201')
    expect(sources.avif).toBe(
      '/api/households/h1/recipes/r1/photo/640.avif?v=v%201 640w, /api/households/h1/recipes/r1/photo/1200.avif?v=v%201 1200w',
    )
  })

  it('points at the shared cookbook when the recipe is read through one', () => {
    const sources = buildPhotoSources({ householdId: 'h1', recipeId: 'r1', cookbookId: 'c1' }, photo)!

    expect(sources.src).toBe('/api/households/h1/shared-cookbooks/c1/recipes/r1/photo/1200.webp?v=v%201')
    expect(sources.webp).toContain('/api/households/h1/shared-cookbooks/c1/recipes/r1/photo/640.webp?v=v%201 640w')
  })
})
