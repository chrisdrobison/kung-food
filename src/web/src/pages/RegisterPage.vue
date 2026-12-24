<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { readTokenFromHash } from '@/features/cookbookSharing/sharingText'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import ContinueWithGoogle from '@/features/session/ContinueWithGoogle.vue'
import EntryPage from '@/features/session/EntryPage.vue'
import OfflineNotice from '@/features/session/OfflineNotice.vue'
import { entryLinkClass } from '@/features/session/entryLinkClass'
import { focusFirstError } from '@/features/session/focusFirstError'
import { isPasskeySupported, unsupportedMessage } from '@/features/session/passkeys'
import { getReturnTarget } from '@/features/session/sessionGuard'
import { googleProblems } from '@/features/session/googleSignIn'
import { isInviteOnly, loadSignUpInviteState } from '@/features/session/signUps'
import { useEntryConnection } from '@/features/session/useEntryConnection'
import { useProvidersStore } from '@/features/session/useProvidersStore'
import { type SignInFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'

const session = useSessionStore()
const household = useHouseholdStore()
const providers = useProvidersStore()
const route = useRoute()
const router = useRouter()
const form = ref<HTMLElement | null>(null)
const email = ref('')
const displayName = ref('')
const password = ref('')
const emailError = ref<string>()
const nameError = ref<string>()
const passwordError = ref<string>()
const failure = ref<string | null>(null)
useErrorToast(failure, 'Could not create your account')
const working = ref(false)
const { offline } = useEntryConnection(() => working.value)
void providers.load()
const heading = ref<HTMLElement | null>(null)
const supported = isPasskeySupported()
const withPassword = ref(!supported)
// A sign-up invite's link carries its token after the #; it moves into storage and out of the address.
const fromAddress = readTokenFromHash(route.hash)
if (fromAddress) {
  pendingSignUpInvite.keep(fromAddress)
  void router.replace({ path: route.path, query: route.query })
}
const invitation = ref(pendingInvitation.read())
const signUpInvite = ref(pendingSignUpInvite.read())
const sent = computed(() => invitation.value ?? signUpInvite.value ?? undefined)
const deadInvite = ref(false)
const inviteOnly = ref<boolean | null>(invitation.value ? false : null)
const invitationRefused = ref(false)
const carried = computed(() => (typeof route.query.redirect === 'string' ? { redirect: route.query.redirect } : {}))

const title = computed(() => {
  if (deadInvite.value) return googleProblems['invitation-not-usable'].title
  if (inviteOnly.value) return googleProblems['sign-ups-closed'].title
  return inviteOnly.value === false ? 'Create your account' : ''
})

// Only the newest of the questions about sign-up may write its answer.
let newestQuestion = 0

async function askWhetherSignUpIsOpen() {
  if (invitation.value || deadInvite.value) return
  const question = ++newestQuestion
  if (signUpInvite.value) {
    const state = await loadSignUpInviteState(signUpInvite.value)
    if (question !== newestQuestion) return
    if (state === 'dead') return dropSignUpInvite()
    inviteOnly.value = false
  } else {
    const closed = await isInviteOnly()
    if (question === newestQuestion) inviteOnly.value = closed
  }
}

onMounted(() => void askWhetherSignUpIsOpen())
watch(
  () => session.status,
  (status, before) => {
    if (status === 'signedOut' && before === 'unreachable') void askWhetherSignUpIsOpen()
  },
)

function dropSignUpInvite() {
  newestQuestion++
  pendingSignUpInvite.forget()
  signUpInvite.value = null
  deadInvite.value = true
  inviteOnly.value = null
}

/** Opens the app after registering: the invited household, the page the person was going to, or the welcome. */
async function arrive() {
  if (!invitation.value) {
    pendingSignUpInvite.forget()
    const target = getReturnTarget(route)
    return router.replace(target === '/' ? '/welcome' : target)
  }
  pendingInvitation.forget()
  try {
    const [joined] = await household.refresh()
    if (joined) await household.choose(joined.id)
  } catch {
    // The next page reads the households again.
  }
  return router.replace('/')
}

/** Whether the server refused the whole registration, not a field. */
async function isRegistrationTurnedAway(result: SignInFailure) {
  if (result.refusal === 'invitation-not-usable') {
    if (!invitation.value) dropSignUpInvite()
    else {
      pendingInvitation.forget()
      invitation.value = null
      invitationRefused.value = true
      await askWhetherSignUpIsOpen()
    }
  } else if (result.refusal === 'invitation-for-another-email') {
    const another = googleProblems['invitation-for-another-email']
    emailError.value = `${another.title} ${another.message}`
    await focusFirstError(form.value)
  } else if (result.refusal === 'sign-ups-closed') {
    newestQuestion++
    inviteOnly.value = true
  }
  if (result.refusal && (inviteOnly.value || deadInvite.value)) {
    await nextTick()
    heading.value?.focus()
  }
  return result.refusal !== undefined
}

async function submit() {
  failure.value = null
  emailError.value = email.value.trim() ? undefined : 'Enter your email address.'
  nameError.value = displayName.value.trim() ? undefined : 'Enter the name your household calls you.'
  passwordError.value = withPassword.value && !password.value ? 'Enter your password.' : undefined
  if (emailError.value || nameError.value || passwordError.value) return focusFirstError(form.value)

  working.value = true
  const result = withPassword.value
    ? await session.registerWithPassword(email.value.trim(), displayName.value.trim(), password.value, sent.value)
    : await session.register(email.value.trim(), displayName.value.trim(), sent.value)
  working.value = false
  if (!result) return arrive()
  if (await isRegistrationTurnedAway(result)) return
  if (result.field === 'email') emailError.value = result.message
  else if (result.field === 'displayName') nameError.value = result.message
  else if (result.field === 'password') passwordError.value = result.message
  else failure.value = result.message
  await focusFirstError(form.value)
}

function switchWay() {
  withPassword.value = !withPassword.value
  passwordError.value = undefined
}
</script>

<template>
  <EntryPage>
    <h1 v-if="title" ref="heading" tabindex="-1" class="text-title font-semibold outline-none">{{ title }}</h1>

    <template v-if="deadInvite">
      <p class="text-[1.0625rem]">{{ googleProblems['invitation-not-usable'].message }}</p>
      <p class="flex flex-wrap items-center gap-x-2">
        Have an account?
        <RouterLink :to="{ name: 'sign-in', query: carried }" :class="entryLinkClass">Sign in</RouterLink>
      </p>
    </template>

    <AppAlert v-if="invitationRefused && !deadInvite">{{ googleProblems['invitation-not-usable'].title }}</AppAlert>

    <template v-if="inviteOnly">
      <p class="text-[1.0625rem]">{{ googleProblems['sign-ups-closed'].message }}</p>
      <AppButton class="w-full" label="Sign in" :to="{ name: 'sign-in', query: carried }" />
    </template>

    <template v-else-if="inviteOnly === false">
      <OfflineNotice v-if="offline" message="Creating an account needs a connection." />

      <form ref="form" class="flex flex-col gap-4" novalidate @submit.prevent="submit">
        <AppField
          v-model="email"
          label="Email"
          type="email"
          name="email"
          autocomplete="email"
          :input-attrs="{ 'aria-required': 'true' }"
          :error="emailError"
        />
        <AppField
          v-model="displayName"
          label="Your name"
          name="name"
          autocomplete="name"
          :input-attrs="{ 'aria-required': 'true' }"
          :error="nameError"
        />
        <AppField
          v-if="withPassword"
          v-model="password"
          label="Password"
          type="password"
          name="password"
          autocomplete="new-password"
          hint="At least 12 characters."
          :input-attrs="{ 'aria-required': 'true' }"
          :error="passwordError"
        />
        <div class="mt-1 flex flex-col gap-1.5">
          <AppButton
            class="w-full"
            type="submit"
            :label="withPassword ? 'Create account' : 'Create it with a passkey'"
            :icon="withPassword ? undefined : 'lucide:key-round'"
            :loading="working"
            :disabled="offline"
          />
          <button v-if="supported" type="button" :class="[entryLinkClass, 'self-center']" @click="switchWay">
            {{ withPassword ? 'Use a passkey instead' : 'Use a password instead' }}
          </button>
          <p v-else class="text-center text-ink-muted">{{ unsupportedMessage }}</p>
        </div>
      </form>

      <template v-if="providers.google">
        <div class="flex items-center gap-3 text-[0.9375rem] text-ink-muted" aria-hidden="true">
          <span class="h-px flex-1 bg-line" />
          <span>or</span>
          <span class="h-px flex-1 bg-line" />
        </div>
        <ContinueWithGoogle :key="sent ?? ''" :off="offline" />
      </template>

      <p v-if="providers.settled" class="flex flex-wrap items-center gap-x-2">
        Have an account?
        <RouterLink :to="{ name: 'sign-in', query: carried }" :class="entryLinkClass">Sign in</RouterLink>
      </p>
    </template>
  </EntryPage>
</template>
