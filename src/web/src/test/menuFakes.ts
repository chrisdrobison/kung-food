import { vi, expect } from 'vitest'
import type { MenuDetail, MenuDishDetail, MenuListItem, MenuTimelineEntryDetail } from '@/api'
import { cook } from './authFakes'
import { mountRoutedApp } from './mountRoutedApp'
import { findRequests } from './queries'
import { household, householdId, makeFraction } from './recipeFakes'
import { stubViewport } from './viewport'

export const menuId = 'e0000000-0000-4000-8000-000000000001'
export const menusPath = `/api/households/${householdId}/menus`
export const menuPath = `${menusPath}/${menuId}`

export const lambId = 'e1000000-0000-4000-8000-000000000001'
export const cakeId = 'e1000000-0000-4000-8000-000000000002'

export const makeDish = (id: string, title: string, over: Partial<MenuDishDetail> = {}): MenuDishDetail => ({
  id,
  recipeId: `r-${id}`,
  title,
  scale: makeFraction(2),
  recipeGone: false,
  yield: { amount: makeFraction(4), amountTo: null, unit: 'servings' },
  ...over,
})

export const lamb = makeDish(lambId, 'Roast lamb with lemon')
export const cake = makeDish(cakeId, 'Lemon olive oil cake')

export const makeEntry = (at: string, kind: MenuTimelineEntryDetail['kind'], dish?: MenuDishDetail): MenuTimelineEntryDetail => ({
  at,
  kind,
  ...(dish ? { dishId: dish.id, title: dish.title } : {}),
})

/** New Year's Eve at 7:00 pm for 8: the cake from 3:00 pm, the lamb from 4:00 pm with its cooking from 4:20 pm. */
export const makeNewYear = (over: Partial<MenuDetail> = {}): MenuDetail => ({
  id: menuId,
  name: 'New Year’s Eve',
  date: '2026-12-31',
  serveTime: '19:00',
  people: 8,
  dishes: [lamb, cake],
  timeline: [
    makeEntry('2026-12-31T15:00:00', 'Start', cake),
    makeEntry('2026-12-31T16:00:00', 'Start', lamb),
    makeEntry('2026-12-31T16:20:00', 'StartCooking', lamb),
    makeEntry('2026-12-31T19:00:00', 'Serve'),
  ],
  untimedDishIds: [],
  ...over,
})

export const makeListed = (name: string, date: string, over: Partial<MenuListItem> = {}): MenuListItem => ({
  id: name,
  name,
  date,
  serveTime: '19:00',
  dishes: [],
  ...over,
})

export const listedDishes = (...titles: string[]) => titles.map((title) => ({ recipeId: `r-${title}`, title, recipeGone: false }))

export type MenuAnswers = Record<string, (request: Request) => Response | Promise<Response>>

export interface OpenOptions {
  width?: number
  pointer?: 'fine' | 'coarse'
}

async function openMenuApp(path: string, answers: MenuAnswers, { width = 1440, pointer = 'fine' }: OpenOptions) {
  stubViewport(width, pointer)
  return mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      ...answers,
    },
    true,
  )
}

export type MenuApp = Awaited<ReturnType<typeof mountRoutedApp>>

export async function openMenuList(menus: MenuListItem[], answers: MenuAnswers = {}, options: OpenOptions = {}) {
  const app = await openMenuApp('/menus', { [`GET ${menusPath}`]: () => Response.json(menus), ...answers }, options)
  await vi.waitFor(() => expect(app.root.querySelector('[data-menus-page] h1')).not.toBeNull())
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading menus'))
  return app
}

export async function openMenuPage(menu: MenuDetail, answers: MenuAnswers = {}, options: OpenOptions = {}) {
  const app = await openMenuApp(`/menus/${menuId}`, { [`GET ${menuPath}`]: () => Response.json(menu), ...answers }, options)
  await vi.waitFor(() => expect(app.root.querySelector('[data-menu-title]')).not.toBeNull())
  return app
}

export const readBodies = async (app: MenuApp, method: string, path: string) => Promise.all(findRequests(app, method, path).map((request) => request.clone().json()))
