import { vi } from 'vitest'

/** Stubs a browser passkey prompt the test controls; call restore() to remove it. */
export function stubPasskeyBrowser() {
  const credentials = {
    create: vi.fn().mockResolvedValue({ toJSON: () => ({ id: 'new-passkey', type: 'public-key' }) }),
    get: vi.fn().mockResolvedValue({ toJSON: () => ({ id: 'existing-passkey', type: 'public-key' }) }),
  }
  vi.stubGlobal(
    'PublicKeyCredential',
    Object.assign(function PublicKeyCredential() {}, {
      parseCreationOptionsFromJSON: (json: unknown) => json,
      parseRequestOptionsFromJSON: (json: unknown) => json,
    }),
  )
  Object.defineProperty(navigator, 'credentials', { configurable: true, value: credentials })
  return {
    ...credentials,
    restore() {
      vi.unstubAllGlobals()
      Reflect.deleteProperty(navigator, 'credentials')
    },
  }
}

export function makeProblemResponse(status: number, slug: string, detail: string) {
  return Response.json(
    { type: `urn:kungfood:problem:${slug}`, title: slug, status, detail },
    { status, headers: { 'Content-Type': 'application/problem+json' } },
  )
}

export const cook = { id: '7d6b0b1e-0000-4000-8000-000000000001', email: 'cook@example.com', displayName: 'Cook', isInstanceAdmin: false }
