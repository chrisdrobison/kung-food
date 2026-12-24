import 'fake-indexeddb/auto'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { clearOffline } from '@/features/offline/offlineStore'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { stubContainerWidth } from '@/test/containerWidth'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { household, householdId } from '@/test/recipeFakes'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { findDialog, readText } from '@/test/queries'
import { makeListedCookbook } from '@/test/cookbookFakes'

const bakeId = '44444444-0000-4000-8000-000000000001'
const base = `/api/households/${householdId}`
const sharesPath = `${base}/cookbooks/${bakeId}/shares`
const token = 'dG9rZW50b2tlbnRva2VudG9rZW50b2tlbnRva2VudG9rZW4'
const publicPath = `${base}/cookbooks/${bakeId}/public-link`
const publicToken = 'cHVibGljcHVibGljcHVibGljcHVibGljcHVibGljcHVi'

type Share = { id: string; createdAt: string; role: 'Viewer' | 'Commenter' | 'Editor'; householdName?: string; acceptedAt?: string; expiresAt?: string }
let shares: Share[]
let sent: string[]
let bodies: unknown[]
let publicLink: string | null

const reader: Share = { id: 'share-a', role: 'Viewer', createdAt: '2026-12-10T10:00:00Z', householdName: 'The Nguyens', acceptedAt: '2026-12-16T12:00:00Z' }
const waiting: Share = { id: 'share-b', role: 'Viewer', createdAt: '2026-12-16T12:00:00Z', expiresAt: '2026-12-23T12:00:00Z' }

let mounted: { unmount: () => void } | null = null

async function open(extra: Record<string, (request: Request) => Response | Promise<Response>> = {}) {
  stubViewport(1360)
  stubContainerWidth(1120)
  const app = (mounted = await mountRoutedApp(
    `/cookbooks/${bakeId}`,
    {
      'GET /api/auth/me': () => Response.json(cook),
      'GET /api/households': () => Response.json([household]),
      [`GET ${base}/shared-cookbooks`]: () => Response.json([]),
      [`GET ${base}/cookbooks`]: () => Response.json([]),
      [`GET ${base}/cookbooks/${bakeId}`]: () => Response.json({ id: bakeId, name: 'Weeknights', recipes: [], sections: [] }),
      [`GET ${sharesPath}`]: () => Response.json(shares),
      [`GET ${publicPath}`]: () => Response.json({ path: publicLink, createdAt: publicLink ? '2026-12-16T09:30:00Z' : null }),
      [`PUT ${publicPath}`]: () => {
        sent.push('PUT public')
        publicLink ??= `/c/${publicToken}`
        return Response.json({ path: publicLink, createdAt: '2026-12-16T09:30:00Z' })
      },
      [`DELETE ${publicPath}`]: () => {
        sent.push('DELETE public')
        publicLink = null
        return new Response(null, { status: 204 })
      },
      [`POST ${sharesPath}`]: async (request) => {
        sent.push('POST')
        bodies.push(await request.json())
        shares = [reader, { ...waiting, role: (bodies.at(-1) as { role: 'Viewer' | 'Commenter' | 'Editor' }).role }]
        return Response.json({ id: 'share-b', token, expiresAt: '2026-12-23T12:00:00Z' }, { status: 201 })
      },
      [`PUT ${sharesPath}/share-a`]: async (request) => {
        const { role } = (await request.json()) as { role: 'Viewer' | 'Commenter' | 'Editor' }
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
  ))
  await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook]')).not.toBeNull())
  return app
}

const openPanel = async (app: { root: HTMLElement }) => {
  app.root.querySelector<HTMLButtonElement>('[data-cookbook-share-open]')!.click()
  await vi.waitFor(() => expect(findDialog()).not.toBeNull())
}
const findPublicBox = () => findDialog()?.querySelector<HTMLButtonElement>('[data-public-page-on] [role="checkbox"]') ?? null

async function openDialog(extra: Parameters<typeof open>[0] = {}) {
  const app = await open(extra)
  await openPanel(app)
  await vi.waitFor(() => expect(findPublicBox()!.disabled && !findDialog()!.querySelector('[data-public-page-problem]')).toBe(false))
  return app
}

const hook = (name: string) => findDialog()?.querySelector<HTMLElement>(`[data-cookbook-share-${name}]`) ?? null
const findCan = () => findDialog()!.querySelector<HTMLSelectElement>('select')!
const chooseCan = (value: string) => {
  findCan().value = value
  findCan().dispatchEvent(new Event('change', { bubbles: true }))
}
const findAllRows = () => [...findDialog()!.querySelectorAll('[data-cookbook-share-row]')]

beforeEach(async () => {
  shares = [reader]
  publicLink = null
  sent = []
  bodies = []
  localStorage.clear()
  await clearOffline()
})

afterEach(() => {
  mounted?.unmount()
  mounted = null
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
  document.body.innerHTML = ''
})

describe('sharing a cookbook', () => {
  it('opens with the choice Read, Comment or Edit, Read first and chosen, and lists who has it', async () => {
    await openDialog()

    expect(readText(findDialog()!.querySelector('[role="heading"], h2'))).toBe('Share Weeknights')
    expect([...findDialog()!.querySelectorAll('[role="radio"]')].map((r) => readText(r.closest('label')))).toEqual(['Read', 'Comment', 'Edit'])
    expect(readText(findDialog()!.querySelector('[role="radio"][aria-checked="true"]')!.closest('label'))).toBe('Read')
    expect(readText(hook('read-line'))).toBe('They can read it, and not change it.')
    expect(hook('make')!.textContent).toContain('Make a link')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))
    expect(readText(findAllRows()[0])).toContain('The Nguyens')
    expect(readText(findAllRows()[0])).toContain('Added 16 December')
    expect(findCan().selectedOptions[0]!.textContent).toBe('Can read')
  })

  it('says what Edit allows, with an info popover, and makes a link to edit', async () => {
    await openDialog()
    ;[...findDialog()!.querySelectorAll<HTMLElement>('[role="radio"]')].find((r) => readText(r.closest('label')) === 'Edit')!.click()

    await vi.waitFor(() => expect(readText(hook('edit-line'))).toContain('They can change its recipes, which are yours.'))
    expect(hook('read-line')).toBeNull()
    findDialog()!.querySelector<HTMLElement>('[data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        'They edit your recipes, not copies, so you see their changes too. If you do not like one, restore an earlier version from the recipe’s history.',
      ),
    )
    hook('make')!.click()

    await vi.waitFor(() => expect(bodies).toEqual([{ role: 'Editor' }]))
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(2))
    expect(readText(findAllRows()[1])).toContain('Link to edit, works until 23 December')
  })

  it('says what Comment allows and makes a link to comment', async () => {
    await openDialog()
    ;[...findDialog()!.querySelectorAll<HTMLElement>('[role="radio"]')].find((r) => readText(r.closest('label')) === 'Comment')!.click()

    await vi.waitFor(() => expect(readText(hook('comment-line'))).toBe('They can read it and comment on its recipes.'))
    expect(hook('read-line')).toBeNull()
    hook('make')!.click()

    await vi.waitFor(() => expect(bodies).toEqual([{ role: 'Commenter' }]))
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(2))
    expect(readText(findAllRows()[1])).toContain('Link to comment, works until 23 December')
  })

  it('saves what a household may do at once, and announces each change', async () => {
    await openDialog()
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))
    expect(readText(findDialog()!.querySelector(`label[for="${findCan().id}"]`))).toBe('What The Nguyens can do')
    expect([...findCan().options].map((o) => o.textContent)).toEqual(['Can read', 'Can comment', 'Can edit'])

    chooseCan('Commenter')

    await vi.waitFor(() => expect(readText(hook('announcement'))).toBe('The Nguyens can comment now.'))
    await vi.waitFor(() => expect(findCan().disabled).toBe(false))
    chooseCan('Editor')
    await vi.waitFor(() => expect(readText(hook('announcement'))).toBe('The Nguyens can edit now.'))
    await vi.waitFor(() => expect(findCan().disabled).toBe(false))
    chooseCan('Viewer')
    await vi.waitFor(() => expect(readText(hook('announcement'))).toBe('The Nguyens can only read now.'))
    expect(sent).toEqual(['PUT share-a Commenter', 'PUT share-a Editor', 'PUT share-a Viewer'])
  })

  it('shows what the server still has when a change of what they may do is refused', async () => {
    await openDialog({ [`PUT ${sharesPath}/share-a`]: () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))

    chooseCan('Editor')

    await expectToast('Something went wrong.')
    await vi.waitFor(() => expect(findCan().value).toBe('Viewer'))
  })

  it('makes a link with the token after the hash, shown once, and lists the open link', async () => {
    await openDialog()
    hook('make')!.click()

    await vi.waitFor(() => expect(hook('link')).not.toBeNull())
    expect((hook('link') as HTMLInputElement).value).toBe(`${window.location.origin}/cookbooks/join#${token}`)
    expect(readText(findDialog())).toContain('It works once, for 7 days. You will not see it again.')
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(2))
    expect(readText(findAllRows()[1])).toContain('Link to read, works until 23 December')
    expect(readText(findAllRows()[1]!.querySelector('button'))).toBe('Withdraw')
    expect(sent).toEqual(['POST'])
  })

  it('copies the link and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    await openDialog()
    hook('make')!.click()
    await vi.waitFor(() => expect(hook('copy')).not.toBeNull())

    hook('copy')!.click()

    await vi.waitFor(() => expect(readText(hook('announcement'))).toBe('The link was copied.'))
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/cookbooks/join#${token}`)
  })

  it('does not show the link again after the dialog is closed and opened', async () => {
    const app = await openDialog()
    hook('make')!.click()
    await vi.waitFor(() => expect(hook('link')).not.toBeNull())
    ;(hook('close') as HTMLElement).click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openPanel(app)

    expect(hook('link')).toBeNull()
  })

  const findQuestion = () => [...document.body.querySelectorAll('[role="dialog"]')].find((d) => readText(d)?.includes('Stop sharing with The Nguyens?'))
  const askToStop = async () => {
    findDialog()!.querySelector<HTMLButtonElement>('button[aria-label="Stop sharing with The Nguyens"]')!.click()
    await vi.waitFor(() => expect(findQuestion()).toBeDefined())
  }

  it('asks before stopping, and Cancel keeps the household', async () => {
    await openDialog()
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))

    await askToStop()

    expect(readText(findQuestion())).toContain('They will need a new link to see it again.')
    ;[...findQuestion()!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.click()
    await vi.waitFor(() => expect(findQuestion()).toBeUndefined())
    expect(sent).toEqual([])
  })

  it('stops sharing after the question, takes the row away and the name off the page', async () => {
    shares = [reader, waiting]
    let names = ['The Nguyens']
    const app = await open({
      [`GET ${base}/cookbooks`]: () => Response.json([makeListedCookbook(bakeId, 'Weeknights', { sharedWith: names })]),
      [`DELETE ${sharesPath}/share-a`]: () => {
        names = []
        sent.push('DELETE share-a')
        shares = shares.filter((s) => s.id !== 'share-a')
        return new Response(null, { status: 204 })
      },
    })
    await vi.waitFor(() => expect(readText(app.root.querySelector('[data-cookbook-shared]'))).toBe('· Shared with The Nguyens'))
    await openPanel(app)
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(2))
    await askToStop()

    ;[...findQuestion()!.querySelectorAll('button')].find((b) => readText(b) === 'Stop sharing')!.click()

    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))
    expect(sent).toEqual(['DELETE share-a'])
    expect(readText(findAllRows()[0])).toContain('Link to read')
    await vi.waitFor(() => expect(app.root.querySelector('[data-cookbook-shared]')).toBeNull())
  })

  it('withdraws an open link', async () => {
    shares = [waiting]
    await openDialog()
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(1))

    findAllRows()[0]!.querySelector<HTMLButtonElement>('[data-cookbook-share-end]')!.click()

    await vi.waitFor(() => expect(sent).toEqual(['DELETE share-b']))
    await vi.waitFor(() => expect(findAllRows()).toHaveLength(0))
  })

  it('says it needs a connection and disables its actions while offline', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await openPanel(app)

    expect(readText(hook('offline'))).toBe('Cookbooks need a connection. Check your connection and try again.')
    expect((hook('make') as HTMLButtonElement).disabled).toBe(true)
    expect(hook('make')!.getAttribute('aria-describedby')).toBe('cookbook-share-offline')
    expect(app.requests.some((r) => new URL(r.url).pathname === sharesPath)).toBe(false)
  })
})

describe('the public page of a cookbook', () => {
  const section = () => findDialog()!.querySelector<HTMLElement>('[data-public-page]')!
  const part = (name: string) => section().querySelector<HTMLElement>(`[data-public-page-${name}]`)
  const link = () => part('link') as HTMLInputElement | null

  it('comes after Another household and says who can read it', async () => {
    await openDialog()

    expect([...findDialog()!.querySelectorAll('h3')].map((h) => readText(h))).toEqual(['Another household', 'Has it now'])
    expect(readText(section().querySelector('label'))).toBe('Public page')
    expect(readText(section())).toContain('Anyone with the link can read it, without an account.')
    findDialog()!.querySelector<HTMLElement>('[data-public-page] [data-info]')!.click()
    await vi.waitFor(() =>
      expect(readText(document.body.querySelector('[data-info-content]'))).toBe(
        "Use it to share this cookbook with people who do not use Kung Food. It shows the recipes with their photos and notes, and changes you make show there too. Your household's name, your tags and the record of what you cooked are left out. Search engines are asked not to list it.",
      ),
    )
  })

  it('is a box that is off while the page is off, and on shows the link with Copy link and Open page', async () => {
    await openDialog()
    expect(findPublicBox()!.getAttribute('aria-checked')).toBe('false')
    expect(link()).toBeNull()

    findPublicBox()!.click()

    await vi.waitFor(() => expect(link()).not.toBeNull())
    expect(findPublicBox()!.getAttribute('aria-checked')).toBe('true')
    expect(link()!.value).toBe(`${window.location.origin}/c/${publicToken}`)
    expect(link()!.readOnly).toBe(true)
    expect(readText(part('copy'))).toBe('Copy link')
    const open = part('open') as HTMLAnchorElement
    expect(readText(open)).toBe('Open page')
    expect(open.getAttribute('href')).toBe(`${window.location.origin}/c/${publicToken}`)
    expect(open.getAttribute('target')).toBe('_blank')
    expect(readText(part('announcement'))).toBe('Public page on.')
    expect(document.activeElement).toBe(link())
  })

  it('stays unticked until the server has turned the page on', async () => {
    await openDialog({ [`PUT ${publicPath}`]: () => new Promise<Response>(() => {}) })

    findPublicBox()!.click()

    await vi.waitFor(() => expect(findPublicBox()!.disabled).toBe(true))
    expect(findPublicBox()!.getAttribute('aria-checked')).toBe('false')
  })

  it('shows the same link when the dialog is opened again', async () => {
    publicLink = `/c/${publicToken}`
    const app = await openDialog()
    await vi.waitFor(() => expect(link()?.value).toBe(`${window.location.origin}/c/${publicToken}`))
    ;(hook('close') as HTMLElement).click()
    await vi.waitFor(() => expect(findDialog()).toBeNull())

    await openPanel(app)

    await vi.waitFor(() => expect(link()?.value).toBe(`${window.location.origin}/c/${publicToken}`))
    expect(sent).toEqual([])
  })

  it('asks before turning it off, and Cancel leaves it on', async () => {
    publicLink = `/c/${publicToken}`
    await openDialog()
    await vi.waitFor(() => expect(findPublicBox()!.getAttribute('aria-checked')).toBe('true'))

    findPublicBox()!.click()

    await vi.waitFor(() => expect(readText(document.body.querySelector('[data-public-page-warning]'))).toBe('The link stops working. Turning it on again makes a new one.'))
    const question = [...document.body.querySelectorAll('[role="dialog"]')].find((d) => readText(d)?.includes('Turn off the public page?'))
    expect(question).toBeDefined()
    ;[...question!.querySelectorAll('button')].find((b) => readText(b) === 'Cancel')!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-public-page-warning]')).toBeNull())
    expect(link()).not.toBeNull()
    expect(findPublicBox()!.getAttribute('aria-checked')).toBe('true')
    expect(sent).toEqual([])
  })

  it('turns it off after the question, says so, and the box is unticked', async () => {
    publicLink = `/c/${publicToken}`
    await openDialog()
    await vi.waitFor(() => expect(findPublicBox()!.getAttribute('aria-checked')).toBe('true'))
    findPublicBox()!.click()
    await vi.waitFor(() => expect(document.body.querySelector('[data-public-page-off-confirm]')).not.toBeNull())

    document.body.querySelector<HTMLElement>('[data-public-page-off-confirm]')!.click()

    await vi.waitFor(() => expect(document.body.querySelector('[data-public-page-off-confirm]')).toBeNull())
    expect(findPublicBox()!.getAttribute('aria-checked')).toBe('false')
    expect(sent).toEqual(['DELETE public'])
    expect(link()).toBeNull()
    expect(readText(part('announcement'))).toBe('Public page off.')
  })

  it('copies the link and says it did', async () => {
    const writeText = vi.fn().mockResolvedValue(undefined)
    vi.stubGlobal('navigator', { ...navigator, onLine: true, clipboard: { writeText } })
    publicLink = `/c/${publicToken}`
    await openDialog()
    await vi.waitFor(() => expect(part('copy')).not.toBeNull())

    part('copy')!.click()

    await vi.waitFor(() => expect(readText(part('announcement'))).toBe('The link was copied.'))
    expect(writeText).toHaveBeenCalledWith(`${window.location.origin}/c/${publicToken}`)
  })

  it('shows the problem when the link cannot be read, as the dialog does for shares', async () => {
    await openDialog({ [`GET ${publicPath}`]: () => Response.json({ type: 'urn:kungfood:problem:no-such-cookbook', title: 'No such cookbook', status: 404, detail: 'There is no cookbook with that id in this household.' }, { status: 404, headers: { 'Content-Type': 'application/problem+json' } }) })

    await vi.waitFor(() => expect(readText(part('problem'))).toContain('There is no cookbook with that id in this household.'))
    expect(findPublicBox()!.disabled).toBe(true)
  })

  it('is online only: the box is disabled while offline, with no request made', async () => {
    const app = await open()
    vi.stubGlobal('navigator', { ...navigator, onLine: false })
    window.dispatchEvent(new Event('offline'))
    await openPanel(app)

    expect(findPublicBox()!.disabled).toBe(true)
    expect(findPublicBox()!.getAttribute('aria-describedby')).toBe('cookbook-share-offline')
    expect(app.requests.some((r) => new URL(r.url).pathname === publicPath)).toBe(false)
  })
})
