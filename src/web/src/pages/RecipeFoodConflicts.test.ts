import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { RecipeDetail, RecipeFoodConflictDetail } from '@/api'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId, soup, soupId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const conflict = (eaterName: string, food: string, kind: 'Allergy' | 'Avoids'): RecipeFoodConflictDetail => ({
  eaterId: `eater-${eaterName}`,
  eaterName,
  food: food.toLowerCase(),
  foodName: food,
  kind,
  lineIds: ['garlic'],
})

async function openRecipe(detail: RecipeDetail) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    `/recipes/${soupId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET /api/households/${householdId}/recipes/${soupId}`]: () => Response.json(detail),
    },
    true,
  )
  await vi.waitFor(() => expect(app.root.textContent).not.toContain('Loading recipe'))
  return app
}

const notices = (app: Awaited<ReturnType<typeof openRecipe>>) =>
  [...app.root.querySelectorAll<HTMLElement>('[data-recipe-conflict]')].map((n) => [n.getAttribute('data-kind'), n.getAttribute('data-food'), n.textContent?.replace(/\s+/g, ' ').trim()])

beforeEach(async () => {
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

describe('the foods on a recipe that someone does not eat', () => {
  it('names each food above the ingredients, allergies first, with the eaters grouped', async () => {
    const app = await openRecipe({
      ...soup,
      householdAvoidsFoods: true,
      foodConflicts: [
        conflict('Robin', 'Mushroom', 'Avoids'),
        conflict('Sam', 'Peanut', 'Allergy'),
        conflict('Ada', 'Peanut', 'Allergy'),
        conflict('Sam', 'Mushroom', 'Avoids'),
      ],
    })

    expect(notices(app)).toEqual([
      ['Allergy', 'peanut', 'Contains peanut: Ada and Sam are allergic.'],
      ['Avoids', 'mushroom', 'Contains mushroom: Robin and Sam do not eat it.'],
    ])
    const area = app.root.querySelector('[data-recipe-conflicts]')!
    const ingredients = app.root.querySelector('[data-ingredient]')!
    expect(area.compareDocumentPosition(ingredients) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy()
  })

  it('shows an allergy as an alert with the warning icon and a food avoided as a quieter notice with another icon', async () => {
    const app = await openRecipe({
      ...soup,
      householdAvoidsFoods: true,
      foodConflicts: [conflict('Sam', 'Peanut', 'Allergy'), conflict('Robin', 'Mushroom', 'Avoids')],
    })

    const allergy = app.root.querySelector<HTMLElement>('[data-recipe-conflict][data-kind="Allergy"]')!
    const avoided = app.root.querySelector<HTMLElement>('[data-recipe-conflict][data-kind="Avoids"]')!
    expect(allergy.getAttribute('role')).toBe('alert')
    expect(avoided.getAttribute('role')).toBe('status')
    const icon = (notice: HTMLElement) => notice.querySelector('svg')?.innerHTML ?? ''
    expect(icon(allergy)).not.toBe('')
    expect(icon(allergy)).not.toBe(icon(avoided))
  })

  it('says what a missing warning does not promise whenever the household keeps such foods', async () => {
    const app = await openRecipe({ ...soup, householdAvoidsFoods: true, foodConflicts: [] })

    expect(app.root.querySelector('[data-recipe-conflicts]')).toBeNull()
    expect(app.root.querySelector('[data-conflicts-limit]')!.textContent).toBe(
      'Kung Food checks only the ingredient lines it recognises, so the absence of a warning is not a promise that a recipe is safe.',
    )
  })

  it('shows nothing at all when nobody in the household avoids a food', async () => {
    const app = await openRecipe({ ...soup, householdAvoidsFoods: false, foodConflicts: [] })

    expect(app.root.querySelector('[data-recipe-conflicts-area]')).toBeNull()
    expect(app.root.querySelector('[data-conflicts-limit]')).toBeNull()
  })

  it('shows nothing for a copy of the recipe from before the API sent them', async () => {
    const app = await openRecipe(soup)

    expect(app.root.querySelector('[data-recipe-conflicts-area]')).toBeNull()
  })
})
