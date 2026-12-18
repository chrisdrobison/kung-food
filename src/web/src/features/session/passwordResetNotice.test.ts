import { describe, expect, it } from 'vitest'
import { passwordResetNoticeIn } from './passwordResetNotice'

const at = (query: Record<string, string | string[]>) => ({ query })

describe('passwordResetNoticeIn', () => {
  it('reads password-changed as its notice', () => {
    expect(passwordResetNoticeIn(at({ notice: 'password-changed' }))).toEqual({
      title: 'Password changed',
      message: 'Sign in with your new password.',
    })
  })

  it.each(['', 'something-else', '__proto__', 'constructor', '<script>alert(1)</script>'])(
    'ignores the unknown slug %j',
    (notice) => {
      expect(passwordResetNoticeIn(at({ notice }))).toBeNull()
    },
  )

  it('ignores a missing or repeated notice', () => {
    expect(passwordResetNoticeIn(at({}))).toBeNull()
    expect(passwordResetNoticeIn(at({ notice: ['password-changed', 'password-changed'] }))).toBeNull()
  })
})
