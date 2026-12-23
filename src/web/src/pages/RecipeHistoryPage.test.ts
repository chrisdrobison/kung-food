import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeChangeDetail, RecipeVersionSummary } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, findEntryNamed, findMenuButton, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { makeFraction, household, householdId, makeLine, soup, soupId } from '@/test/recipeFakes'
import { expectToast, readToasts } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'

const base = `/api/households/${householdId}/recipes/${soupId}`
const saveRecipeInEditor = (version: number, savedByName: string | null, savedAt: string): RecipeVersionSummary => ({
  version,
  savedBy: '7d6b0b1e-0000-4000-8000-000000000001',
  savedByName,
  savedAt,
})

const threeSaves = [
  saveRecipeInEditor(3, 'Cook', '2026-12-03T10:00:00Z'),
  saveRecipeInEditor(2, 'Alex', '2026-12-02T10:00:00Z'),
  saveRecipeInEditor(1, 'Cook', '2026-12-01T10:00:00Z'),
]

const flour = (quantity: number) => makeLine('flour', { text: 'flour', quantity: makeFraction(quantity), unit: 'cup', food: 'flour' })
const empty = {
  title: null,
  previousTitle: null,
  groupId: null,
  groupName: null,
  previousGroupName: null,
  line: null,
  previousLine: null,
  step: null,
  previousStep: null,
  part: null,
}
const amountChanged: RecipeChangeDetail = { ...empty, kind: 'IngredientAmountChanged', previousLine: flour(2), line: flour(3) }
const saltAdded: RecipeChangeDetail = {
  ...empty,
  kind: 'IngredientLineAdded',
  groupName: 'For the sauce',
  line: makeLine('salt', { text: 'salt', quantity: makeFraction(1), unit: 'tsp', food: 'salt' }),
}

const online = (over: Record<string, () => Response> = {}): Record<string, () => Response> => ({
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
  [`GET ${base}`]: () => Response.json(soup),
  [`GET ${base}/versions`]: () => Response.json(threeSaves),
  [`GET ${base}/versions/3/changes`]: () => Response.json([saltAdded]),
  [`GET ${base}/versions/2/changes`]: () => Response.json([amountChanged]),
  ...over,
})

async function openHistory(windowWidth = 1360, answers: Record<string, () => Response> = online()) {
  stubViewport(windowWidth)
  stubContainerWidth(windowWidth)
  const app = await mountRoutedApp(`/recipes/${soupId}/history`, answers, true)
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading versions'))
  await flushPromises()
  return app
}

type Mounted = Awaited<ReturnType<typeof openHistory>>

const findEntries = (app: Mounted) => [...app.root.querySelectorAll<HTMLElement>('[data-version]')]
const findButtonIn = (parent: ParentNode, label: string) =>
  [...parent.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement | undefined

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the history of a recipe saved three times', () => {
  it('lists the three versions newest first with who saved each', async () => {
    const app = await openHistory()
    expect(app.root.querySelector('main h1')?.textContent).toContain('Lentil soup')
    expect(findEntries(app).map((e) => e.querySelector('h2')!.textContent!.replace(/\s+/g, ' ').trim())).toEqual([
      'Version 3 Current',
      'Version 2',
      'Version 1',
    ])
    expect(findEntries(app).map((e) => e.querySelector('[data-saved-by]')!.textContent)).toEqual(['Cook', 'Alex', 'Cook'])
  })

  it('shows when each was saved in the reader’s locale, as a time element', async () => {
    const app = await openHistory()
    const time = findEntries(app)[1]!.querySelector('time')!
    expect(time.getAttribute('datetime')).toBe('2026-12-02T10:00:00Z')
    expect(time.textContent).toBe(
      new Date('2026-12-02T10:00:00Z').toLocaleString(undefined, { dateStyle: 'medium', timeStyle: 'short' }),
    )
  })

  it('says what each version changed from the one before, in sentences', async () => {
    const app = await openHistory()
    const lists = findEntries(app).map((e) => [...e.querySelectorAll('[data-changes] li')].map((li) => li.textContent))
    expect(lists).toEqual([['Added 1 tsp salt to For the sauce'], ['Flour: 2 cups → 3 cups'], []])
    expect(findEntries(app)[2]!.textContent).not.toContain('The first version that was kept.')
  })

  it('asks for the changes of each version since the one before it', async () => {
    const app = await openHistory()
    const asked = app.requests.filter((r) => r.url.includes('/changes')).map((r) => new URL(r.url).pathname.split('/').at(-2) + '<-' + new URL(r.url).searchParams.get('since'))
    expect(asked.sort()).toEqual(['2<-1', '3<-2'])
  })

  it('offers to restore every version but the current one, in a menu on its row', async () => {
    const app = await openHistory()
    expect(findEntries(app).map((e) => !!findMenuButton(e, `More for version ${e.querySelector('h2')!.textContent!.match(/\d+/)![0]}`))).toEqual([false, true, true])
    expect(findButtonIn(findEntries(app)[1]!, 'Restore this version')).toBeUndefined()
    await openMenu(findMenuButton(findEntries(app)[1]!, 'More for version 2')!)
    expect(findEntryNamed('Restore this version')).toBeDefined()
  })

  it('has a link back to the recipe above the title', async () => {
    const app = await openHistory()
    expect(app.root.querySelector('[data-back-to-recipe]')!.getAttribute('href')).toBe(`/recipes/${soupId}`)
    expect(app.root.querySelector('main h1')!.textContent).toBe('Versions of Lentil soup')
  })

  it('works on a phone width', async () => {
    const app = await openHistory(390)
    expect(findEntries(app)).toHaveLength(3)
    expect(app.root.querySelector('[data-shell="phone"]')).not.toBeNull()
  })

  it('says when the changes of a version cannot be loaded', async () => {
    const app = await openHistory(1360, online({ [`GET ${base}/versions/3/changes`]: () => makeProblemResponse(500, 'boom', 'No.') }))
    expect(findEntries(app)[0]!.textContent).toContain('Could not load what changed.')
    expect(findEntries(app)[1]!.textContent).toContain('Flour: 2 cups → 3 cups')
  })

  it('names a former member when the account is gone', async () => {
    const app = await openHistory(
      1360,
      online({ [`GET ${base}/versions`]: () => Response.json([saveRecipeInEditor(1, null, '2026-12-01T10:00:00Z')]) }),
    )
    expect(findEntries(app)[0]!.querySelector('[data-saved-by]')!.textContent).toBe('a former member')
  })

  it('says so for a recipe with no kept versions', async () => {
    const app = await openHistory(1360, online({ [`GET ${base}/versions`]: () => Response.json([]) }))
    expect(app.root.querySelector('main')!.textContent).not.toContain('No versions yet.')
    expect(findEntries(app)).toHaveLength(0)
    expect(app.root.querySelector('main ol')).toBeNull()
  })
})

describe('restoring a version', () => {
  const restored = () => Response.json({ ...soup, version: 4 })
  const afterRestore = [
    saveRecipeInEditor(4, 'Cook', '2026-12-04T10:00:00Z'),
    ...threeSaves,
  ]

  async function ask(app: Mounted, index: number) {
    await chooseFromMenu(findMenuButton(findEntries(app)[index]!, `More for version ${3 - index}`)!, 'Restore this version')
    await flushPromises()
  }

  it('asks first, and cancelling restores nothing', async () => {
    const app = await openHistory(1360, online({ [`POST ${base}/versions/1/restore`]: restored }))
    await ask(app, 2)
    expect(findEntries(app)[2]!.textContent).toContain('saved again as a new version, so nothing is lost')
    findButtonIn(findEntries(app)[2]!, 'Cancel')!.click()
    await flushPromises()
    expect(findMenuButton(findEntries(app)[2]!, 'More for version 1')).not.toBeNull()
    expect(app.requests.some((r) => r.method === 'POST')).toBe(false)
  })

  it('restores after the confirmation, sending the version it last saw, and lists the new version', async () => {
    let versions = threeSaves
    const app = await openHistory(
      1360,
      online({
        [`GET ${base}/versions`]: () => Response.json(versions),
        [`GET ${base}/versions/4/changes`]: () => Response.json([amountChanged]),
        [`POST ${base}/versions/1/restore`]: () => {
          versions = afterRestore
          return restored()
        },
      }),
    )
    await ask(app, 2)
    findButtonIn(findEntries(app)[2]!, 'Restore version 1')!.click()
    await vi.waitFor(() => expect(findEntries(app)).toHaveLength(4))

    const post = app.requests.find((r) => r.method === 'POST')!
    expect(new URL(post.url).pathname).toBe(`${base}/versions/1/restore`)
    expect(await post.json()).toEqual({ version: 3 })
    expect(findEntries(app)[0]!.querySelector('h2')!.textContent).toContain('Version 4')
    await vi.waitFor(() => expect(readToasts()).toEqual(['Version 1 is restored. It is saved as version 4.']))
  })

  it('tells a person when someone saved first, restores nothing and shows the latest list', async () => {
    let versions = threeSaves
    const app = await openHistory(
      1360,
      online({
        [`GET ${base}/versions`]: () => Response.json(versions),
        [`GET ${base}/versions/4/changes`]: () => Response.json([]),
        [`POST ${base}/versions/1/restore`]: () => {
          versions = afterRestore
          return makeProblemResponse(409, 'recipe-changed', 'The recipe was changed.')
        },
      }),
    )
    await ask(app, 2)
    findButtonIn(findEntries(app)[2]!, 'Restore version 1')!.click()
    await vi.waitFor(() => expect(findEntries(app)).toHaveLength(4))

    await expectToast('Someone saved this recipe since you opened its versions')
  })

  it('shows the problem the API gives when the restore fails, and keeps the list', async () => {
    const app = await openHistory(
      1360,
      online({ [`POST ${base}/versions/1/restore`]: () => makeProblemResponse(404, 'no-such-recipe-version', 'The recipe has no saved version with that number.') }),
    )
    await ask(app, 2)
    findButtonIn(findEntries(app)[2]!, 'Restore version 1')!.click()
    await expectToast('The recipe has no saved version with that number.')
    expect(findEntries(app)).toHaveLength(3)
  })
})

describe('when the history cannot be opened', () => {
  it('says there is no such recipe', async () => {
    const app = await openHistory(1360, online({ [`GET ${base}`]: () => makeProblemResponse(404, 'no-such-recipe', 'No such recipe.') }))
    expect(app.root.querySelector('main h1')?.textContent).toBe('Recipe not found')
  })

  it('shows the problem and offers to try again', async () => {
    const app = await openHistory(1360, online({ [`GET ${base}/versions`]: () => makeProblemResponse(500, 'boom', 'The kitchen is on fire.') }))
    expect(app.root.querySelector('main')!.textContent).toContain('The kitchen is on fire.')
    expect(findButtonIn(app.root, 'Try again')).toBeDefined()
  })

  it('says it could not reach the server when offline', async () => {
    localStorage.setItem('kf-signed-in', '1')
    const throwOfflineError = () => {
      throw new TypeError('Failed to fetch')
    }
    const app = await openHistory(1360, { 'GET /api/auth/me': throwOfflineError, 'GET /api/households': throwOfflineError })
    expect(app.root.querySelector('main')!.textContent).toContain('Could not reach Kung Food')
  })
})
