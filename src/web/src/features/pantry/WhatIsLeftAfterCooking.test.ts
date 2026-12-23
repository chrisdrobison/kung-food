import 'fake-indexeddb/auto'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { h, ref } from 'vue'
import { api, type CookLogEntryDetail, type PantryUseRowDetail } from '@/api'
import CookLogDialog from '@/features/cookLog/CookLogDialog.vue'
import { clearOffline } from '@/features/offline/offlineStore'
import { mountApp } from '@/test/mountApp'
import { household, householdId, makeFraction } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { findDialog } from '@/test/queries'

const recipeId = '22222222-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`

const eggs: PantryUseRowDetail = {
  stockId: 'eggs',
  name: 'Egg',
  locationName: 'Fridge',
  before: { state: 'Have', amount: { quantity: makeFraction(12) } },
  after: { state: 'Have', amount: { quantity: makeFraction(8) } },
  used: { quantity: makeFraction(4) },
  estimate: false,
}
const chicken: PantryUseRowDetail = {
  stockId: 'chicken',
  name: 'Chicken thigh',
  locationName: 'Freezer',
  before: { state: 'Have', useBy: '2026-12-20' },
  after: { state: 'Low', useBy: '2026-12-20' },
  estimate: false,
}
const rice: PantryUseRowDetail = {
  stockId: 'rice',
  name: 'Rice',
  locationName: 'Cupboard',
  before: { state: 'Have' },
  after: { state: 'Have' },
  estimate: false,
}

let rows: PantryUseRowDetail[]
let readFails: boolean
let puts: { entries: { stockId: string; state: string; amount?: unknown; useBy?: string }[] }[]
let pantryFails: boolean
let reads: URL[]
let wrapper: { unmount(): void } | undefined

const pantry = { locations: [], version: 7 }
const entryDetail = { id: 'entry-1', cookedOn: '2026-12-17', scale: makeFraction(2), verdicts: [] } as unknown as CookLogEntryDetail

function answer(request: Request) {
  const url = new URL(request.url)
  const route = `${request.method} ${url.pathname}`
  if (route === 'GET /api/households') return Response.json([household])
  if (route === 'GET /api/auth/me') return Response.json({ id: 'a', displayName: 'Cook', email: 'c@example.test' })
  if (route === `GET ${base}/eaters`) return Response.json([])
  if (route === `POST ${base}/recipes/${recipeId}/cook-log`) return Response.json(entryDetail, { status: 201 })
  if (route === `PUT ${base}/recipes/${recipeId}/cook-log/entry-1`) return Response.json(entryDetail)
  if (route === `GET ${base}/pantry/recipes/${recipeId}/use`) {
    reads.push(url)
    if (readFails) throw new TypeError('Failed to fetch')
    return Response.json({ rows })
  }
  if (route === `PUT ${base}/pantry/stock`) {
    if (pantryFails) {
      const body = { type: 'urn:kungfood:problem:no-such-pantry-stock', title: 'x', status: 404, detail: 'x' }
      return Response.json(body, { status: 404, headers: { 'Content-Type': 'application/problem+json' } })
    }
    return request.clone().json().then((body) => {
      puts.push(body)
      return Response.json(pantry)
    })
  }
  throw new TypeError('Failed to fetch')
}

async function mountDialog(props: { entry?: CookLogEntryDetail; portal?: string } = {}) {
  api.setConfig({ fetch: ((request: Request) => Promise.resolve(answer(request))) as unknown as typeof fetch, baseUrl: 'http://localhost' })
  const pinia = createPinia()
  setActivePinia(pinia)
  const open = ref(true)
  const saved = vi.fn()
  wrapper = mountApp(
    () => h(CookLogDialog, { recipeId, recipeTitle: 'Lentil soup', scale: '2', open: open.value, 'onUpdate:open': (v: boolean) => (open.value = v), onSaved: saved, ...props }),
    { plugins: [pinia] },
  )
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
  await flushPromises()
  return { open, saved }
}

const button = (label: string) => [...findDialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === label) as HTMLButtonElement
const title = () => findDialog()?.querySelector('[id^="reka-dialog-title"], h2')?.textContent?.trim()
const findRowsShown = () => [...document.body.querySelectorAll<HTMLElement>('[data-pantry-use-row]')]
const rowOf = (id: string) => document.body.querySelector<HTMLElement>(`[data-pantry-use-row][data-stock-id="${id}"]`)!
const amountField = (id: string) => rowOf(id).querySelector<HTMLInputElement>('input[name="pantry-use-left"]')
const type = (input: HTMLInputElement, value: string) => {
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
}

async function save() {
  const button = findDialog()!.querySelector<HTMLButtonElement>('[data-cook-log-save]')!
  await vi.waitFor(() => expect(button.disabled).toBe(false))
  button.click()
  await flushPromises()
}

async function saveAndAsk() {
  await save()
  await vi.waitFor(() => expect(findRowsShown().length).toBeGreaterThan(0))
}

async function choose(id: string, state: string) {
  const trigger = rowOf(id).querySelector<HTMLElement>('[data-pantry-use-state]')!
  trigger.focus()
  trigger.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
  await vi.waitFor(() => expect(document.body.querySelector('[role="menu"]')).not.toBeNull())
  const item = [...document.body.querySelectorAll<HTMLElement>('[role="menuitemcheckbox"]')].find((e) => e.textContent?.trim() === state)!
  item.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }))
  await flushPromises()
  await new Promise((resolve) => setTimeout(resolve, 20))
}

beforeEach(async () => {
  rows = [eggs, chicken, rice]
  readFails = false
  pantryFails = false
  puts = []
  reads = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  wrapper?.unmount()
  vi.restoreAllMocks()
  document.body.innerHTML = ''
})

describe('what is left after a new cook', () => {
  it('keeps the sheet open as "What is left?" with a row for each food, changed rows first', async () => {
    const { saved, open } = await mountDialog()

    await save()

    await vi.waitFor(() => expect(title()).toBe('What is left?'))
    expect(saved).toHaveBeenCalledOnce()
    expect(open.value).toBe(true)
    expect(reads[0]!.searchParams.get('scaleNumerator')).toBe('2')
    expect(reads[0]!.searchParams.get('scaleDenominator')).toBe('1')
    expect(findRowsShown().map((row) => row.getAttribute('data-stock-id'))).toEqual(['eggs', 'chicken', 'rice'])
    expect(rowOf('eggs').querySelector('[data-pantry-use-detail]')!.textContent).toBe('Fridge · Had 12, used 4')
    expect(rowOf('chicken').querySelector('[data-pantry-use-detail]')!.textContent).toBe('Freezer')
    expect(amountField('eggs')!.value).toBe('8')
    expect(amountField('chicken')).toBeNull()
    expect(rowOf('chicken').querySelector('[data-pantry-use-state]')!.textContent!.trim()).toBe('Low')
    expect(button('Update pantry')).toBeDefined()
    expect(document.body.textContent).not.toContain('Save changes')
  })

  it('does not ask after a cook that is changed', async () => {
    const { saved, open } = await mountDialog({ entry: entryDetail })

    await save()

    await vi.waitFor(() => expect(open.value).toBe(false))
    expect(saved).toHaveBeenCalledOnce()
    expect(reads).toHaveLength(0)
  })

  it('closes as before when the proposal has no rows', async () => {
    rows = []
    const { saved, open } = await mountDialog()

    await save()

    await vi.waitFor(() => expect(open.value).toBe(false))
    expect(saved).toHaveBeenCalledOnce()
    expect(reads).toHaveLength(1)
  })

  it('closes quietly when the proposal cannot be read', async () => {
    readFails = true
    const { saved, open } = await mountDialog()

    await save()

    await vi.waitFor(() => expect(open.value).toBe(false))
    expect(saved).toHaveBeenCalledOnce()
    expect(document.body.textContent).not.toContain('needs a connection')
  })

  it('sends nothing when Skip is pressed, and closes', async () => {
    const { open } = await mountDialog()
    await saveAndAsk()

    button('Skip').click()
    await flushPromises()

    expect(open.value).toBe(false)
    expect(puts).toHaveLength(0)
  })

  it('sends only the rows that differ from before, with the amount typed, then says so', async () => {
    await mountDialog()
    await saveAndAsk()
    type(amountField('eggs')!, '7.5')
    await flushPromises()

    button('Update pantry').click()
    await flushPromises()

    expect(puts).toEqual([
      {
        entries: [
          { stockId: 'eggs', state: 'Have', amount: { quantity: makeFraction(15, 2) } },
          { stockId: 'chicken', state: 'Low', useBy: '2026-12-20' },
        ],
      },
    ])
    expect(findDialog()!.querySelector('[role="status"]')!.textContent).toBe('Pantry updated.')
    expect(button('Undo')).toBeDefined()
    expect(button('Done')).toBeDefined()
    expect(findRowsShown()).toHaveLength(0)
  })

  it('leaves Update off while no row differs from before', async () => {
    rows = [rice]
    await mountDialog()
    await saveAndAsk()

    expect(button('Update pantry').disabled).toBe(true)
  })

  it('sends out with no amount, and Undo sends what the rows had, then shows the rows as they were left', async () => {
    await mountDialog()
    await saveAndAsk()
    await choose('eggs', 'Out')
    expect(amountField('eggs')).toBeNull()

    button('Update pantry').click()
    await flushPromises()
    expect(puts[0]!.entries[0]).toEqual({ stockId: 'eggs', state: 'Out' })

    button('Undo').click()
    await flushPromises()

    expect(puts[1]).toEqual({
      entries: [
        { stockId: 'eggs', state: 'Have', amount: { quantity: makeFraction(12) } },
        { stockId: 'chicken', state: 'Have', useBy: '2026-12-20' },
      ],
    })
    expect(findRowsShown().map((row) => row.getAttribute('data-state'))).toEqual(['Out', 'Low', 'Have'])
  })

  it('brings the field back with the proposed amount when out is changed to have', async () => {
    await mountDialog()
    await saveAndAsk()
    await choose('eggs', 'Out')

    await choose('eggs', 'Have')

    expect(amountField('eggs')!.value).toBe('8')
  })

  it('shows the help under a row whose amount cannot be read and sends nothing', async () => {
    await mountDialog()
    await saveAndAsk()
    type(amountField('eggs')!, 'lots')
    await flushPromises()

    button('Update pantry').click()
    await flushPromises()

    expect(rowOf('eggs').querySelector('[data-pantry-use-problem]')!.textContent).toContain('Enter a number above 0')
    expect(puts).toHaveLength(0)
  })

  it('keeps the step and says what went wrong when the pantry refuses', async () => {
    pantryFails = true
    await mountDialog()
    await saveAndAsk()

    button('Update pantry').click()
    await flushPromises()

    await expectToast('That food is no longer there.')
    expect(findRowsShown()).toHaveLength(3)
  })
})
