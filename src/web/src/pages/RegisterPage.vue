<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { RouterLink, useRoute, useRouter } from 'vue-router'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { readTokenFromHash } from '@/features/cookbookSharing/sharingText'
import { pendingInvitation, pendingSignUpInvite } from '@/features/invitations/pendingInvitation'
import ContinueWithGoogle from '@/features/session/ContinueWithGoogle.vue'
import { focusFirstError } from '@/features/session/focusFirstError'
import { isPasskeySupported, unsupportedMessage } from '@/features/session/passkeys'
import { getReturnTarget } from '@/features/session/sessionGuard'
import { googleProblems } from '@/features/session/googleSignIn'
import { isInviteOnly, loadSignUpInviteState } from '@/features/session/signUps'
import { type SignInFailure, useSessionStore } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'

const session = useSessionStore()
const household = useHouseholdStore()
const route = useRoute()
const router = useRouter()
const form = ref<HTMLElement | null>(null)
const email = ref('')
const displayName = ref('')
const emailError = ref<string>()
const nameError = ref<string>()
const failure = ref<string | null>(null)
useErrorToast(failure, 'Could not create your account')
const working = ref(false)
const passwordForm = ref<HTMLElement | null>(null)
const password = ref('')
const passwordError = ref<string>()
const passwordFailure = ref<string | null>(null)
useErrorToast(passwordFailure, 'Could not create your account')
const passwordWorking = ref(false)
const supported = isPasskeySupported()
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

onMounted(async () => {
  if (!invitation.value && signUpInvite.value) {
    const state = await loadSignUpInviteState(signUpInvite.value)
    if (state === 'dead') return dropSignUpInvite()
    inviteOnly.value = false
  } else if (inviteOnly.value === null) inviteOnly.value = await isInviteOnly()
})

function dropSignUpInvite() {
  pendingSignUpInvite.forget()
  signUpInvite.value = null
  deadInvite.value = true
  inviteOnly.value = null
}

/** Opens the app after registering, in the invited household when there was an invitation. */
async function arrive() {
  if (!invitation.value) {
    pendingSignUpInvite.forget()
    return router.replace(getReturnTarget(route))
  }
  pendingInvitation.forget()
  try {
    const [joined] = await household.refresh()
    if (joined) await household.choose(joined.id)
  } catch {
    // The recipes page reads the households again.
  }
  return router.replace('/recipes')
}

/** Whether the server refused the whole registration, not a field. */
async function isRegistrationTurnedAway(result: SignInFailure) {
  if (result.refusal === 'invitation-not-usable') {
    if (!invitation.value) dropSignUpInvite()
    else {
      pendingInvitation.forget()
      invitation.value = null
      invitationRefused.value = true
      inviteOnly.value = await isInviteOnly()
    }
  } else if (result.refusal === 'invitation-for-another-email') {
    const another = googleProblems['invitation-for-another-email']
    emailError.value = `${another.title} ${another.message}`
    await focusFirstError(form.value)
  } else if (result.refusal === 'sign-ups-closed') inviteOnly.value = true
  return result.refusal !== undefined
}

async function submit() {
  failure.value = null
  emailError.value = email.value.trim() ? undefined : 'Enter your email address.'
  nameError.value = displayName.value.trim() ? undefined : 'Enter the name your household calls you.'
  if (emailError.value || nameError.value) return focusFirstError(form.value)

  working.value = true
  const result = await session.register(email.value.trim(), displayName.value.trim(), sent.value)
  working.value = false
  if (!result) return arrive()
  if (await isRegistrationTurnedAway(result)) return
  if (result.field === 'email') emailError.value = result.message
  else if (result.field === 'displayName') nameError.value = result.message
  else failure.value = result.message
  await focusFirstError(form.value)
}

async function submitPassword() {
  passwordFailure.value = null
  passwordError.value = undefined
  emailError.value = email.value.trim() ? undefined : 'Enter your email address.'
  nameError.value = displayName.value.trim() ? undefined : 'Enter the name your household calls you.'
  if (emailError.value || nameError.value) return focusFirstError(form.value)

  passwordWorking.value = true
  const result = await session.registerWithPassword(
    email.value.trim(),
    displayName.value.trim(),
    password.value,
    sent.value,
  )
  passwordWorking.value = false
  if (!result) return arrive()
  if (await isRegistrationTurnedAway(result)) return
  if (result.field === 'email') emailError.value = result.message
  else if (result.field === 'displayName') nameError.value = result.message
  else if (result.field === 'password') passwordError.value = result.message
  else passwordFailure.value = result.message
  await focusFirstError(result.field === 'password' || !result.field ? passwordForm.value : form.value)
}
</script>

<template>
  <div class="mx-auto flex min-h-dvh max-w-sm flex-col justify-center gap-6 p-4 sm:p-6">
    <div>
      <p class="font-heading text-xl font-bold">Kung Food</p>
      <h1 v-if="inviteOnly" class="mt-4 text-title font-semibold">This server is invite only.</h1>
      <h1 v-else-if="inviteOnly === false" class="mt-4 text-title font-semibold">Create your account</h1>
    </div>

    <template v-if="deadInvite">
      <h1 class="text-title font-semibold">{{ googleProblems['invitation-not-usable'].title }}</h1>
      <p>{{ googleProblems['invitation-not-usable'].message }}</p>
    </template>

    <AppAlert v-if="invitationRefused">This invitation can't be used.</AppAlert>

    <template v-if="inviteOnly">
      <p>Ask someone on this server for an invitation.</p>
      <AppButton label="Sign in" :to="{ name: 'sign-in', query: carried }" />
    </template>

    <template v-else-if="inviteOnly === false">

      <form ref="form" class="space-y-4" novalidate @submit.prevent="submit">
        <AppAlert v-if="!supported" tone="caution">{{ unsupportedMessage }}</AppAlert>
        <AppAlert v-else-if="session.status === 'unreachable'" tone="caution" title="You are offline">
          Creating an account needs a connection.
        </AppAlert>
        <AppField
          v-model="email"
          label="Email"
          type="email"
          name="email"
          autocomplete="email"
          required
          :error="emailError"
        />
        <AppField
          v-model="displayName"
          label="Your name"
          name="name"
          autocomplete="name"
          required
          :error="nameError"
        />
        <AppButton
          class="w-full"
          type="submit"
          label="Create account with a passkey"
          icon="lucide:key-round"
          :loading="working"
          :disabled="!supported"
        />
      </form>

      <form ref="passwordForm" class="space-y-4" novalidate @submit.prevent="submitPassword">
        <AppField
          v-model="password"
          label="Password"
          type="password"
          name="password"
          autocomplete="new-password"
          hint="At least 12 characters."
          :error="passwordError"
        />
        <AppButton
          class="w-full"
          type="submit"
          variant="secondary"
          label="Create account with a password"
          :loading="passwordWorking"
        />
      </form>

      <ContinueWithGoogle />

      <p class="text-ink-muted">
        Already have an account?
        <RouterLink :to="{ name: 'sign-in', query: carried }" class="inline-flex min-h-(--kf-hit) items-center font-medium text-primary underline">
          Sign in
        </RouterLink>
      </p>
    </template>
  </div>
</template>
