import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { api } from '@/api'
import { problem } from '@/test/authFakes'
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
    fetchStub.mockResolvedValue(problem(500, 'oops', 'Broken.'))
    await store.load()
    expect(store.failed).toBe(true)
    expect(store.methods).toBeNull()
  })
})
