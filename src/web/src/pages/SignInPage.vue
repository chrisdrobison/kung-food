<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import ContinueWithGoogle from '@/features/session/ContinueWithGoogle.vue'
import { focusFirstError } from '@/features/session/focusFirstError'
import { googleProblemIn } from '@/features/session/googleSignIn'
import { passwordResetNoticeIn } from '@/features/session/passwordResetNotice'
import { passkeysSupported, unsupportedMessage } from '@/features/session/passkeys'
import { returnTarget } from '@/features/session/sessionGuard'
import { useProvidersStore } from '@/features/session/useProvidersStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'

const session = useSessionStore()
const providers = useProvidersStore()
const route = useRoute()
const router = useRouter()
const form = ref<HTMLElement | null>(null)
const failure = ref<string | null>(null)
const working = ref(false)
const passwordForm = ref<HTMLElement | null>(null)
const email = ref('')
const password = ref('')
const passwordFailure = ref<string | null>(null)
const passwordWorking = ref(false)
const supported = passkeysSupported()
const carried = computed(() => (typeof route.query.redirect === 'string' ? { redirect: route.query.redirect } : {}))
const notice = ref<HTMLElement | null>(null)
const refused = computed(() => googleProblemIn(route))
const changed = computed(() => passwordResetNoticeIn(route))

onMounted(() => {
  if (route.query.problem === 'invitation-not-usable') {
    pendingInvitation.forget()
    pendingSignUpInvite.forget()
  }
  void providers.load()
  if (refused.value) void focusFirstError(notice.value)
})

async function submit() {
  working.value = true
  failure.value = null
  const result = await session.signIn()
  working.value = false
  if (!result) return router.replace(returnTarget(route))
  failure.value = result.message
  await focusFirstError(form.value)
}

async function submitPassword() {
  passwordWorking.value = true
  passwordFailure.value = null
  const result = await session.signInWithPassword(email.value.trim(), password.value)
  passwordWorking.value = false
  if (!result) return router.replace(returnTarget(route))
  passwordFailure.value = result.message
  await focusFirstError(passwordForm.value)
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-6 p-4 sm:p-6">
    <div>
      <p class="font-heading text-xl font-semibold">Kung Food</p>
      <h1 class="mt-4 text-2xl font-semibold">Sign in</h1>
    </div>

    <div v-if="refused" ref="notice">
      <AppAlert :title="refused.title">{{ refused.message }}</AppAlert>
    </div>

    <AppAlert v-if="changed" tone="good" :title="changed.title">{{ changed.message }}</AppAlert>

    <form ref="form" class="space-y-4" novalidate @submit.prevent="submit">
      <AppAlert v-if="!supported" tone="caution">{{ unsupportedMessage }}</AppAlert>
      <AppAlert v-else-if="session.status === 'unreachable'" tone="caution" title="You are offline">
        Signing in needs a connection.
      </AppAlert>
      <AppAlert v-if="failure" title="Could not sign you in">{{ failure }}</AppAlert>
      <AppButton
        class="w-full"
        type="submit"
        label="Sign in with a passkey"
        icon="lucide:key-round"
        :loading="working"
        :disabled="!supported"
      />
    </form>

    <form ref="passwordForm" class="space-y-4" novalidate @submit.prevent="submitPassword">
      <AppAlert v-if="passwordFailure" title="Could not sign you in">{{ passwordFailure }}</AppAlert>
      <AppField v-model="email" label="Email" type="email" name="email" autocomplete="email" />
      <AppField v-model="password" label="Password" type="password" name="password" autocomplete="current-password" />
      <AppButton
        class="w-full"
        type="submit"
        variant="secondary"
        label="Sign in with a password"
        :loading="passwordWorking"
      />
      <RouterLink
        v-if="providers.passwordReset"
        :to="{ name: 'forgot-password' }"
        class="inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline"
      >
        Forgot password?
      </RouterLink>
    </form>

    <ContinueWithGoogle />

    <p class="text-ink-muted">
      New here?
      <RouterLink :to="{ name: 'register', query: carried }" class="inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline">
        Create an account
      </RouterLink>
    </p>
  </div>
</template>
