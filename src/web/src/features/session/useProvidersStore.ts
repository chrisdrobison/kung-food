import { defineStore } from 'pinia'
import { ref } from 'vue'
import { getExternalProviders } from '@/api'

const timeout = 5000

// Google is offered only once the server has said so; until then, and when it cannot be asked, it is not.
export const useProvidersStore = defineStore('providers', () => {
  const google = ref(false)
  let loading: Promise<void> | null = null

  function load() {
    loading ??= ask()
    return loading
  }

  async function ask() {
    const controller = new AbortController()
    const giveUp = setTimeout(() => controller.abort(), timeout)
    try {
      google.value = (await getExternalProviders({ signal: controller.signal })).data.google
    } catch {
      google.value = false
    } finally {
      clearTimeout(giveUp)
      loading = null
    }
  }

  return { google, load }
})
