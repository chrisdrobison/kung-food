import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import {
  getSignInMethods,
  removePassword as removePasswordApi,
  setPassword as setPasswordApi,
  unlinkExternalLogin,
  type SignInMethods,
} from '@/api'

export const useSignInMethodsStore = defineStore('signInMethods', () => {
  const methods = ref<SignInMethods | null>(null)
  const failed = ref(false)

  const googleLinked = computed(
    () => methods.value?.externalLogins.some((login) => login.provider === 'google') ?? false,
  )

  const hasPassword = computed(() => methods.value?.password ?? false)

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

  async function setPassword(currentPassword: string | null, newPassword: string) {
    try {
      await setPasswordApi({ body: { currentPassword, newPassword } })
    } finally {
      await load()
    }
  }

  async function removePassword() {
    try {
      await removePasswordApi()
    } finally {
      await load()
    }
  }

  return { methods, failed, googleLinked, hasPassword, load, unlinkGoogle, setPassword, removePassword }
})
