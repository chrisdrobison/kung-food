import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { api } from '@/api'
import { makeProblemResponse } from '@/test/authFakes'
import { useProvidersStore } from './useProvidersStore'

const fetchStub = vi.fn<typeof fetch>()

beforeEach(() => {
  setActivePinia(createPinia())
  fetchStub.mockReset()
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
})

describe('providers store', () => {
  it('offers nothing until the server has answered', () => {
    expect(useProvidersStore().google).toBe(false)
  })

  it('offers Google when the server says it is set up', async () => {
    fetchStub.mockResolvedValue(Response.json({ google: true }))
    const providers = useProvidersStore()
    await providers.load()
    expect(providers.google).toBe(true)
  })

  it('offers nothing when the server says Google is not set up', async () => {
    fetchStub.mockResolvedValue(Response.json({ google: false }))
    const providers = useProvidersStore()
    await providers.load()
    expect(providers.google).toBe(false)
  })

  it.each([
    ['offline', () => Promise.reject(new TypeError('Failed to fetch'))],
    ['failing', () => Promise.resolve(makeProblemResponse(500, 'oops', 'Broken.'))],
  ])('offers nothing and throws nothing when the request is %s', async (_name, answer) => {
    fetchStub.mockImplementation(answer)
    const providers = useProvidersStore()
    await expect(providers.load()).resolves.toBeUndefined()
    expect(providers.google).toBe(false)
  })

  it('offers a password reset only when the server says it can send email', async () => {
    fetchStub.mockResolvedValue(Response.json({ google: false, passwordReset: true }))
    const providers = useProvidersStore()
    expect(providers.passwordReset).toBe(false)
    await providers.load()
    expect(providers.passwordReset).toBe(true)
    expect(providers.google).toBe(false)
  })

  it('offers no password reset when the server cannot be asked', async () => {
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    const providers = useProvidersStore()
    await providers.load()
    expect(providers.passwordReset).toBe(false)
  })

  it('asks again after a failure', async () => {
    fetchStub.mockRejectedValueOnce(new TypeError('Failed to fetch'))
    const providers = useProvidersStore()
    await providers.load()
    fetchStub.mockResolvedValue(Response.json({ google: true }))
    await providers.load()
    expect(providers.google).toBe(true)
  })
})
