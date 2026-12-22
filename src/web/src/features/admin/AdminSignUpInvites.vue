<script setup lang="ts">
import { computed, nextTick, onMounted, ref } from 'vue'
import { toFailure } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { loadSignUpInvites, makeInvite, revokeInvite, buildSignUpInviteLink, type SignUpInvites } from './adminSignUpInvitesSource'
import {
  copyLabel,
  emailLabel,
  emptyText,
  formatInvitee,
  heading,
  infoLabel,
  infoText,
  linkLabel,
  loadFailedText,
  makeLabel,
  notSentText,
  onceText,
  formatRevokeAriaLabel,
  revokeLabel,
  sendEmailLabel,
  formatSentNotice,
  formatInviteExpiry,
  submitLabel,
} from './adminSignUpInvitesText'

const toast = useAppToast()
const root = ref<HTMLElement | null>(null)
const loaded = ref<SignUpInvites | null>(null)
const loadFailed = ref(false)
const failure = ref<string | null>(null)
useErrorToast(failure)
const making = ref(false)
const working = ref(false)
const email = ref('')
const sendEmail = ref(false)
const link = ref<string | null>(null)
const notSent = ref(false)

const typed = computed(() => email.value.trim() !== '')
const mayEmail = computed(() => loaded.value?.canEmail === true && typed.value)

onMounted(load)

async function load() {
  try {
    loaded.value = await loadSignUpInvites()
  } catch {
    loadFailed.value = true
  }
}

function open() {
  making.value = true
  link.value = null
  notSent.value = false
}

async function make() {
  if (working.value) return
  working.value = true
  failure.value = null
  link.value = null
  notSent.value = false
  const asked = sendEmail.value && mayEmail.value
  const to = email.value.trim()
  try {
    const made = await makeInvite(to, asked)
    link.value = buildSignUpInviteLink(made.token, window.location.origin)
    if (made.emailed) toast.say(formatSentNotice(to))
    else notSent.value = asked
    email.value = ''
    sendEmail.value = false
    making.value = false
    await load()
    await nextTick()
    root.value?.querySelector<HTMLElement>('[data-sign-up-invite-link]')?.focus()
  } catch (error) {
    failure.value = toFailure(error).message
  } finally {
    working.value = false
  }
}

async function copy() {
  const field = root.value?.querySelector<HTMLInputElement>('[data-sign-up-invite-link]') ?? null
  try {
    await navigator.clipboard.writeText(link.value ?? '')
  } catch {
    field?.select()
  }
}

async function revoke(id: string) {
  if (working.value) return
  working.value = true
  failure.value = null
  try {
    await revokeInvite(id)
    if (loaded.value) loaded.value = { ...loaded.value, invites: loaded.value.invites.filter((i) => i.id !== id) }
  } catch (error) {
    failure.value = toFailure(error).message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <section ref="root" class="mt-8 max-w-md space-y-3" data-sign-up-invites>
    <div class="flex items-center gap-1">
      <h2 class="font-semibold">{{ heading }}</h2>
      <AppInfo :label="infoLabel">{{ infoText }}</AppInfo>
    </div>
    <AppAlert v-if="loadFailed" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="loaded">

      <AppButton v-if="!making" variant="secondary" :label="makeLabel" data-sign-up-invite-open @click="open" />
      <form v-else class="space-y-3" novalidate @submit.prevent="make">
        <AppField v-model="email" :label="emailLabel" type="email" name="email" autocomplete="off" />
        <AppCheckbox v-if="mayEmail" v-model="sendEmail" :label="sendEmailLabel" />
        <AppButton type="submit" :label="submitLabel" :loading="working" />
      </form>

      <div v-if="link" class="space-y-3" data-sign-up-invite-made>
        <AppAlert v-if="notSent" tone="caution">{{ notSentText }}</AppAlert>
        <AppField :label="linkLabel" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-sign-up-invite-link': '' }" />
        <AppButton variant="secondary" :label="copyLabel" @click="copy" />
        <p class="text-ink-muted">{{ onceText }}</p>
      </div>

      <ul v-if="loaded.invites.length" class="divide-y divide-line">
        <li v-for="invite in loaded.invites" :key="invite.id" class="flex items-center justify-between gap-3 py-2" data-sign-up-invite>
          <dl class="min-w-0 space-y-0.5 break-words text-sm">
            <div class="flex gap-2"><dt class="text-ink-muted">For</dt><dd>{{ formatInvitee(invite.email) }}</dd></div>
            <div class="flex gap-2"><dt class="text-ink-muted">Made by</dt><dd>{{ invite.madeBy }}</dd></div>
            <div class="flex gap-2"><dt class="text-ink-muted">Stops working</dt><dd>{{ formatInviteExpiry(invite.expiresAt) }}</dd></div>
          </dl>
          <AppButton variant="quiet" class="shrink-0" :label="revokeLabel" :aria-label="formatRevokeAriaLabel(invite.email)" :disabled="working" @click="revoke(invite.id)" />
        </li>
      </ul>
      <p v-else class="text-ink-muted">{{ emptyText }}</p>
    </template>
  </section>
</template>
