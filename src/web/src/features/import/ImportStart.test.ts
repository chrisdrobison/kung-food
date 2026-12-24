import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { mountApp } from '@/test/mountApp'
import ImportStart from './ImportStart.vue'
import { startImportOf, startTextImportOf } from './importSource'

vi.mock('./importSource', async (original) => ({
  ...(await original<typeof import('./importSource')>()),
  startImportOf: vi.fn(async () => ({ id: 'i1' })),
  startTextImportOf: vi.fn(async () => ({ id: 'i2' })),
}))
vi.mock('@/features/photo-edit/photoCanvas', () => ({
  decodePhoto: vi.fn(async () => ({ width: 1000, height: 800, close() {} })),
  drawPreview: vi.fn(),
  encodeCrop: vi.fn(async () => new File(['cropped'], 'cropped.jpg', { type: 'image/jpeg' })),
}))
vi.mock('./ImportQueue.vue', () => ({ default: { render: () => null } }))
vi.mock('./ImportBookmark.vue', () => ({ default: { render: () => null } }))

async function open(path: string) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [
      { path: '/recipes/import', name: 'import-start', component: ImportStart },
      { path: '/recipes/import/:importId', name: 'import', component: { render: () => null } },
    ],
  })
  await router.push(path)
  await router.isReady()
  const page = mountApp(() => h(ImportStart), { plugins: [pinia, router] })
  await flushPromises()
  return { router, page }
}
const field = (name: string) => document.body.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[name="${name}"]`)

beforeEach(() => {
  document.body.innerHTML = ''
  vi.clearAllMocks()
})

describe('the import page opened by a share', () => {
  const press = async (label: string) => {
    ;[...document.body.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)!.click()
    await flushPromises()
  }

  it('puts the address in the box, starts nothing, leaves no query behind, and offers the words', async () => {
    const { router } = await open('/recipes/import?title=Lemon%20tart&text=2%20lemons%0Ahttps%3A%2F%2Fexample.org%2Flemon-tart')
    expect(field('box')!.value).toBe('https://example.org/lemon-tart')
    expect(router.currentRoute.value.fullPath).toBe('/recipes/import')

    await press('Use the shared text instead')

    expect(field('box')!.value).toBe('Lemon tart\n\n2 lemons')
    expect(document.body.textContent).not.toContain('Use the shared text instead')
    expect(startImportOf).not.toHaveBeenCalled()
    expect(startTextImportOf).not.toHaveBeenCalled()
  })

  it('offers no words when only an address was shared', async () => {
    await open('/recipes/import?url=https%3A%2F%2Fexample.org%2Flemon-tart')
    expect(field('box')!.value).toBe('https://example.org/lemon-tart')
    expect(document.body.textContent).not.toContain('Use the shared text instead')
  })

  it('starts the import on the press as a pasted address does', async () => {
    const { router } = await open('/recipes/import?text=https%3A%2F%2Fexample.org%2Flemon-tart')
    await press('Get the recipe')
    expect(startImportOf).toHaveBeenCalledExactlyOnceWith('https://example.org/lemon-tart')
    expect(router.currentRoute.value.name).toBe('import')
  })

  it('puts a caption with no address in the box', async () => {
    const { router } = await open('/recipes/import?title=Grandma%27s%20soup&text=2%20carrots')
    expect(field('box')!.value).toBe("Grandma's soup\n\n2 carrots")
    expect(startTextImportOf).not.toHaveBeenCalled()
    expect(router.currentRoute.value.fullPath).toBe('/recipes/import')
  })
})

describe('a photo on the import page', () => {
  const choose = async (file: File) => {
    const input = field('file')!
    Object.defineProperty(input, 'files', { value: [file], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
    await flushPromises()
  }
  const stubCoarsePointer = (matches: boolean) =>
    vi.stubGlobal('matchMedia', (query: string) => ({
      matches: matches && query.includes('pointer: coarse'),
      media: query,
      addEventListener() {},
      removeEventListener() {},
    }))
  const button = (label: string) => [...document.body.querySelectorAll('button')].find((b) => b.textContent?.trim() === label)
  const preview = () => document.body.querySelector<HTMLElement>('[data-import-file-preview]')
  const jpeg = () => new File(['x'], 'card.jpg', { type: 'image/jpeg' })

  beforeEach(() => {
    URL.createObjectURL = vi.fn(() => 'blob:card')
    URL.revokeObjectURL = vi.fn()
  })
  afterEach(() => vi.unstubAllGlobals())

  it('makes the photo taken the chosen file, with its preview and Crop and rotate', async () => {
    stubCoarsePointer(true)
    await open('/recipes/import')
    const input = field('camera')!
    Object.defineProperty(input, 'files', { value: [jpeg()], configurable: true })
    input.dispatchEvent(new Event('change', { bubbles: true }))
    await flushPromises()

    expect(document.body.querySelector('[data-box-file]')!.textContent).toContain('card.jpg')
    expect(preview()!.querySelector('img')!.getAttribute('src')).toBe('blob:card')
    expect(button('Crop and rotate')).toBeDefined()
  })

  it('shows no preview and no Crop and rotate for a PDF or a HEIC photo', async () => {
    await open('/recipes/import')

    await choose(new File(['x'], 'card.pdf', { type: 'application/pdf' }))
    expect(preview()).toBeNull()
    expect(button('Crop and rotate')).toBeUndefined()

    await choose(new File(['x'], 'card.heic', { type: 'image/heic' }))
    expect(preview()).toBeNull()
  })

  it('replaces the chosen file with the cropped one', async () => {
    await open('/recipes/import')
    await choose(jpeg())

    button('Crop and rotate')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-crop-frame]')).not.toBeNull())
    ;[...document.querySelectorAll('[role="dialog"] button')].find((b) => b.textContent?.trim() === 'Use photo')!.dispatchEvent(new MouseEvent('click', { bubbles: true }))

    await vi.waitFor(() => expect(document.body.querySelector('[data-box-file]')!.textContent).toContain('cropped.jpg'))
  })
})
