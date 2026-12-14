import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { getSignInMethods, unlinkExternalLogin, type SignInMethods } from '@/api'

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

  async function unlinkGoogle(subject: string) {
    try {
      await unlinkExternalLogin({ path: { provider: 'google', subject } })
    } finally {
      await load()
    }
  }

  return { methods, failed, googleLinked, load, unlinkGoogle }
})
