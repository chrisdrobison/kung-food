import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { chooseFromMenu, entryNamed, menuButton, menuEntries, openMenu } from '@/test/menus'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { stubViewport } from '@/test/viewport'

const bakeId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const sharesPath = `${base}/cookbooks/${bakeId}/shares`
const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'

type Share = { id: string; createdAt: string; role: 'Viewer' | 'Editor'; householdName?: string; acceptedAt?: string; expiresAt?: string }
let shares: Share[]
let sent: string[]
let bodies: unknown[]

const reader: Share = { id: 'share-a', role: 'Viewer', createdAt: '2026-12-10T10:00:00Z', householdName: 'The Nguyens', acceptedAt: '2026-12-16T12:00:00Z' }
const waiting: Share = { id: 'share-b', role: 'Viewer', createdAt: '2026-12-16T12:00:00Z', expiresAt: '2026-12-23T12:00:00Z' }

async function open(extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = await mountRoutedApp(
    `/cookbooks/${bakeId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
      [`GET ${base}/cookbooks`]: () => Response.json([]),
      [`GET ${base}/cookbooks/${bakeId}`]: () => Response.json({ id: bakeId, name: 'Weeknights', recipes: [] }),
      [`GET ${sharesPath}`]: () => Response.json(shares),
      [`POST ${sharesPath}`]: async (request) => {
        sent.push('POST')
        bodies.push(await request.json())
        shares = [reader, { ...waiting, role: (bodies.at(-1) as { role: 'Viewer' | 'Editor' }).role }]
        return Response.json({ id: 'share-b', token, expiresAt: '2026-12-23T12:00:00Z' }, { status: 201 })
      },
      [`PUT ${sharesPath}/share-a`]: async (request) => {
        const { role } = (await request.json()) as { role: 'Viewer' | 'Editor' }
        sent.push(`PUT share-a ${role}`)
        shares = shares.map((s) => (s.id === 'share-a' ? { ...s, role } : s))
        return new Response(null, { status: 204 })
      },
      [`DELETE ${sharesPath}/share-a`]: () => {
        sent.push('DELETE share-a')
        shares = shares.filter((s) => s.id !== 'share-a')
        return new Response(null, { status: 204 })
      },
      [`DELETE ${sharesPath}/share-b`]: () => {
        sent.push('DELETE share-b')
        shares = shares.filter((s) => s.id !== 'share-b')
        return new Response(null, { status: 204 })
      },
      ...extra,
    },
    true,
  )
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook]')).not.toBeNull())
  return app
}

async function openDialog(extra: Parameters<typeof open>[0] = {}) {
  const app = await open(extra)
  await chooseFromMenu(menuButton(app.root, 'More for this cookbook')!, 'Share')
  await vi.waitFor(() => expect(dialog()).not.toBeNull())
  return app
}

const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const hook = (name: string) => dialog()?.querySelector<HTMLElement>(`[data-cookbook-share-${name}]`) ?? null
const rows = () => [...dialog()!.querySelectorAll('[data-cookbook-share-row]')]
const text = (element: Element | null | undefined) => element?.textContent?.replace(/\s+/g, ' ').trim()

beforeEach(async () => {
  shares = [reader]
  sent = []
  bodies = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('sharing a cookbook', () => {
  it('opens with the choice Read or Edit, Read first and chosen, and lists who has it', async () => {
    await openDialog()

    expect(text(dialog()!.querySelector('[role="heading"], h2'))).toBe('Share this cookbook')
    expect([...dialog()!.querySelectorAll('[role="radio"]')].map((r) => text(r.closest('label')))).toEqual(['Read', 'Edit'])
    expect(text(dialog()!.querySelector('[role="radio"][aria-checked="true"]')!.closest('label'))).toBe('Read')
    expect(text(hook('read-line'))).toBe('They can read it, and not change it.')
    expect(hook('make')!.textContent).toContain('Make a link')
    await vi.waitFor(() => expect(rows()).toHaveLength(1))
    expect(text(rows()[0])).toContain('The Nguyens')
    expect(text(rows()[0])).toContain('Can read · added 16 December')
  })

  it('says what Edit allows, with an info popover, and makes a link to edit', async () => {
    await openDialog()
    ;[...dialog()!.querySelectorAll<HTMLElement>('[role="radio"]')].find((r) => text(r.closest('label')) === 'Edit')!.click()

    await vi.waitFor(() => expect(text(hook('edit-line'))).toContain('They can change its recipes, which are yours.'))
    expect(hook('read-line')).toBeNull()
    dialog()!.querySelector<HTMLElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(text(document.body.querySelector('[data-info-content]'))).toBe(
        'A change shows everywhere you use the recipe. Every save is in its history, so you can restore an earlier one.',
      ),
    )
    hook('make')!.click()

    await vi.waitFor(() => expect(bodies).toEqual([{ role: 'Editor' }]))
    await vi.waitFor(() => expect(rows()).toHaveLength(2))
    expect(text(rows()[1])).toContain('Link to edit, works until 23 December')
  })

  it('has Let them edit and Stop sharing in the row menu, and announces the role change', async () => {
    await openDialog()
    await vi.waitFor(() => expect(rows()).toHaveLength(1))
    const trigger = menuButton(dialog()!, 'More for The Nguyens')!

    await openMenu(trigger)
    expect(menuEntries().map((e) => text(e))).toEqual(['Let them edit', 'Stop sharing'])
    entryNamed('Let them edit')!.click()

    await vi.waitFor(() => expect(sent).toEqual(['PUT share-a Editor']))
    await vi.waitFor(() => expect(text(rows()[0])).toContain('Can edit · added 16 December'))
    expect(text(hook('announcement'))).toBe('The Nguyens can edit now.')
    await chooseFromMenu(menuButton(dialog()!, 'More for The Nguyens')!, 'Only let them read')
    await vi.waitFor(() => expect(text(hook('announcement'))).toBe('The Nguyens can only read now.'))
    expect(sent).toEqual(['PUT share-a Editor', 'PUT share-a Viewer'])
  })

  it('makes a link with the token after the hash, shown once, and lists the open link', async () => {
    await openDialog()
    hook('make')!.click()

    await vi.waitFor(() => expect(hook('link')).not.toBeNull())
    expect((hook('link') as HTMLInputElement).value).toBe(`${window.location.origin}/cookbooks/join#${token}`)
    expect(text(dialog())).toContain('It works once, for 7 days. You will not see it again.')
    await vi.waitFor(() => expect(rows()).toHaveLength(2))
    expect(text(rows()[1])).toContain('Link to read, works until 23 December')
    expect(text(rows()[1]!.querySelector('button'))).toBe('Withdraw')
    expect(sent).toEqual(['POST'])
  })

  it('copies the link and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    await openDialog()
    hook('make')!.click()
    await vi.waitFor(() => expect(hook('copy')).not.toBeNull())

    hook('copy')!.click()

    await vi.waitFor(() => expect(text(hook('announcement'))).toBe('The link was copied.'))
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/cookbooks/join#${token}`)
  })

  it('does not show the link again after the dialog is closed and opened', async () => {
    const app = await openDialog()
    hook('make')!.click()
    await vi.waitFor(() => expect(hook('link')).not.toBeNull())
    ;(hook('close') as HTMLElement).click()
    await vi.waitFor(() => expect(dialog()).toBeNull())

    await chooseFromMenu(menuButton(app.root, 'More for this cookbook')!, 'Share')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    expect(hook('link')).toBeNull()
  })

  it('stops sharing with a household and takes its row away', async () => {
    shares = [reader, waiting]
    await openDialog()
    await vi.waitFor(() => expect(rows()).toHaveLength(2))

    await chooseFromMenu(menuButton(dialog()!, 'More for The Nguyens')!, 'Stop sharing')

    await vi.waitFor(() => expect(rows()).toHaveLength(1))
    expect(sent).toEqual(['DELETE share-a'])
    expect(text(rows()[0])).toContain('Link to read')
  })

  it('withdraws an open link', async () => {
    shares = [waiting]
    await openDialog()
    await vi.waitFor(() => expect(rows()).toHaveLength(1))

    rows()[0]!.querySelector<HTMLButtonElement>('[data-cookbook-share-end]')!.click()

    await vi.waitFor(() => expect(sent).toEqual(['DELETE share-b']))
    await vi.waitFor(() => expect(rows()).toHaveLength(0))
  })

  it('says it needs a connection and disables its actions while offline', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await chooseFromMenu(menuButton(app.root, 'More for this cookbook')!, 'Share')
    await vi.waitFor(() => expect(dialog()).not.toBeNull())

    expect(text(hook('offline'))).toBe('Cookbooks need a connection. Check your connection and try again.')
    expect((hook('make') as HTMLButtonElement).disabled).toBe(true)
    expect(hook('make')!.getAttribute('aria-describedby')).toBe('cookbook-share-offline')
    expect(app.requests.some((r) => new URL(r.url).pathname === sharesPath)).toBe(false)
  })
})
