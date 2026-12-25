<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useTemplateRef, watch } from 'vue'
import { toFailure } from '@/features/session/useSessionStore'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useAppToast } from '@/ui/useAppToast'
import { useErrorToast } from '@/ui/useErrorToast'
import { loadSignUpInvites, makeInvite, revokeInvite, buildSignUpInviteLink, type SignUpInvites } from './adminSignUpInvitesSource'
import {
  cancelLabel,
  copyLabel,
  doneLabel,
  emailLabel,
  emailPlaceholder,
  emptyText,
  formatCancelAriaLabel,
  formatInvitee,
  formatInviteTerms,
  formatLinkLabel,
  formatSentNotice,
  formatUnsentNotice,
  heading,
  infoLabel,
  infoText,
  loadFailedText,
  makeLabel,
  notSentText,
  onceText,
  panelSentence,
  sendEmailLabel,
  submitLabel,
} from './adminSignUpInvitesText'

const toast = useAppToast()
const body = useTemplateRef<HTMLElement>('body')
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
/** Who the shown link is for; empty for anyone. */
const linkFor = ref('')
/** Goes up each time the panel closes, so an answer can tell it is for an earlier one. */
let closings = 0
let left = false
onBeforeUnmount(() => {
  left = true
  closings++
})
/** The invite whose link is shown. */
let shownInvite: string | null = null

const typed = computed(() => email.value.trim() !== '')
const mayEmail = computed(() => loaded.value?.canEmail === true && typed.value)

onMounted(load)

async function load() {
  try {
    loaded.value = await loadSignUpInvites()
    loadFailed.value = false
  } catch {
    loadFailed.value = true
  }
}

watch(making, (open) => {
  if (open) return
  closings++
  link.value = null
  notSent.value = false
  email.value = ''
  sendEmail.value = false
  failure.value = null
})

async function make() {
  if (working.value) return
  working.value = true
  failure.value = null
  const asked = sendEmail.value && mayEmail.value
  const to = email.value.trim()
  const askedIn = closings
  try {
    const made = await makeInvite(to, asked)
    if (made.emailed) toast.say(formatSentNotice(to))
    if (askedIn === closings) {
      linkFor.value = to
      shownInvite = made.id
      link.value = buildSignUpInviteLink(made.token, window.location.origin)
      notSent.value = asked && !made.emailed
    } else if (asked && !made.emailed) toast.fail(formatUnsentNotice(to))
    await load()
    await nextTick()
    if (askedIn === closings) body.value?.querySelector<HTMLElement>('[data-sign-up-invite-link]')?.focus()
  } catch (error) {
    const message = toFailure(error).message
    if (askedIn === closings) failure.value = message
    else toast.fail(message)
  } finally {
    working.value = false
  }
}

async function copy() {
  const field = body.value?.querySelector<HTMLInputElement>('[data-sign-up-invite-link]') ?? null
  try {
    await navigator.clipboard.writeText(link.value ?? '')
  } catch {
    field?.select()
  }
}

async function cancel(id: string) {
  if (working.value) return
  working.value = true
  failure.value = null
  try {
    await revokeInvite(id)
    if (loaded.value) loaded.value = { ...loaded.value, invites: loaded.value.invites.filter((i) => i.id !== id) }
    if (link.value && id === shownInvite) making.value = false
  } catch (error) {
    const message = toFailure(error).message
    if (left) toast.fail(message)
    else failure.value = message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <section class="mt-6" data-sign-up-invites>
    <div class="flex flex-wrap items-center justify-between gap-2">
      <div class="flex items-center gap-1">
        <h2 class="text-2xl">{{ heading }}</h2>
        <AppInfo :label="infoLabel">{{ infoText }}</AppInfo>
      </div>
      <AppButton v-if="loaded" :variant="making ? 'secondary' : 'primary'" icon="lucide:plus" :label="makeLabel" data-sign-up-invite-open @click="making = true" />
    </div>
    <AppAlert v-if="loadFailed" class="mt-2" tone="caution">{{ loadFailedText }}</AppAlert>
    <template v-else-if="loaded">
      <ul v-if="loaded.invites.length" class="mt-2 border-t border-line">
        <li v-for="invite in loaded.invites" :key="invite.id" class="flex items-center justify-between gap-3 border-b border-line py-2.5" data-sign-up-invite>
          <div class="min-w-0 [overflow-wrap:anywhere]">
            <p class="font-semibold">{{ formatInvitee(invite.email) }}</p>
            <p class="text-sm text-ink-muted">{{ formatInviteTerms(invite) }}</p>
          </div>
          <AppButton variant="secondary" class="shrink-0" :label="cancelLabel" :aria-label="formatCancelAriaLabel(invite.email)" :disabled="working" @click="cancel(invite.id)" />
        </li>
      </ul>
      <p v-else class="mt-2 border-t border-line pt-3 text-ink-muted">{{ emptyText }}</p>
    </template>

    <AppSidePanel v-model:open="making" :title="makeLabel" beside>
      <div ref="body" data-sign-up-invite-panel>
        <form v-if="!link" id="sign-up-invite-form" class="space-y-3" novalidate @submit.prevent="make">
          <AppField v-model="email" :label="emailLabel" :placeholder="emailPlaceholder" type="email" name="email" autocomplete="off" />
          <AppCheckbox v-if="mayEmail" v-model="sendEmail" :label="sendEmailLabel" />
          <p class="text-ink-muted">{{ panelSentence }}</p>
        </form>
        <div v-else class="space-y-3" data-sign-up-invite-made>
          <AppAlert v-if="notSent" tone="caution">{{ notSentText }}</AppAlert>
          <AppField :label="formatLinkLabel(linkFor)" :model-value="link" readonly autocomplete="off" :input-attrs="{ 'data-sign-up-invite-link': '' }" />
          <AppButton variant="secondary" :label="copyLabel" icon="lucide:copy" @click="copy" />
          <p class="text-ink-muted">{{ onceText }}</p>
        </div>
      </div>
      <template #foot>
        <AppButton v-if="!link" class="flex-1" :label="submitLabel" :loading="working" @click="make" />
        <AppButton v-else class="flex-1" :label="doneLabel" @click="making = false" />
      </template>
    </AppSidePanel>
  </section>
</template>
