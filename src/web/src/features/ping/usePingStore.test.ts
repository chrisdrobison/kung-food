import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { api } from '@/api'
import { usePingStore } from './usePingStore'

const fetchStub = vi.fn<typeof fetch>()

beforeEach(() => {
  setActivePinia(createPinia())
  fetchStub.mockReset()
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
})

describe('usePingStore', () => {
  it('holds the message the API answers with', async () => {
    fetchStub.mockResolvedValue(Response.json({ message: 'pong' }))
    const store = usePingStore()
    await store.load()
    expect(store.message).toBe('pong')
    expect(store.error).toBeNull()
  })

  it('holds the problem when the API refuses', async () => {
    fetchStub.mockResolvedValue(
      Response.json({ title: 'Nope', status: 503, detail: 'Unavailable.' }, { status: 503 }),
    )
    const store = usePingStore()
    await store.load()
    expect(store.message).toBeNull()
    expect(store.error).toBe('Unavailable.')
  })
})
