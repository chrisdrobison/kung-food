import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { getSignInMethods, type SignInMethods } from '@/api'

export const useSignInMethodsStore = defineStore('signInMethods', () => {
  const methods = ref<SignInMethods | null>(null)
  const failed = ref(false)

  const googleLinked = computed(
    () => methods.value?.externalLogins.some((login) => login.provider === 'google') ?? false,
  )

  async function load() {
    failed.value = false
    try {
      methods.value = (await getSignInMethods()).data
    } catch {
      methods.value = null
      failed.value = true
    }
  }

  return { methods, failed, googleLinked, load }
})
