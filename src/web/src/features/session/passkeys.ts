export type PasskeyFailureKind = 'unsupported' | 'cancelled' | 'failed'

export class PasskeyError extends Error {
  readonly kind: PasskeyFailureKind

  constructor(kind: PasskeyFailureKind, message: string) {
    super(message)
    this.name = 'PasskeyError'
    this.kind = kind
  }
}

type Json = Record<string, unknown>
type Descriptor = { id: string } & Json

export function passkeysSupported() {
  return typeof PublicKeyCredential !== 'undefined' && typeof navigator !== 'undefined' && Boolean(navigator.credentials)
}

export async function createPasskey(options: unknown): Promise<unknown> {
  const publicKey = creationOptions(options as Json)
  const credential = await ask(() => navigator.credentials.create({ publicKey }), 'create')
  return serialise(credential)
}

export async function getPasskey(options: unknown): Promise<unknown> {
  const publicKey = requestOptions(options as Json)
  const credential = await ask(() => navigator.credentials.get({ publicKey }), 'get')
  return serialise(credential)
}

export const unsupportedMessage =
  'This browser cannot use passkeys. Open Kung Food in a recent Chrome, Safari, Edge or Firefox.'

export function requirePasskeys() {
  if (!passkeysSupported()) throw new PasskeyError('unsupported', unsupportedMessage)
}

async function ask(prompt: () => Promise<Credential | null>, action: 'create' | 'get') {
  requirePasskeys()
  try {
    const credential = await prompt()
    if (credential) return credential
  } catch (error) {
    throw describe(error, action)
  }
  throw new PasskeyError('failed', 'Your device did not return a passkey. Try again.')
}

function describe(error: unknown, action: 'create' | 'get') {
  const name = error instanceof DOMException ? error.name : ''
  if (name === 'NotAllowedError' || name === 'AbortError')
    return new PasskeyError('cancelled', 'The passkey prompt was closed or timed out. Try again when you are ready.')
  if (name === 'InvalidStateError')
    return new PasskeyError('failed', 'This device already has a passkey for Kung Food. Sign in with it instead.')
  return new PasskeyError(
    'failed',
    action === 'create'
      ? 'Your device could not create a passkey. Try again.'
      : 'Your device could not use a passkey. Try again.',
  )
}

function creationOptions(json: Json): PublicKeyCredentialCreationOptions {
  if (typeof PublicKeyCredential !== 'undefined' && PublicKeyCredential.parseCreationOptionsFromJSON)
    return PublicKeyCredential.parseCreationOptionsFromJSON(json as never)
  const user = json.user as Descriptor
  return {
    ...json,
    challenge: toBuffer(json.challenge as string),
    user: { ...user, id: toBuffer(user.id) },
    excludeCredentials: descriptors(json.excludeCredentials),
  } as unknown as PublicKeyCredentialCreationOptions
}

function requestOptions(json: Json): PublicKeyCredentialRequestOptions {
  if (typeof PublicKeyCredential !== 'undefined' && PublicKeyCredential.parseRequestOptionsFromJSON)
    return PublicKeyCredential.parseRequestOptionsFromJSON(json as never)
  return {
    ...json,
    challenge: toBuffer(json.challenge as string),
    allowCredentials: descriptors(json.allowCredentials),
  } as unknown as PublicKeyCredentialRequestOptions
}

function descriptors(list: unknown) {
  return (list as Descriptor[] | undefined)?.map((d) => ({ ...d, id: toBuffer(d.id) }))
}

function serialise(credential: Credential): unknown {
  const pkc = credential as PublicKeyCredential
  const extensions = () => pkc.getClientExtensionResults?.() ?? {}
  if (typeof pkc.toJSON === 'function') {
    try {
      // 1Password's toJSON leaves out clientExtensionResults, which the API requires.
      const json = pkc.toJSON() as unknown as Json
      return { ...json, clientExtensionResults: json.clientExtensionResults ?? extensions() }
    } catch (error) {
      if (!(error instanceof TypeError)) throw error
    }
  }
  const response = pkc.response as AuthenticatorAttestationResponse & AuthenticatorAssertionResponse
  const out: Json = {
    id: pkc.id,
    rawId: toBase64Url(pkc.rawId),
    type: pkc.type,
    authenticatorAttachment: pkc.authenticatorAttachment,
    clientExtensionResults: extensions(),
    response: { clientDataJSON: toBase64Url(response.clientDataJSON) },
  }
  const body = out.response as Json
  if (response.attestationObject) {
    body.attestationObject = toBase64Url(response.attestationObject)
    body.transports = response.getTransports?.() ?? []
  } else {
    body.authenticatorData = toBase64Url(response.authenticatorData)
    body.signature = toBase64Url(response.signature)
    body.userHandle = response.userHandle ? toBase64Url(response.userHandle) : null
  }
  return out
}

function toBuffer(value: string) {
  const padded = value.replace(/-/g, '+').replace(/_/g, '/').padEnd(Math.ceil(value.length / 4) * 4, '=')
  return Uint8Array.from(atob(padded), (c) => c.charCodeAt(0)).buffer
}

function toBase64Url(buffer: ArrayBuffer) {
  return btoa(String.fromCharCode(...new Uint8Array(buffer)))
    .replace(/\+/g, '-')
    .replace(/\//g, '_')
    .replace(/=+$/, '')
}
