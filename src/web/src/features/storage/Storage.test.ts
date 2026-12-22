import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import type { StorageUsedDetail } from '@/api'
import { cook, stubPasskeyBrowser } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'
import { formatSize, formatStorageUsed as usedWordsOf } from './storageText'

const storagePath = `/api/households/${householdId}/storage`

let used: StorageUsedDetail
let browser: ReturnType<typeof stubPasskeyBrowser>

async function open(answer: () => Response | Promise<Response> = () => Response.json(used), settled = true) {
  const app = await mountRoutedApp(
    '/account',
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/auth/sign-in-methods': () => Response.json({ passkeys: 1, externalLogins: [] }),
      'GET /api/households': () => Response.json([household]),
      [`GET /api/households/${householdId}/eaters`]: () => Response.json([]),
      [`GET ${storagePath}`]: answer,
    },
    true,
  )
  if (settled) await vi.waitFor(() => expect(section(app).getAttribute('data-state')).not.toBe('loading'))
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const section = (app: Mounted) => app.root.querySelector<HTMLElement>('[data-storage]')!
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()
const usedWords = (app: Mounted) => text(section(app).querySelector('[data-storage-used]'))

beforeEach(() => {
  used = { bytes: 222_298_112, quotaBytes: 1_073_741_824 }
  localStorage.clear()
  stubViewport(1280)
  browser = stubPasskeyBrowser()
})

afterEach(() => {
  browser.restore()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('storage on the account page', () => {
  it('says what the household has stored in one row, after model usage', async () => {
    const app = await open()

    expect(section(app).querySelector('h2')!.textContent).toBe('Storage')
    expect(text(section(app).querySelector('li'))).toContain('Photos and files')
    expect(usedWords(app)).toBe('212 MB of 1 GB')
    expect(section(app).getAttribute('data-state')).toBe('ready')
    expect(section(app).previousElementSibling?.hasAttribute('data-model-usage')).toBe(true)
  })

  it('says only what is stored when the household has no limit', async () => {
    used = { bytes: 222_298_112, quotaBytes: null }

    const app = await open()

    expect(usedWords(app)).toBe('212 MB')
  })

  it('says the household is full when it has used its quota', async () => {
    used = { bytes: 1_073_741_824, quotaBytes: 1_073_741_824 }

    const app = await open()

    expect(usedWords(app)).toBe('1 GB of 1 GB, full')
  })

  it('is read only: it has no control but the explanation', async () => {
    const app = await open()

    expect([...section(app).querySelectorAll('button, input, select, textarea')].map((e) => e.getAttribute('aria-label'))).toEqual([
      'About storage',
    ])
  })

  it('says it is loading while the server has not answered', async () => {
    const app = await open(() => new Promise<Response>(() => undefined), false)

    expect(section(app).getAttribute('data-state')).toBe('loading')
    expect(text(section(app).querySelector('li'))).toContain('Loading…')
  })

  it('says it needs a connection when the browser is offline and nothing has come', async () => {
    vi.stubGlobal('navigator', { ...navigator, onLine: false })

    const app = await open(() => new Promise<Response>(() => undefined), false)

    expect(section(app).getAttribute('data-state')).toBe('offline')
    expect(text(section(app).querySelector('li'))).toContain('Storage needs a connection.')
  })

  it('says it could not be loaded when the server cannot be reached', async () => {
    const app = await open(() => {
      throw new TypeError('Failed to fetch')
    })

    expect(section(app).getAttribute('data-state')).toBe('failed')
    expect(usedWords(app)).toBe('Could not load storage.')
  })
})

describe('showing a size', () => {
  it.each([
    [0, 'Nothing yet'],
    [1, '1 KB'],
    [500, '1 KB'],
    [1024, '1 KB'],
    [1025, '2 KB'],
    [12_288, '12 KB'],
    [1_048_575, '1 MB'],
    [1_048_576, '1 MB'],
    [222_298_112, '212 MB'],
    [1_073_741_823, '1 GB'],
    [1_073_741_824, '1 GB'],
    [1_503_238_553, '1.4 GB'],
    [5_000_000_000, '4.7 GB'],
  ])('shows %i bytes as %s', (bytes, words) => {
    expect(formatSize(bytes)).toBe(words)
  })
})

describe('showing what is stored against the quota', () => {
  it.each([
    [0, 1_073_741_824, '0 MB of 1 GB'],
    [0, null, 'Nothing yet'],
    [222_298_112, 1_073_741_824, '212 MB of 1 GB'],
    [1_073_741_823, 1_073_741_824, '1 GB of 1 GB'],
    [1_073_741_824, 1_073_741_824, '1 GB of 1 GB, full'],
    [1_503_238_553, 1_073_741_824, '1.4 GB of 1 GB, full'],
    [222_298_112, null, '212 MB'],
  ])('shows %i bytes of a %s quota as %s', (bytes, quota, words) => {
    expect(usedWordsOf(bytes, quota)).toBe(words)
  })
})
