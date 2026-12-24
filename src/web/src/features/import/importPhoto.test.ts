import { describe, expect, it } from 'vitest'
import type { ImportDetail } from '@/api'
import { getImportPhotoFacts, getKeepPhotoChoice } from './importPhoto'

const makeDetail = (image?: ImportDetail['image']): ImportDetail => ({
  id: 'import-1',
  url: 'https://recipes.example/pie',
  state: 'Drafted',
  startedBy: 'account',
  startedAt: '2026-12-08T10:00:00Z',
  failure: null,
  snapshot: null,
  draft: null,
  duplicates: [],
  ...(image === undefined ? {} : { image }),
})

const kept = { state: 'Kept', width: 1200, height: 800, version: 'v 1', failureReason: null } as const
const fetching = { state: 'Fetching', width: 0, height: 0, version: '', failureReason: null } as const
const failed = { state: 'Failed', width: 0, height: 0, version: '', failureReason: 'Too small.' } as const

describe('what the review shows of the page photo', () => {
  it('is nothing when the import has no photo or the household is not known yet', () => {
    expect(getImportPhotoFacts(null, 'house', false)).toBeNull()
    expect(getImportPhotoFacts(makeDetail(), 'house', false)).toBeNull()
    expect(getImportPhotoFacts(makeDetail(kept), null, false)).toBeNull()
  })

  it('is our own preview address with the version token, never any other address', () => {
    expect(getImportPhotoFacts(makeDetail(kept), 'house', false)).toEqual({
      state: 'kept',
      width: 1200,
      height: 800,
      src: '/api/households/house/imports/import-1/image?v=v%201',
    })
  })

  it('is a wait while the photo is being copied and a failure once the wait was given up', () => {
    expect(getImportPhotoFacts(makeDetail(fetching), 'house', true)?.state).toBe('fetching')
    expect(getImportPhotoFacts(makeDetail(fetching), 'house', false)).toEqual({ state: 'failed', width: 0, height: 0, src: null })
  })

  it('is a quiet failure when no copy was kept', () => {
    expect(getImportPhotoFacts(makeDetail(failed), 'house', false)).toEqual({ state: 'failed', width: 0, height: 0, src: null })
  })
})

describe('what to send as keepPhoto', () => {
  it('is the choice for a photo the member can see, false for one they cannot and nothing when there is none', () => {
    expect(getKeepPhotoChoice(makeDetail(kept), true)).toBe(true)
    expect(getKeepPhotoChoice(makeDetail(kept), false)).toBe(false)
    expect(getKeepPhotoChoice(makeDetail(fetching), true)).toBe(false)
    expect(getKeepPhotoChoice(makeDetail(failed), true)).toBe(false)
    expect(getKeepPhotoChoice(makeDetail(), true)).toBeUndefined()
    expect(getKeepPhotoChoice(null, true)).toBeUndefined()
  })
})
