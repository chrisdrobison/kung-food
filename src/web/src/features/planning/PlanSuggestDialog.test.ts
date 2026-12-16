import { h } from 'vue'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { PantryDetail, WeekPlanDetail, WeekProposalDetail } from '@/api'
import { announceHouseholdChanged } from '@/features/household/householdChange'
import { loadPantry } from '@/features/pantry/pantrySource'
import { mountApp } from '@/test/mountApp'
import PlanSuggestDialog from './PlanSuggestDialog.vue'

vi.mock('@/features/live/liveHub', async () => await import('@/test/liveHubFake'))
vi.mock('@/features/pantry/pantrySource', () => ({ loadPantry: vi.fn(), failureMessage: () => 'Could not read the pantry.', isGone: () => false }))

const week = { week: '2026-12-14', eaters: [{ id: 'e1', name: 'Sam' }], meals: [], addedToShoppingAt: null, householdAvoidsFoods: false } as unknown as WeekPlanDetail
const stocked = (state: 'Have' | 'Low' | 'Out'): PantryDetail =>
  ({ version: 1, locations: [{ id: 'l1', name: 'Shelf', stock: [{ id: 's1', foodId: 'rice', name: 'Rice', state, amount: null }] }] }) as unknown as PantryDetail
const proposal = {
  days: [{ day: '2026-12-15', pick: { recipeId: 'r1', title: 'Chili', reasons: [] }, alternates: [], eaters: [{ id: 'e1', name: 'Sam' }], budgetMinutes: null, locked: false, scale: 1, leftovers: null }],
  leftOut: 0,
  preferences: [],
} as unknown as WeekProposalDetail

function open(propose = vi.fn().mockResolvedValue(proposal)) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/:rest(.*)*', component: { render: () => null } }] })
  mountApp(() => h(PlanSuggestDialog, { week, today: '2026-12-14', propose, accept: async () => true, open: true }), { plugins: [pinia, router] })
  return propose
}
const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')!
const control = () => dialog().querySelector<HTMLSelectElement>('select[name="pantry-first"]')
const press = async (selector: string) => {
  dialog().querySelector<HTMLElement>(selector)!.click()
  await flushPromises()
}
const choose = async (value: string) => {
  const select = control()!
  select.value = value
  select.dispatchEvent(new Event('change'))
  await flushPromises()
}

beforeEach(() => {
  announceHouseholdChanged()
  vi.mocked(loadPantry).mockReset()
})

describe('the pantry choice in the Suggest sheet', () => {
  it('is offered, labelled Pantry, when the pantry has a food on hand', async () => {
    vi.mocked(loadPantry).mockResolvedValue(stocked('Low'))
    open()
    await flushPromises()

    expect(control()).not.toBeNull()
    expect(dialog().textContent).toContain('Pantry')
    expect([...control()!.options].map((option) => option.textContent)).toEqual(['Shop freely', 'Use the pantry', 'Avoid the store'])
    expect(control()!.value).toBe('off')
  })

  it('is not offered when everything in the pantry is out', async () => {
    vi.mocked(loadPantry).mockResolvedValue(stocked('Out'))
    open()
    await flushPromises()

    expect(control()).toBeNull()
  })

  it('is not offered, and the sheet still works, when the pantry cannot be read', async () => {
    vi.mocked(loadPantry).mockRejectedValue(new TypeError('Failed to fetch'))
    const propose = open()
    await flushPromises()
    await press('[data-plan-suggest-go]')

    expect(control()).toBeNull()
    expect(propose).toHaveBeenCalledOnce()
    expect(propose.mock.calls[0]![6]).toBe('off')
  })

  it('sends the choice, and sends it again when other meals are asked for', async () => {
    vi.mocked(loadPantry).mockResolvedValue(stocked('Have'))
    const propose = open()
    await flushPromises()
    await choose('some')
    await press('[data-plan-suggest-go]')
    await press('[data-plan-suggest-others]')

    expect(propose).toHaveBeenCalledTimes(2)
    expect(propose.mock.calls.map((call) => call[6])).toEqual(['some', 'some'])
  })

  it('sends off when it was left alone', async () => {
    vi.mocked(loadPantry).mockResolvedValue(stocked('Have'))
    const propose = open()
    await flushPromises()
    await press('[data-plan-suggest-go]')

    expect(propose.mock.calls[0]![6]).toBe('off')
  })
})
