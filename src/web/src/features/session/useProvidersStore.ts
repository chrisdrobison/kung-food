import { defineStore } from 'pinia'
import { ref } from 'vue'
import { getExternalProviders } from '@/api'

const timeout = 5000

/** Which of Google sign-in and password reset the server offers; neither until it answers. */
export const useProvidersStore = defineStore('providers', () => {
  const google = ref(false)
  const passwordReset = ref(false)
  let loading: Promise<void> | null = null

  function load() {
    loading ??= ask()
    return loading
  }

  async function ask() {
    const controller = new AbortController()
    const giveUp = setTimeout(() => controller.abort(), timeout)
    try {
      const { data } = await getExternalProviders({ signal: controller.signal })
      google.value = data.google
      passwordReset.value = data.passwordReset
    } catch {
      google.value = false
      passwordReset.value = false
    } finally {
      clearTimeout(giveUp)
      loading = null
    }
  }

  return { google, passwordReset, load }
})
