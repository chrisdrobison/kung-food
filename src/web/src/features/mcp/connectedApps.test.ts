import { describe, expect, it } from 'vitest'
import { describeConnectedApps, nameApp } from './connectedApps'

describe('the apps connected to the account', () => {
  it('names an app by the address it proved', () => {
    expect([nameApp('claude.ai'), nameApp('chatgpt.com'), nameApp('claude.ai.example.com'), nameApp('toString')]).toEqual([
      'Claude',
      'ChatGPT',
      'claude.ai.example.com',
      'toString',
    ])
  })

  it.each([
    [[], 0, 'None'],
    [['claude.ai'], 0, 'Claude'],
    [['claude.ai', 'claude.ai'], 2, 'Claude and 2 tokens'],
    [['claude.ai', 'chatgpt.com'], 2, 'Claude, ChatGPT and 2 tokens'],
    [[], 1, '1 token'],
    [[], 2, '2 tokens'],
  ])('says %j and %i tokens as %s', (hosts, tokens, words) => {
    expect(describeConnectedApps(hosts, tokens)).toBe(words)
  })
})
