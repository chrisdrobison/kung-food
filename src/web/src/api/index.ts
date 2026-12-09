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
  readonly edits: number | undefined

  constructor(status: number, body: ProblemDetails | undefined) {
    super(body?.detail ?? body?.title ?? `Request failed with status ${status}`)
    this.name = 'ApiProblem'
    this.status = status
    this.type = body?.type ?? undefined
    this.title = body?.title ?? undefined
    this.detail = body?.detail ?? undefined
    const field = (body as { field?: unknown } | undefined)?.field
    this.field = typeof field === 'string' ? field : undefined
    const edits = (body as { edits?: unknown } | undefined)?.edits
    this.edits = typeof edits === 'number' ? edits : undefined
  }
}

api.setConfig({ headers: { 'X-KF-Request': '1' } })

const unauthorizedListeners = new Set<() => void>()

export function onUnauthorized(listener: () => void) {
  unauthorizedListeners.add(listener)
  return () => unauthorizedListeners.delete(listener)
}

api.interceptors.error.use((error, response) => {
  if (!response) return error
  if (response.status === 401) unauthorizedListeners.forEach((listener) => listener())
  return new ApiProblem(response.status, typeof error === 'object' ? (error as ProblemDetails) : undefined)
})
