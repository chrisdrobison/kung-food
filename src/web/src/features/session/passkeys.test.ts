import { afterEach, describe, expect, it, vi } from 'vitest'
import { createPasskey, getPasskey, isPasskeySupported, PasskeyError } from './passkeys'

const credentials = { create: vi.fn(), get: vi.fn() }

function stubPasskeyBrowserWith(statics: Record<string, unknown> = {}) {
  vi.stubGlobal('PublicKeyCredential', Object.assign(function PublicKeyCredential() {}, statics))
  Object.defineProperty(navigator, 'credentials', { configurable: true, value: credentials })
}

afterEach(() => {
  vi.unstubAllGlobals()
  Reflect.deleteProperty(navigator, 'credentials')
  credentials.create.mockReset()
  credentials.get.mockReset()
})

const creation = {
  rp: { id: 'localhost', name: 'Kung Food' },
  user: { id: 'AQID', name: 'cook@example.com', displayName: 'Cook' },
  challenge: 'BAUG',
  pubKeyCredParams: [{ type: 'public-key', alg: -7 }],
}

async function catchApiProblem(attempt: Promise<unknown>) {
  const error = await attempt.catch((e: unknown) => e)
  expect(error).toBeInstanceOf(PasskeyError)
  return error as PasskeyError
}

describe('passkeys', () => {
  it('is unsupported without the WebAuthn API, and says so in words', async () => {
    expect(isPasskeySupported()).toBe(false)
    const error = await catchApiProblem(createPasskey(creation))
    expect(error.kind).toBe('unsupported')
    expect(error.message).toMatch(/passkeys/i)
    expect((await catchApiProblem(getPasskey({ challenge: 'BAUG' }))).kind).toBe('unsupported')
  })

  it('hands the platform-parsed options to the browser and returns the credential as JSON', async () => {
    const parsed = { challenge: new Uint8Array([4, 5, 6]).buffer }
    const parse = vi.fn().mockReturnValue(parsed)
    stubPasskeyBrowserWith({ parseCreationOptionsFromJSON: parse })
    credentials.create.mockResolvedValue({ toJSON: () => ({ id: 'abc', type: 'public-key' }) })

    expect(isPasskeySupported()).toBe(true)
    await expect(createPasskey(creation)).resolves.toEqual({ id: 'abc', type: 'public-key', clientExtensionResults: {} })
    expect(parse).toHaveBeenCalledWith(creation)
    expect(credentials.create).toHaveBeenCalledWith({ publicKey: parsed })
  })

  it('converts base64url fields itself when the browser cannot parse options', async () => {
    stubPasskeyBrowserWith()
    credentials.create.mockResolvedValue({
      id: 'abc',
      rawId: new Uint8Array([1, 2, 3]).buffer,
      type: 'public-key',
      response: {
        clientDataJSON: new Uint8Array([251, 255]).buffer,
        attestationObject: new Uint8Array([7]).buffer,
        getTransports: () => ['internal'],
      },
      getClientExtensionResults: () => ({}),
    })

    const sent = await createPasskey({
      ...creation,
      excludeCredentials: [{ type: 'public-key', id: 'AQID' }],
    })

    const publicKey = credentials.create.mock.calls[0]![0].publicKey
    expect([...new Uint8Array(publicKey.challenge)]).toEqual([4, 5, 6])
    expect([...new Uint8Array(publicKey.user.id)]).toEqual([1, 2, 3])
    expect([...new Uint8Array(publicKey.excludeCredentials[0].id)]).toEqual([1, 2, 3])
    expect(sent).toMatchObject({
      id: 'abc',
      rawId: 'AQID',
      type: 'public-key',
      response: { clientDataJSON: '-_8', attestationObject: 'Bw', transports: ['internal'] },
      clientExtensionResults: {},
    })
  })

  it('signs in with a credential request and returns the assertion as JSON', async () => {
    const parse = vi.fn().mockReturnValue({ challenge: new ArrayBuffer(1) })
    stubPasskeyBrowserWith({ parseRequestOptionsFromJSON: parse })
    credentials.get.mockResolvedValue({ toJSON: () => ({ id: 'abc' }) })

    await expect(getPasskey({ challenge: 'BAUG', rpId: 'localhost' })).resolves.toEqual({ id: 'abc', clientExtensionResults: {} })
    expect(credentials.get).toHaveBeenCalledWith({ publicKey: { challenge: expect.any(ArrayBuffer) } })
  })

  it('serialises an assertion itself when the browser cannot', async () => {
    stubPasskeyBrowserWith()
    credentials.get.mockResolvedValue({
      id: 'abc',
      rawId: new Uint8Array([1]).buffer,
      type: 'public-key',
      response: {
        clientDataJSON: new Uint8Array([1]).buffer,
        authenticatorData: new Uint8Array([2]).buffer,
        signature: new Uint8Array([3]).buffer,
        userHandle: null,
      },
      getClientExtensionResults: () => ({}),
    })

    const sent = await getPasskey({ challenge: 'BAUG', allowCredentials: [{ type: 'public-key', id: 'AQID' }] })
    expect(sent).toMatchObject({
      id: 'abc',
      response: { authenticatorData: 'Ag', signature: 'Aw', userHandle: null },
    })
  })

  it('adds the extension results a password manager leaves out of its JSON', async () => {
    stubPasskeyBrowserWith()
    credentials.create.mockResolvedValue({
      toJSON: () => ({ id: 'abc', rawId: 'AQ', type: 'public-key', response: { clientDataJSON: 'AQ' } }),
    })

    expect(await createPasskey(creation)).toEqual({
      id: 'abc',
      rawId: 'AQ',
      type: 'public-key',
      response: { clientDataJSON: 'AQ' },
      clientExtensionResults: {},
    })
  })

  it('serialises a new passkey itself when a password manager breaks toJSON', async () => {
    stubPasskeyBrowserWith()
    credentials.create.mockResolvedValue({
      id: 'abc',
      rawId: new Uint8Array([1]).buffer,
      type: 'public-key',
      authenticatorAttachment: 'platform',
      response: {
        clientDataJSON: new Uint8Array([1]).buffer,
        attestationObject: new Uint8Array([2]).buffer,
        getTransports: () => ['internal'],
      },
      getClientExtensionResults: () => ({}),
      toJSON() {
        throw new TypeError('Illegal invocation')
      },
    })

    expect(await createPasskey(creation)).toMatchObject({
      id: 'abc',
      rawId: 'AQ',
      type: 'public-key',
      response: { clientDataJSON: 'AQ', attestationObject: 'Ag', transports: ['internal'] },
    })
  })

  it('treats a dismissed or timed-out prompt as cancelled', async () => {
    stubPasskeyBrowserWith({ parseCreationOptionsFromJSON: () => ({}) })
    credentials.create.mockRejectedValue(new DOMException('dismissed', 'NotAllowedError'))
    const error = await catchApiProblem(createPasskey(creation))
    expect(error.kind).toBe('cancelled')
    expect(error.message).not.toMatch(/NotAllowedError|dismissed/)
  })

  it('says when this device already holds a passkey for the site', async () => {
    stubPasskeyBrowserWith({ parseCreationOptionsFromJSON: () => ({}) })
    credentials.create.mockRejectedValue(new DOMException('exists', 'InvalidStateError'))
    const error = await catchApiProblem(createPasskey(creation))
    expect(error.kind).toBe('failed')
    expect(error.message).toMatch(/already/i)
  })

  it('gives a plain message for any other failure, never the raw error', async () => {
    stubPasskeyBrowserWith({ parseRequestOptionsFromJSON: () => ({}) })
    credentials.get.mockRejectedValue(new Error('ECONNRESET deep inside the authenticator'))
    const error = await catchApiProblem(getPasskey({ challenge: 'BAUG' }))
    expect(error.kind).toBe('failed')
    expect(error.message).not.toMatch(/ECONNRESET/)
  })

  it('fails plainly when the browser returns no credential', async () => {
    stubPasskeyBrowserWith({ parseRequestOptionsFromJSON: () => ({}) })
    credentials.get.mockResolvedValue(null)
    expect((await catchApiProblem(getPasskey({ challenge: 'BAUG' }))).kind).toBe('failed')
  })
})
