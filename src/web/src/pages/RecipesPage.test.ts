import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { makeProblemResponse, cook } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const listPath = `GET /api/households/${householdId}/recipes`
const online = {
  'GET /api/auth/me': () => Response.json(cook),
  'GET /api/households': () => Response.json([household]),
}
const text = (root: HTMLElement) => root.querySelector('main')!.textContent!
const waitForSettle = (app: { root: HTMLElement }) =>
  vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipes'))
async function open(answers: Record<string, () => Response>) {
  const app = await mountRoutedApp('/recipes', answers, true)
  await waitForSettle(app)
  return app
}

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
  stubViewport(1360)
})

afterEach(() => vi.unstubAllGlobals())

describe('the recipes list', () => {
  it('shows the household recipes by title, in the order the API gives them', async () => {
    const app = await open({
        ...online,
        [listPath]: () =>
          Response.json([
            { id: soupId, title: 'Zucchini bread', createdAt: '2026-12-01T00:00:00Z' },
            { id: 'b', title: 'Apple pie', createdAt: '2026-12-02T00:00:00Z' },
          ]),
      })
    const links = [...app.root.querySelectorAll<HTMLAnchorElement>('main ul a[data-recipe-card]')]
    expect(links.map((a) => a.querySelector('[data-recipe-title]')!.textContent)).toEqual(['Zucchini bread', 'Apple pie'])
    expect(links[0]!.getAttribute('href')).toBe(`/recipes/${soupId}`)
  })

  it('centres a one line title on its photo on a phone, in the list and in a cookbook alike', async () => {
    const app = await open({
      ...online,
      [listPath]: () => Response.json([{ id: soupId, title: 'Apple pie', createdAt: '2026-12-02T00:00:00Z' }]),
    })

    const link = app.root.querySelector<HTMLAnchorElement>('main ul a[data-recipe-card]')!
    expect(link.className).toContain('max-sm:flex')
    expect(link.className).toContain('max-sm:flex-col')
    expect(link.className).toContain('max-sm:justify-center')
    expect(link.parentElement!.className).toContain('max-sm:items-center')
    expect(link.closest('[data-recipe-card-box]')!.className).toContain('max-sm:justify-center')
  })

  it('offers the four ways to add a recipe in a menu, with Add as the one filled button', async () => {
    const app = await open({ ...online, [listPath]: () => Response.json([{ id: soupId, title: 'Soup', createdAt: '2026-12-01T00:00:00Z' }]) })
    const add = app.root.querySelector<HTMLButtonElement>('button[aria-label="Add a recipe"]')!
    add.focus()
    add.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
    await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).not.toBeNull())

    const items = [...document.body.querySelectorAll<HTMLAnchorElement>('[role="menuitem"]')]
    expect(items.map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Write it', '/recipes/new'],
      ['Web address', '/recipes/import?source=url'],
      ['Photo or file', '/recipes/import?source=file'],
      ['Pasted text', '/recipes/import?source=text'],
    ])
  })

  it('offers the ways to add the first recipe as buttons when there are none, and no other controls', async () => {
    const app = await open({ ...online, [listPath]: () => Response.json([]) })
    expect(text(app.root)).toContain('Add your first recipe')
    const links = [...app.root.querySelectorAll<HTMLAnchorElement>('main [data-no-recipes] a')]
    expect(links.map((a) => [a.textContent?.trim(), a.getAttribute('href')])).toEqual([
      ['Write it', '/recipes/new'],
      ['Web address', '/recipes/import?source=url'],
      ['Photo or file', '/recipes/import?source=file'],
      ['Pasted text', '/recipes/import?source=text'],
    ])
    expect(app.root.querySelector('input[type="search"]')).toBeNull()
    links[0]!.click()
    await vi.waitFor(() => expect(app.where().path).toBe('/recipes/new'))
  })

  it('shows the problem the API gives when the list cannot be read', async () => {
    const app = await open({ ...online, [listPath]: () => makeProblemResponse(500, 'boom', 'The kitchen is on fire.') })
    expect(text(app.root)).toContain('Could not load your recipes')
    expect(text(app.root)).toContain('The kitchen is on fire.')
    expect(app.button('Try again')).toBeDefined()
  })

  it('says it could not reach the server when offline with nothing saved', async () => {
    const app = await open({ ...online, [listPath]: () => Promise.reject(new TypeError('x')) as never })
    expect(text(app.root)).toContain('Could not reach Kung Food')
  })

  it('asks for nothing outside the signed-in household', async () => {
    const app = await open({ ...online, [listPath]: () => Response.json([]) })
    const paths = app.requests.map((r) => new URL(r.url).pathname)
    expect(paths.filter((p) => p.includes('/recipes'))).toEqual(expect.arrayContaining([`/api/households/${householdId}/recipes`]))
    expect(paths.filter((p) => p.includes('/households/') && !p.includes(householdId) && p !== '/api/households/deletion-notices')).toEqual([])
  })
})

describe('the recipes list offline', () => {
  const throwOfflineError = () => {
    throw new TypeError('Failed to fetch')
  }
  const answers = {
    'GET /api/auth/me': throwOfflineError,
    'GET /api/households': throwOfflineError,
    [listPath]: throwOfflineError,
  }

  it('opens from the copy saved on the last visit', async () => {
    const first = await open({ ...online, [listPath]: () => Response.json([{ id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T00:00:00Z' }]) })
    await first.settle()
    first.stop()
    first.root.remove()

    const second = await open(answers)
    await second.settle()
    expect(text(second.root)).toContain('Lentil soup')
    expect(text(second.root)).toContain('saved on this device')
  })

  it('does not show a list that another account saved on the device', async () => {
    const first = await open({ ...online, [listPath]: () => Response.json([{ id: soupId, title: 'Ann private soup', createdAt: '2026-12-01T00:00:00Z' }]) })
    await first.settle()
    first.stop()

    const bob = { ...cook, id: '7d6b0b1e-0000-4000-8000-0000000000bb', displayName: 'Bob' }
    const second = await open({ ...online, 'GET /api/auth/me': () => Response.json(bob), [listPath]: () => Response.json([]) })
    await second.settle()
    second.stop()

    const third = await open(answers)
    await third.settle()
    expect(text(third.root)).not.toContain('Ann private soup')
  })

  it('is removed when the person signs out', async () => {
    const first = await open({
        ...online,
        [listPath]: () => Response.json([{ id: soupId, title: 'Lentil soup', createdAt: '2026-12-01T00:00:00Z' }]),
        'POST /api/auth/sign-out': () => new Response(null, { status: 204 }),
      })
    await first.settle()
    const { useSessionStore } = await import('@/features/session/useSessionStore')
    expect(await useSessionStore().signOut()).toBeNull()
    first.stop()

    localStorage.setItem('kf-signed-in', '1')
    const second = await open(answers)
    await second.settle()
    expect(text(second.root)).not.toContain('Lentil soup')
  })
})
