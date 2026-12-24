import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { h } from 'vue'
import { createMemoryHistory, createRouter } from 'vue-router'
import { ApiProblem } from '@/api'
import { mountApp } from '@/test/mountApp'
import { googleDrive } from './googleDrive'
import ImportStart from './ImportStart.vue'
import { loadDriveSettings, startDriveImportOf } from './importSource'

const { refreshQueue } = vi.hoisted(() => ({ refreshQueue: vi.fn(async () => {}) }))

vi.mock('./importSource', async (original) => ({
  ...(await original<typeof import('./importSource')>()),
  loadDriveSettings: vi.fn(),
  startDriveImportOf: vi.fn(),
}))
vi.mock('./googleDrive', () => ({ googleDrive: { pick: vi.fn() }, maxPickedFiles: 20 }))
vi.mock('./ImportBookmark.vue', () => ({ default: { render: () => null } }))
vi.mock('./ImportQueue.vue', () => ({
  default: {
    setup: (_: unknown, { expose }: { expose: (exposed: object) => void }) => {
      expose({ refresh: refreshQueue })
      return () => null
    },
  },
}))

const settings = { clientId: 'client.apps.example', apiKey: 'picker-key', appId: '123456789012' }
const sentence = 'This file is not in your Google Drive, or Kung Food was not allowed to open it. Pick it again.'
const problem = (type: string, detail = sentence) => new ApiProblem(type.endsWith('expired') ? 400 : 404, { type: `urn:kungfood:problem:${type}`, detail })
const pick = vi.mocked(googleDrive.pick)
const start = vi.mocked(startDriveImportOf)
const files = (count: number) => Array.from({ length: count }, (_, i) => ({ id: `id${i + 1}`, name: `Recipe ${i + 1}.pdf` }))

async function open(path = '/recipes/import?source=drive') {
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
  mountApp(() => h(ImportStart), { plugins: [pinia, router] })
  await flushPromises()
  return router
}
const choose = async () => {
  document.body.querySelector<HTMLButtonElement>('[data-drive-choose]')!.click()
  await flushPromises()
}
const text = (selector: string) => document.body.querySelector(selector)?.textContent?.replace(/\s+/g, ' ').trim()
const lines = () => [...document.body.querySelectorAll('[data-drive-file]')].map((line) => text(`[data-drive-file]:nth-child(${[...line.parentElement!.children].indexOf(line) + 1})`))

beforeEach(() => {
  document.body.innerHTML = ''
  vi.clearAllMocks()
  vi.mocked(loadDriveSettings).mockResolvedValue(settings)
})

describe('Google Drive as a source', () => {
  it('is offered in the box when the server answers, and says what it reads behind the info button', async () => {
    await open()
    expect(text('[data-drive-choose]')).toBe('Google Drive')
    document.body.querySelector<HTMLElement>('[data-import-about]')!.click()
    await vi.waitFor(() => expect(text('[data-info-content]')).toContain('Google Drive reads only the files you pick.'))
  })

  it('is not offered when the server does not answer', async () => {
    vi.mocked(loadDriveSettings).mockResolvedValue(null)
    await open()
    expect(document.body.textContent).not.toContain('Google Drive')
    expect(document.body.querySelector('[name="box"]')).not.toBeNull()
  })
})

describe('choosing one file', () => {
  it('starts it and goes to its import page', async () => {
    pick.mockResolvedValue({ files: files(1), accessToken: 'token' })
    start.mockResolvedValue({ id: 'import-1' } as never)
    const router = await open()

    await choose()

    expect(start).toHaveBeenCalledExactlyOnceWith('id1', 'token')
    expect(router.currentRoute.value.name).toBe('import')
    expect(router.currentRoute.value.params.importId).toBe('import-1')
  })

  it('shows the sentence under the button when it is refused', async () => {
    pick.mockResolvedValue({ files: files(1), accessToken: 'token' })
    start.mockRejectedValue(problem('drive-file-unavailable'))
    const router = await open()

    await choose()

    expect(text('[data-drive-message]')).toBe(sentence)
    expect(router.currentRoute.value.name).toBe('import-start')
  })
})

describe('choosing several files', () => {
  it('sends them one at a time, names each, and reads the queue again after each start', async () => {
    pick.mockResolvedValue({ files: files(5), accessToken: 'token' })
    const third = Promise.withResolvers<{ id: string }>()
    start.mockImplementation(async (id) => {
      if (id === 'id3') return (await third.promise) as never
      if (id === 'id4') throw problem('drive-file-unavailable')
      return { id: `import-${id}` } as never
    })
    await open()

    await choose()
    expect(text('[data-drive-heading]')).toBe('Sending 3 of 5')
    expect(lines()).toEqual(['Recipe 1.pdf Started', 'Recipe 2.pdf Started', 'Recipe 3.pdf Sending', 'Recipe 4.pdf Waiting', 'Recipe 5.pdf Waiting'])
    expect(start.mock.calls.map(([id]) => id)).toEqual(['id1', 'id2', 'id3'])

    third.resolve({ id: 'import-id3' })
    await flushPromises()

    expect(text('[data-drive-heading]')).toBe('Started 4 of 5')
    expect(lines()).toEqual(['Recipe 1.pdf Started', 'Recipe 2.pdf Started', 'Recipe 3.pdf Started', `Recipe 4.pdf ${sentence}`, 'Recipe 5.pdf Started'])
    expect(start.mock.calls.map(([id]) => id)).toEqual(['id1', 'id2', 'id3', 'id4', 'id5'])
    expect(refreshQueue).toHaveBeenCalledTimes(4)
  })

  it('stops when the token is refused, leaves the rest waiting and says to choose again', async () => {
    pick.mockResolvedValue({ files: files(5), accessToken: 'token' })
    start.mockImplementation(async (id) => {
      if (id === 'id3') throw problem('drive-access-expired', 'Google Drive did not accept the permission. Choose the files again.')
      return { id: `import-${id}` } as never
    })
    await open()

    await choose()

    expect(start).toHaveBeenCalledTimes(3)
    expect(text('[data-drive-heading]')).toBe('Started 2 of 5')
    expect(lines().slice(2)).toEqual([
      'Recipe 3.pdf Google Drive did not accept the permission. Choose the files again.',
      'Recipe 4.pdf Waiting',
      'Recipe 5.pdf Waiting',
    ])
    expect(text('[data-drive-stopped]')).toBe('Choose from Drive again to send the rest.')
  })
})

describe('Google not answering', () => {
  it('shows nothing and sends nothing when the consent or the Picker is closed', async () => {
    pick.mockResolvedValue(null)
    await open()

    await choose()

    expect(start).not.toHaveBeenCalled()
    expect(document.body.querySelector('[data-drive-message], [data-drive-run]')).toBeNull()
  })

  it('says Google Drive could not be opened when its scripts fail', async () => {
    pick.mockRejectedValue(new Error('did not load'))
    await open()

    await choose()

    expect(start).not.toHaveBeenCalled()
    expect(text('[data-drive-message]')).toBe('Google Drive could not be opened. Try again.')
  })
})

describe('what Google Drive said, once something is in the box', () => {
  const isHidden = (element: Element | null) => {
    for (let at = element as HTMLElement | null; at; at = at.parentElement) if (at.style.display === 'none') return true
    return element === null
  }
  const typeIntoTheBox = async () => {
    const box = document.body.querySelector<HTMLTextAreaElement>('[name="box"]')!
    box.value = 'Gnocchi'
    box.dispatchEvent(new Event('input', { bubbles: true }))
    await flushPromises()
  }

  it('keeps a refusal in sight', async () => {
    pick.mockResolvedValue({ files: files(1), accessToken: 'token' })
    start.mockRejectedValue(problem('drive-file-unavailable'))
    await open()
    await choose()

    await typeIntoTheBox()

    expect(isHidden(document.body.querySelector('[data-drive-message]'))).toBe(false)
    expect(isHidden(document.body.querySelector('[data-drive-choose]'))).toBe(true)
  })

  it('keeps the run of several files in sight', async () => {
    pick.mockResolvedValue({ files: files(2), accessToken: 'token' })
    start.mockResolvedValue({ id: 'import-1' } as never)
    await open()
    await choose()

    await typeIntoTheBox()

    expect(isHidden(document.body.querySelector('[data-drive-run]'))).toBe(false)
  })
})
