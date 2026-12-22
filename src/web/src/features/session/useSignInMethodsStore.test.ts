import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { api } from '@/api'
import { makeProblemResponse } from '@/test/authFakes'
import { useSignInMethodsStore } from './useSignInMethodsStore'

const fetchStub = vi.fn<typeof fetch>()

beforeEach(() => {
  setActivePinia(createPinia())
  fetchStub.mockReset()
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
})

describe('sign-in methods store', () => {
  it('lists the passkeys and no linked Google for a passkey account', async () => {
    fetchStub.mockResolvedValue(Response.json({ passkeys: 1, externalLogins: [] }))
    const store = useSignInMethodsStore()
    await store.load()
    expect(store.methods?.passkeys).toBe(1)
    expect(store.googleLinked).toBe(false)
  })

  it('knows Google is linked', async () => {
    fetchStub.mockResolvedValue(
      Response.json({ passkeys: 1, externalLogins: [{ provider: 'google', subject: 'sub-1', linkedAt: '2026-12-07T10:00:00Z' }] }),
    )
    const store = useSignInMethodsStore()
    await store.load()
    expect(store.googleLinked).toBe(true)
  })

  it('says it failed, and keeps no stale list, when the API refuses', async () => {
    fetchStub.mockResolvedValue(Response.json({ passkeys: 1, externalLogins: [] }))
    const store = useSignInMethodsStore()
    await store.load()
    fetchStub.mockResolvedValue(makeProblemResponse(500, 'oops', 'Broken.'))
    await store.load()
    expect(store.failed).toBe(true)
    expect(store.methods).toBeNull()
  })

  it('knows whether the account has a password', async () => {
    fetchStub.mockResolvedValue(Response.json({ passkeys: 1, externalLogins: [], password: true }))
    const store = useSignInMethodsStore()
    await store.load()
    expect(store.hasPassword).toBe(true)
  })

  it('sends the current and new password, then reads the methods again', async () => {
    fetchStub.mockResolvedValueOnce(new Response(null, { status: 204 }))
    fetchStub.mockResolvedValueOnce(Response.json({ passkeys: 1, externalLogins: [], password: true }))
    const store = useSignInMethodsStore()

    await store.setPassword('old password here', 'new password here')

    const sent = fetchStub.mock.calls[0]![0] as Request
    expect(sent.method).toBe('PUT')
    expect(await sent.json()).toEqual({ currentPassword: 'old password here', newPassword: 'new password here' })
    expect(store.hasPassword).toBe(true)
  })

  it('reads the methods again even when removing the password is refused', async () => {
    fetchStub.mockResolvedValueOnce(makeProblemResponse(409, 'last-sign-in-method', 'This is the only way to sign in, so it cannot be removed.'))
    fetchStub.mockResolvedValueOnce(Response.json({ passkeys: 0, externalLogins: [], password: true }))
    const store = useSignInMethodsStore()

    await expect(store.removePassword()).rejects.toMatchObject({ status: 409 })
    expect(store.hasPassword).toBe(true)
  })
})
