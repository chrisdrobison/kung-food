import { beforeEach, describe, expect, it, vi } from 'vitest'
import { ApiProblem, api, beginSignIn, getExternalProviders, onUnauthorized } from './index'

const fetchStub = vi.fn<typeof fetch>()

beforeEach(() => {
  fetchStub.mockReset()
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
})

function respond(status: number, body: unknown, contentType = 'application/json') {
  fetchStub.mockImplementation(
    async () =>
      new Response(typeof body === 'string' ? body : JSON.stringify(body), {
        status,
        headers: { 'Content-Type': contentType },
      }),
  )
}

describe('api client', () => {
  it('sends the request header on a write', async () => {
    respond(200, {})
    await beginSignIn()
    const request = fetchStub.mock.calls[0]![0] as Request
    expect(request.method).toBe('POST')
    expect(request.headers.get('X-KF-Request')).toBe('1')
  })

  it('returns the typed body of a successful call', async () => {
    respond(200, { google: true })
    const { data } = await getExternalProviders()
    expect(data.google).toBe(true)
  })

  it('throws a typed problem when the API refuses', async () => {
    respond(
      401,
      { type: 'urn:kungfood:problem:sign-in-failed', title: 'Sign-in failed', status: 401, detail: 'Try again.' },
      'application/problem+json',
    )
    const error = await beginSignIn().catch((e: unknown) => e)
    expect(error).toBeInstanceOf(ApiProblem)
    const problem = error as ApiProblem
    expect(problem.status).toBe(401)
    expect(problem.type).toBe('urn:kungfood:problem:sign-in-failed')
    expect(problem.detail).toBe('Try again.')
  })

  it('keeps the field a problem names', async () => {
    respond(400, { type: 'urn:kungfood:problem:recipe-invalid', status: 400, detail: 'Bad.', field: 'title' }, 'application/problem+json')
    const error = (await beginSignIn().catch((e: unknown) => e)) as ApiProblem
    expect(error.field).toBe('title')
  })

  it('tells listeners when the API answers 401, until they unsubscribe', async () => {
    const heard = vi.fn()
    const stop = onUnauthorized(heard)
    respond(401, { title: 'Unauthorized', status: 401 }, 'application/problem+json')
    await getExternalProviders().catch(() => {})
    expect(heard).toHaveBeenCalledOnce()
    stop()
    await getExternalProviders().catch(() => {})
    expect(heard).toHaveBeenCalledOnce()
  })

  it('throws a problem for a refusal that is not problem details', async () => {
    respond(502, 'Bad gateway', 'text/plain')
    const problem = (await getExternalProviders().catch((e: unknown) => e)) as ApiProblem
    expect(problem).toBeInstanceOf(ApiProblem)
    expect(problem.status).toBe(502)
    expect(problem.type).toBeUndefined()
  })
})
