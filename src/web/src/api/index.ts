import { client } from './generated/client.gen'
import type { ProblemDetails } from './generated/types.gen'

export * from './generated/sdk.gen'
export type * from './generated/types.gen'

export const api = client

export class ApiProblem extends Error {
  readonly status: number
  readonly type: string | undefined
  readonly title: string | undefined
  readonly detail: string | undefined
  readonly field: string | undefined
  /** The whole problem document, for the members a problem type adds. */
  readonly body: Record<string, unknown>

  constructor(status: number, body: ProblemDetails | undefined) {
    super(body?.detail ?? body?.title ?? `Request failed with status ${status}`)
    this.name = 'ApiProblem'
    this.status = status
    this.type = body?.type ?? undefined
    this.title = body?.title ?? undefined
    this.detail = body?.detail ?? undefined
    const field = (body as { field?: unknown } | undefined)?.field
    this.field = typeof field === 'string' ? field : undefined
    this.body = (body ?? {}) as Record<string, unknown>
  }
}

api.setConfig({ headers: { 'X-KF-Request': '1' } })

const unauthorizedListeners = new Set<() => void>()

/** Calls `listener` when the API answers that nobody is signed in; a refused password or passkey is not that. Returns how to stop. */
export function onUnauthorized(listener: () => void) {
  unauthorizedListeners.add(listener)
  return () => unauthorizedListeners.delete(listener)
}

const suspendedListeners = new Set<() => void>()

/** Calls `listener` when the API answers that the household the app is working in is suspended. Returns how to stop. */
export function onHouseholdSuspended(listener: () => void) {
  suspendedListeners.add(listener)
  return () => suspendedListeners.delete(listener)
}

const signInFailedType = 'urn:kungfood:problem:sign-in-failed'
const householdSuspendedType = 'urn:kungfood:problem:household-suspended'

api.interceptors.error.use((error, response, request) => {
  if (!response) return error
  const problem = new ApiProblem(response.status, typeof error === 'object' ? (error as ProblemDetails) : undefined)
  const sessionEnded = response.status === 401 && problem.type !== signInFailedType
  if (sessionEnded && !request?.signal.aborted) unauthorizedListeners.forEach((listener) => listener())
  if (response.status === 403 && problem.type === householdSuspendedType) suspendedListeners.forEach((listener) => listener())
  return problem
})
