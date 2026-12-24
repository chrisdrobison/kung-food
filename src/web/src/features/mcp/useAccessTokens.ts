import { reactive, ref, shallowRef } from 'vue'
import { ApiProblem, type AccessTokenDetail, type CreatedAccessToken } from '@/api'
import { useReading } from '@/features/account/useReading'
import { toFailure } from '@/features/recipe/recipeSource'
import { useErrorToast } from '@/ui/useErrorToast'
import { loadTokens, makeToken, revokeToken } from './connectClaudeSource'

/** The household's access tokens and the one just made, kept by the page so a closed panel loses neither. */
export function useAccessTokens() {
  const list = useReading(loadTokens)
  const revealed = shallowRef<CreatedAccessToken | null>(null)
  const working = ref(false)
  const makeProblem = ref<string | null>(null)
  const problem = ref<string | null>(null)
  const announcement = ref('')
  useErrorToast(makeProblem, 'Could not make the token')
  useErrorToast(problem, 'Could not change your tokens')
  let epoch = 0

  const isOutOfDate = (error: unknown) => error instanceof ApiProblem && (error.status === 409 || error.status === 404)

  function clearProblems() {
    makeProblem.value = null
    problem.value = null
    announcement.value = ''
  }

  const announce = (words: string) => (announcement.value = words)

  /** Makes a token and keeps it to be shown; answers whether it was made for the household still open. */
  async function make(name: string, permissions: string[], lifetime: string) {
    if (working.value) return false
    working.value = true
    makeProblem.value = null
    const mine = epoch
    try {
      const made = await makeToken(name, permissions, lifetime)
      if (mine !== epoch) return false
      revealed.value = made
      await list.load()
      announcement.value = 'The token is made. It is shown on the page until you leave it.'
      return true
    } catch (error) {
      if (mine !== epoch) return false
      makeProblem.value = toFailure(error).message
      if (isOutOfDate(error)) await list.load()
      return false
    } finally {
      working.value = false
    }
  }

  async function revoke(token: AccessTokenDetail) {
    if (working.value) return false
    working.value = true
    problem.value = null
    try {
      await revokeToken(token.id)
      if (revealed.value?.id === token.id) revealed.value = null
      await list.load()
      announcement.value = `The token ${token.name} is revoked. It no longer works.`
      return true
    } catch (error) {
      problem.value = toFailure(error).message
      if (isOutOfDate(error)) await list.load()
      return false
    } finally {
      working.value = false
    }
  }

  function reset() {
    epoch++
    revealed.value = null
    clearProblems()
    list.reset()
  }

  return reactive({ list, revealed, working, announcement, announce, clearProblems, make, revoke, reset })
}

export type AccessTokens = ReturnType<typeof useAccessTokens>
