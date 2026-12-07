import { defineStore } from 'pinia'
import { ref } from 'vue'
import { fetchPing } from './pingApi'

export const usePingStore = defineStore('ping', () => {
  const message = ref<string | null>(null)
  const error = ref<string | null>(null)

  async function load() {
    try {
      message.value = (await fetchPing()).message
      error.value = null
    } catch (e) {
      error.value = e instanceof Error ? e.message : 'Unknown error'
    }
  }

  return { message, error, load }
})
