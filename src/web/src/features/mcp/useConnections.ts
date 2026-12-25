import { reactive, ref } from 'vue'
import { ApiProblem, type OAuthConnectionDetail } from '@/api'
import { useReading } from '@/features/account/useReading'
import { toFailure } from '@/features/recipe/recipeSource'
import { useErrorToast } from '@/ui/useErrorToast'
import { nameApp } from './connectedApps'
import { endConnection, loadConnections } from './oauthConnectionsSource'

/** The apps connected to the account. */
export function useConnections() {
  const list = useReading(loadConnections)
  const working = ref(false)
  const problem = ref<string | null>(null)
  const announcement = ref('')
  useErrorToast(problem, 'Could not end the connection')

  async function end(connection: OAuthConnectionDetail) {
    if (working.value) return
    working.value = true
    problem.value = null
    try {
      await endConnection(connection.id)
      await list.load()
      announcement.value = `The connection with ${nameApp(connection.clientHost)} is ended. It no longer works.`
    } catch (error) {
      problem.value = toFailure(error).message
      if (error instanceof ApiProblem && error.status === 404) await list.load()
    } finally {
      working.value = false
    }
  }

  return reactive({ list, working, announcement, end })
}

export type Connections = ReturnType<typeof useConnections>
