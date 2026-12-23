import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { readText } from '@/test/queries'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const recipePath = `GET /api/households/${householdId}/recipes/${soupId}`
const mounted: { stop: () => void; unmount: () => void }[] = []

async function open(detail: RecipeDetail, width = 1120, recipe: () => Response = () => Response.json(detail)) {
  stubViewport(width + 240)
  stubContainerWidth(width)
  const app = await mountRoutedApp(
    `/recipes/${soupId}`,
    { 'GET /api/auth/me': () => Response.json(cook), 'GET /api/households': () => Response.json([household]), [recipePath]: recipe },
    true,
  )
  mounted.push(app)
  await vi.waitFor(() => expect(app.root.querySelector('[data-recipe-header]')).not.toBeNull())
  return app
}

const makeCooked = (lastNote: { text: string; cookedOn: string } | null): RecipeDetail =>
  ({ ...soup, cookLog: { lastCookedOn: '2026-12-17', timesCooked: 4, verdicts: [], lastNote } }) as RecipeDetail

beforeEach(async () => {
  vi.useFakeTimers({ toFake: ['Date'], now: new Date('2026-12-23T12:00:00') })
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted.splice(0).forEach((app) => {
    app.stop()
    app.unmount()
  })
  vi.useRealTimers()
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the note from a cook, above the steps', () => {
  it.each([
    { cookedOn: '2026-12-17', heading: 'Note from last time' },
    { cookedOn: '2026-11-08', heading: 'Note from 8 November' },
    { cookedOn: '2025-11-08', heading: 'Note from 8 November 2025' },
  ])('is headed $heading for a note of $cookedOn', async ({ cookedOn, heading }) => {
    const app = await open(makeCooked({ text: 'Half the chilli flakes.', cookedOn }))

    const note = app.root.querySelector('[data-panel="method"] [data-last-note]')!
    expect([...note.querySelectorAll('p')].map((line) => readText(line))).toEqual([heading, 'Half the chilli flakes.'])
  })

  it('is absent when no cook has a note', async () => {
    const app = await open(makeCooked(null))

    expect(app.root.querySelector('[data-last-note]')).toBeNull()
  })

  it('stands once, above the tabs, on a narrow page', async () => {
    const app = await open(makeCooked({ text: 'Half the chilli flakes.', cookedOn: '2026-12-17' }), 360)

    const notes = app.root.querySelectorAll('[data-last-note]')
    expect(notes).toHaveLength(1)
    expect(notes[0]!.compareDocumentPosition(app.root.querySelector('[role="tablist"]')!) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('is still there on the copy kept on the device', async () => {
    const detail = makeCooked({ text: 'Half the chilli flakes.', cookedOn: '2026-12-17' })
    const first = await open(detail)
    mounted.splice(mounted.indexOf(first), 1)
    first.stop()
    first.unmount()

    const offline = await open(detail, 1120, () => {
      throw new TypeError('Failed to fetch')
    })

    expect(readText(offline.root.querySelector('[data-last-note]'))).toContain('Half the chilli flakes.')
  })
})
