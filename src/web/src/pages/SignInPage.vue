<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import ContinueWithGoogle from '@/features/session/ContinueWithGoogle.vue'
import EntryPage from '@/features/session/EntryPage.vue'
import OfflineNotice from '@/features/session/OfflineNotice.vue'
import { entryLinkClass } from '@/features/session/entryLinkClass'
import { focusFirstError } from '@/features/session/focusFirstError'
import { findGoogleProblem } from '@/features/session/googleSignIn'
import { forgetGooglePress, readLastSignIn } from '@/features/session/lastSignIn'
import { findPasswordResetNotice } from '@/features/session/passwordResetNotice'
import { isPasskeySupported, unsupportedMessage } from '@/features/session/passkeys'
import { getReturnTarget } from '@/features/session/sessionGuard'
import { useEntryConnection } from '@/features/session/useEntryConnection'
import { useProvidersStore } from '@/features/session/useProvidersStore'
import { useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'

type View = 'all' | 'passkey' | 'google' | 'password'

const session = useSessionStore()
const providers = useProvidersStore()
const route = useRoute()
const router = useRouter()
const toast = useAppToast()

const heading = ref<HTMLElement | null>(null)
const form = ref<HTMLFormElement | null>(null)
const failure = ref<string | null>(null)
useErrorToast(failure, 'Could not sign you in')
const working = ref(false)
const email = ref('')
const password = ref('')
const emailError = ref<string>()
const passwordError = ref<string>()
const passwordWorking = ref(false)
const { offline } = useEntryConnection(() => working.value || passwordWorking.value)
void providers.load()
const supported = isPasskeySupported()
const kept = readLastSignIn()

const carried = computed(() => (typeof route.query.redirect === 'string' ? { redirect: route.query.redirect } : {}))
const changed = computed(() => findPasswordResetNotice(route))

const askedView = computed<View | null>(() => {
  if (route.query.way === 'password') return 'password'
  if (route.query.way === 'any' || findGoogleProblem(route)) return 'all'
  return changed.value ? 'password' : null
})

/** The one way to show because it was used last here, when it can still work. */
const keptView = computed<View | null>(() => {
  if (kept?.way === 'passkey') return supported ? 'passkey' : null
  if (kept?.way === 'google') return providers.answered && !providers.google ? null : 'google'
  return kept?.way ?? null
})

const view = computed<View>(() => askedView.value ?? keptView.value ?? 'all')
const title = computed(() => (!askedView.value && keptView.value && kept ? `Welcome back, ${kept.name}` : 'Sign in'))

watch(view, async (next) => {
  await nextTick()
  if (next !== 'password') return heading.value?.focus()
  form.value?.querySelector<HTMLInputElement>(`input[name="${email.value ? 'password' : 'email'}"]`)?.focus()
})

onMounted(() => {
  if (route.query.problem === 'invitation-not-usable') {
    pendingInvitation.forget()
    pendingSignUpInvite.forget()
  }
  const refused = findGoogleProblem(route)
  if (refused) {
    forgetGooglePress()
    toast.fail(refused.message, refused.title)
  }
})

async function submitPasskey() {
  working.value = true
  failure.value = null
  const result = await session.signIn()
  working.value = false
  if (!result) return router.replace(getReturnTarget(route))
  failure.value = result.message
}

async function submitPassword() {
  failure.value = null
  emailError.value = email.value.trim() ? undefined : 'Enter your email address.'
  passwordError.value = password.value ? undefined : 'Enter your password.'
  if (emailError.value || passwordError.value) return focusFirstError(form.value)

  passwordWorking.value = true
  const result = await session.signInWithPassword(email.value.trim(), password.value)
  passwordWorking.value = false
  if (!result) return router.replace(getReturnTarget(route))
  if (result.field !== 'password') failure.value = result.message
  else {
    passwordError.value = result.message
    await focusFirstError(form.value)
  }
}

function showPasswordForm() {
  return router.push({ query: { ...carried.value, way: 'password' } })
}
</script>

<template>
  <EntryPage>
    <h1 ref="heading" tabindex="-1" class="text-title font-semibold outline-none">{{ title }}</h1>

    <AppAlert v-if="changed && view === 'password'" tone="good">
      <strong>{{ changed.title }}.</strong> {{ changed.message }}
    </AppAlert>
    <OfflineNotice v-if="offline" message="Signing in needs a connection." />

    <template v-if="view === 'password'">
      <form ref="form" class="flex flex-col gap-4" novalidate @submit.prevent="submitPassword">
        <AppField v-model="email" label="Email" type="email" name="email" autocomplete="email" :error="emailError" />
        <AppField
          v-model="password"
          label="Password"
          type="password"
          name="password"
          autocomplete="current-password"
          :error="passwordError"
        />
        <AppButton class="w-full" type="submit" label="Sign in" :loading="passwordWorking" :disabled="offline" />
      </form>
      <div class="flex flex-wrap justify-between gap-x-5">
        <RouterLink v-if="providers.passwordReset" :to="{ name: 'forgot-password' }" :class="entryLinkClass">
          Forgot password?
        </RouterLink>
        <RouterLink :to="{ name: 'sign-in', query: { ...carried, way: 'any' } }" :class="[entryLinkClass, 'ml-auto']">
          Sign in another way
        </RouterLink>
      </div>
    </template>

    <template v-else>
      <div class="flex flex-col gap-3">
        <div v-if="supported && (view === 'all' || view === 'passkey')" class="flex flex-col gap-2">
          <AppButton
            class="w-full"
            label="Sign in with a passkey"
            icon="lucide:key-round"
            :loading="working"
            :disabled="offline"
            @click="submitPasskey"
          />
          <p class="text-center text-[0.9375rem] text-ink-muted">Your face, fingerprint or screen lock.</p>
        </div>
        <ContinueWithGoogle v-if="view === 'google'" filled :off="offline" />
        <template v-if="view === 'all' && providers.settled">
          <ContinueWithGoogle v-if="providers.google" :filled="!supported" :off="offline" />
          <AppButton
            class="w-full"
            :variant="!supported && !providers.google ? 'primary' : 'secondary'"
            label="Use a password"
            icon="lucide:lock"
            :disabled="offline"
            @click="showPasswordForm"
          />
        </template>
        <p v-if="view === 'all' && !supported" class="text-center text-ink-muted">{{ unsupportedMessage }}</p>
      </div>

      <template v-if="view === 'all'">
        <p v-if="providers.settled" class="flex flex-wrap items-center gap-x-2">
          New here?
          <RouterLink :to="{ name: 'register', query: carried }" :class="entryLinkClass">Create an account</RouterLink>
        </p>
      </template>
      <RouterLink v-else :to="{ name: 'sign-in', query: { ...carried, way: 'any' } }" :class="[entryLinkClass, 'self-start']">
        Sign in another way
      </RouterLink>
    </template>
  </EntryPage>
</template>
