import { beforeEach, describe, expect, it, vi } from 'vitest'
import { api } from '@/api'
import { makeProblemResponse } from '@/test/authFakes'
import { requestPasswordReset, setNewPassword } from './passwordReset'

const fetchStub = vi.fn<typeof fetch>()

beforeEach(() => {
  fetchStub.mockReset()
  api.setConfig({ fetch: fetchStub, baseUrl: 'http://localhost' })
})

describe('requestPasswordReset', () => {
  it('sends the email and answers nothing when it was accepted', async () => {
    fetchStub.mockResolvedValue(new Response(null, { status: 202 }))
    expect(await requestPasswordReset('ana@example.com')).toBeNull()
    const request = fetchStub.mock.calls[0]![0] as Request
    expect(new URL(request.url).pathname).toBe('/api/auth/password/reset/request')
    expect(await request.json()).toEqual({ email: 'ana@example.com' })
  })

  it('says the server sends no email in the problem detail', async () => {
    fetchStub.mockResolvedValue(makeProblemResponse(404, 'email-not-configured', 'This server sends no email.'))
    expect(await requestPasswordReset('ana@example.com')).toEqual({ message: 'This server sends no email.' })
  })

  it('marks a network failure as offline', async () => {
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    expect(await requestPasswordReset('ana@example.com')).toMatchObject({ offline: true })
  })
})

describe('setNewPassword', () => {
  it('sends the token and the new password and answers nothing when it was saved', async () => {
    fetchStub.mockResolvedValue(new Response(null, { status: 204 }))
    expect(await setNewPassword('tok', 'a long enough password')).toBeNull()
    const request = fetchStub.mock.calls[0]![0] as Request
    expect(new URL(request.url).pathname).toBe('/api/auth/password/reset')
    expect(await request.json()).toEqual({ token: 'tok', newPassword: 'a long enough password' })
  })

  it('puts a refused password on the password field', async () => {
    fetchStub.mockResolvedValue(makeProblemResponse(400, 'password-invalid', 'Use at least 12 characters.'))
    expect(await setNewPassword('tok', 'short')).toEqual({ field: 'password', message: 'Use at least 12 characters.' })
  })

  it('marks a link that cannot be used', async () => {
    fetchStub.mockResolvedValue(makeProblemResponse(404, 'password-reset-not-usable', 'Gone.'))
    expect(await setNewPassword('tok', 'a long enough password')).toMatchObject({ unusable: true })
  })

  it('says it could not reach the server on a network failure', async () => {
    fetchStub.mockRejectedValue(new TypeError('Failed to fetch'))
    expect(await setNewPassword('tok', 'a long enough password')).toEqual({
      message: 'Could not reach Kung Food. Check your connection and try again.',
      offline: true,
    })
  })
})
