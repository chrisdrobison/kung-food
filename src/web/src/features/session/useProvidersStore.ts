import { defineStore } from 'pinia'
import { ref } from 'vue'
import { getExternalProviders } from '@/api'

const timeout = 5000

/** Which of Google sign-in and password reset the server offers; neither until it has answered once. */
export const useProvidersStore = defineStore('providers', () => {
  const google = ref(false)
  const passwordReset = ref(false)
  const settled = ref(false)
  const answered = ref(false)
  const reconnecting = ref(false)
  let loading: Promise<void> | null = null
  let latest: AbortController | null = null

  function load() {
    if (answered.value) return Promise.resolve()
    if (!loading) {
      settled.value = false
      loading = ask()
    }
    return loading
  }

  /** Drops the question in flight, so that a hanging one cannot stand for the new answer. */
  function reload() {
    latest?.abort()
    reconnecting.value = true
    loading = ask()
    return loading
  }

  async function ask() {
    const controller = new AbortController()
    latest = controller
    const giveUp = setTimeout(() => controller.abort(), timeout)
    try {
      const { data } = await getExternalProviders({ signal: controller.signal })
      if (controller !== latest) return
      google.value = data.google
      passwordReset.value = data.passwordReset
      answered.value = true
    } catch {
      // What was known before stands.
    } finally {
      clearTimeout(giveUp)
      if (controller === latest) {
        settled.value = true
        reconnecting.value = false
        loading = null
      }
    }
  }

  return { google, passwordReset, settled, answered, reconnecting, load, reload }
})
