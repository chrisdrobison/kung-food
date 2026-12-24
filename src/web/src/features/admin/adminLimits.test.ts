import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { cook, makeProblemResponse } from '@/test/authFakes'
import { mountRoutedApp } from '@/test/mountRoutedApp'
import { expectToast } from '@/test/toasts'
import { stubViewport } from '@/test/viewport'
import { readText } from '@/test/queries'

const apps: { unmount(): void }[] = []
let saved: unknown[]

const open = async (extra: Record<string, (request: Request) => Response | Promise<Response>> = {}, path = '/admin/limits') => {
  const app = await mountRoutedApp(
    path,
    {
      'GET /api/auth/me': () => Response.json({ ...cook, isInstanceAdmin: true }),
      'GET /api/auth/providers': () => Response.json({ google: false }),
      'GET /api/admin/settings': () => Response.json({ modelBudgetUsd: 5, storageQuotaMb: 500, modelCeilingUsd: 20 }),
      'GET /api/admin/overview': () => Response.json({ spendUsd: 7.65 }),
      'PUT /api/admin/settings': async (request) => {
        saved.push(await request.json())
        return new Response(null, { status: 204 })
      },
      ...extra,
    },
    true,
  )
  apps.push(app)
  return app
}

type Mounted = Awaited<ReturnType<typeof open>>

const findField = (app: Mounted, name: 'budget' | 'storage' | 'ceiling') => app.root.querySelector<HTMLInputElement>(`input[name="${name}"]`)!
const findSave = (app: Mounted) => app.button('Save')

beforeEach(() => {
  localStorage.clear()
  stubViewport(1280)
  saved = []
})
afterEach(() => apps.splice(0).forEach((app) => app.unmount()))

describe('the Limits page', () => {
  it('has a row for each limit with its field, storage in GB, and Save off', async () => {
    const app = await open()

    expect(app.root.querySelector('h1')?.textContent).toBe('Limits')
    expect([...app.root.querySelectorAll('h2')].map(readText)).toEqual(['AI per household', 'Storage per household', 'AI for the whole server'])
    expect(readText(app.root)).toContain('$7.65 used so far this month.')
    expect([findField(app, 'budget').value, findField(app, 'storage').value, findField(app, 'ceiling').value]).toEqual(['5', '0.488', '20'])
    expect(findSave(app).disabled).toBe(true)
  })

  it('is where the Settings address goes', async () => {
    const app = await open({}, '/admin/settings')

    expect(app.where().path).toBe('/admin/limits')
  })

  it('keeps the saved storage when only another field changes', async () => {
    const app = await open()

    app.type(findField(app, 'budget'), '6')
    await app.settle()
    findSave(app).click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 6, storageQuotaMb: 500, modelCeilingUsd: 20 }])
    await vi.waitFor(() => expect(document.body.textContent).toContain('Saved.'))
    expect(findSave(app).disabled).toBe(true)
  })

  it('turns typed gigabytes into whole megabytes, and an emptied server limit into none', async () => {
    const app = await open()

    app.type(findField(app, 'storage'), '0.5')
    app.type(findField(app, 'ceiling'), '')
    await app.settle()
    findSave(app).click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 5, storageQuotaMb: 512, modelCeilingUsd: null }])
  })

  it('turns the storage field off with No limit and saves none', async () => {
    const app = await open()

    app.root.querySelector<HTMLElement>('[role="checkbox"]')!.click()
    await app.settle()
    expect(findField(app, 'storage').disabled).toBe(true)
    findSave(app).click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 5, storageQuotaMb: null, modelCeilingUsd: 20 }])
  })

  it.each([
    ['budget', ''],
    ['storage', '0'],
    ['storage', '1025'],
    ['ceiling', 'lots'],
  ] as const)('cannot save %s as “%s”', async (name, value) => {
    const app = await open()

    app.type(findField(app, name), value)
    await app.settle()

    expect(findSave(app).disabled).toBe(true)
  })

  it.each(
    (['budget', 'ceiling'] as const).flatMap((name) => ['-1', '4.555', '10001', '1e3', '0x10', 'Infinity'].map((value) => [name, value] as const)),
  )('cannot save %s as “%s”, which the server would refuse', async (name, value) => {
    const app = await open()

    app.type(findField(app, name), value)
    await app.settle()

    expect(findSave(app).disabled).toBe(true)
  })

  it.each(['10000', '6.', '.5', ' 4.55 '])('can save a budget of “%s”', async (value) => {
    const app = await open()

    app.type(findField(app, 'budget'), value)
    await app.settle()

    expect(findSave(app).disabled).toBe(false)
  })

  it('keeps what is typed while saving, with Save on for it', async () => {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({ 'PUT /api/admin/settings': async () => (await passed, new Response(null, { status: 204 })) })
    app.type(findField(app, 'budget'), '6.00')
    await app.settle()
    findSave(app).click()
    await app.settle()
    app.type(findField(app, 'ceiling'), '30')

    release()

    await vi.waitFor(() => expect(findField(app, 'budget').value).toBe('6'))
    expect(findField(app, 'ceiling').value).toBe('30')
    expect(findSave(app).disabled).toBe(false)
  })

  it('tells of a save refused after the page was left', async () => {
    let release = () => {}
    const passed = new Promise<void>((resolve) => (release = resolve))
    const app = await open({ 'PUT /api/admin/settings': async () => (await passed, makeProblemResponse(500, 'server-error', 'Broken.')) })
    app.type(findField(app, 'budget'), '6')
    await app.settle()
    findSave(app).click()
    await app.settle()
    await app.router.push('/admin/accounts')

    release()

    await expectToast('Limits: Broken.')
  })

  it('sends a storage nobody touched as it was loaded, though its gigabytes are rounded', async () => {
    const app = await open({ 'GET /api/admin/settings': () => Response.json({ modelBudgetUsd: 5, storageQuotaMb: 21, modelCeilingUsd: 20 }) })
    app.type(findField(app, 'budget'), '6')
    await app.settle()

    findSave(app).click()
    await app.settle()

    expect(saved).toEqual([{ modelBudgetUsd: 6, storageQuotaMb: 21, modelCeilingUsd: 20 }])
  })

  it('shows the server’s refusal', async () => {
    const app = await open({ 'PUT /api/admin/settings': () => makeProblemResponse(400, 'budget-invalid', 'A budget is from $0 to $10,000, in whole cents.') })

    app.type(findField(app, 'budget'), '6')
    await app.settle()
    findSave(app).click()

    await expectToast('A budget is from $0 to $10,000, in whole cents.')
  })

  it('says so when the limits cannot be loaded', async () => {
    const app = await open({ 'GET /api/admin/settings': () => makeProblemResponse(500, 'server-error', 'Something went wrong.') })

    expect(readText(app.root)).toContain('Could not load the limits.')
    expect(app.root.querySelector('input')).toBeNull()
  })
})
