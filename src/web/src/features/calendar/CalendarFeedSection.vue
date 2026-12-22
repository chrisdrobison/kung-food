<script setup lang="ts">
import { computed, nextTick, onMounted, ref, watch } from 'vue'
import { ApiProblem, type CalendarFeedAddress, type CalendarFeedStatus } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { buildFeedAddress, needsConnection, buildSubscribeAddress } from './calendarFeedAddress'
import { loadFeedStatus, replaceFeedAddress, turnFeedOff, turnFeedOn } from './calendarFeedSource'

const online = useOnline()
const root = ref<HTMLElement | null>(null)
const status = ref<CalendarFeedStatus | null>(null)
const loadFailure = ref<string | null>(null)
const revealed = ref<string | null>(null)
const working = ref(false)
const problem = ref<string | null>(null)
useErrorToast(problem, 'Could not change the calendar feed')
const announcement = ref('')
const replaceOpen = ref(false)
const offOpen = ref(false)

const state = computed(() =>
  status.value ? (status.value.on ? 'on' : 'off') : loadFailure.value ? 'failed' : online.value ? 'loading' : 'offline',
)
const subscribe = computed(() => (revealed.value ? buildSubscribeAddress(revealed.value) : undefined))

const focus = async (selector: string) => {
  await nextTick()
  root.value?.querySelector<HTMLElement>(selector)?.focus()
}

async function load() {
  loadFailure.value = null
  try {
    status.value = await loadFeedStatus()
  } catch (error) {
    loadFailure.value = toFailure(error).message
  }
}

function showRevealedAddress(address: CalendarFeedAddress) {
  revealed.value = buildFeedAddress(address.path, window.location.origin)
  status.value = { on: true, turnedOnAt: address.turnedOnAt }
}

async function handleRefusal(error: unknown) {
  problem.value = toFailure(error).message
  if (error instanceof ApiProblem && error.status === 409) await load()
}

async function run(action: () => Promise<void>) {
  if (working.value || !online.value) return
  working.value = true
  problem.value = null
  try {
    await action()
  } catch (error) {
    await handleRefusal(error)
  } finally {
    working.value = false
  }
}

const turnOn = () =>
  run(async () => {
    showRevealedAddress(await turnFeedOn())
    announcement.value = 'The calendar feed is on. Its address is shown below.'
    await focus('[data-calendar-address]')
  })

const replace = () =>
  run(async () => {
    try {
      showRevealedAddress(await replaceFeedAddress())
      announcement.value = 'There is a new address. The old one no longer works.'
    } finally {
      replaceOpen.value = false
    }
    await focus('[data-calendar-address]')
  })

const turnOff = () =>
  run(async () => {
    try {
      await turnFeedOff()
      revealed.value = null
      status.value = { on: false, turnedOnAt: null }
      announcement.value = 'The calendar feed is off.'
    } finally {
      offOpen.value = false
    }
    await focus('[data-calendar-turn-on]')
  })

async function copy() {
  if (!revealed.value) return
  try {
    await navigator.clipboard.writeText(revealed.value)
    announcement.value = 'The address was copied.'
  } catch {
    root.value?.querySelector<HTMLInputElement>('[data-calendar-address]')?.select()
    announcement.value = 'The address could not be copied. It is selected: copy it yourself.'
  }
}

function ask(dialog: 'replace' | 'off') {
  problem.value = null
  if (dialog === 'replace') replaceOpen.value = true
  else offOpen.value = true
}

watch(online, (now) => now && !status.value && void load())
onMounted(() => online.value && void load())
</script>

<template>
  <section ref="root" aria-label="Calendar feed" data-calendar-feed :data-state="state">
    <p class="sr-only" role="status" aria-live="polite" data-calendar-announcement>{{ announcement }}</p>

    <p v-if="state === 'offline'" class="mt-2 text-ink-muted" data-calendar-offline>{{ needsConnection }}</p>
    <p v-else-if="state === 'loading'" class="mt-2 text-ink-muted">Loading…</p>
    <div v-else-if="state === 'failed'" class="mt-2 space-y-3">
      <AppAlert tone="caution" data-calendar-load-failed>{{ loadFailure }}</AppAlert>
      <AppButton variant="secondary" label="Try again" data-calendar-retry @click="load" />
    </div>

    <template v-else>
      <div v-if="state === 'on'" class="mb-4 space-y-4">
        <div v-if="revealed" class="space-y-3" data-calendar-revealed>
          <AppField label="Calendar address" :model-value="revealed" readonly autocomplete="off" :input-attrs="{ 'data-calendar-address': '' }" />
          <div class="flex flex-wrap gap-2">
            <AppButton variant="secondary" label="Copy" aria-label="Copy the calendar address" data-calendar-copy @click="copy" />
            <AppButton
              variant="secondary"
              label="Subscribe"
              aria-label="Subscribe to the calendar feed in your calendar app"
              :to="subscribe"
              external
              data-calendar-subscribe
            />
          </div>
          <p class="text-ink-muted" data-calendar-shown-once>The address is shown only now, so copy it or subscribe.</p>
        </div>

        <AppAlert tone="caution" data-calendar-warning>Anyone with the address can read your meal plan, with no sign-in.</AppAlert>
      </div>
      <div class="flex flex-wrap items-center gap-2">
        <AppButton v-if="state === 'off'" label="Turn on" :disabled="!online" :loading="working" data-calendar-turn-on @click="turnOn" />
        <template v-else>
          <AppButton variant="secondary" label="Make a new address" :disabled="!online || working" data-calendar-replace @click="ask('replace')" />
          <AppButton variant="secondary" label="Turn off" :disabled="!online || working" data-calendar-off @click="ask('off')" />
        </template>
        <AppInfo label="About the calendar feed" data-calendar-about>
          <p>See your planned meals in the calendar on your phone or computer. When the plan changes, the calendar app picks it up.</p>
          <p>Turn it on to get an address, then subscribe to that address in Apple Calendar, Google Calendar or another calendar app.</p>
          <p>Each meal is an all-day event, from four weeks back to twelve weeks ahead.</p>
          <p>If you lose the address or the wrong person gets it, make a new one. The old one stops working at once.</p>
        </AppInfo>
      </div>

    </template>

    <AppDialog v-model:open="replaceOpen" title="Make a new address?">
      <div class="space-y-3" data-calendar-replace-confirm>
        <p>The old address stops working at once, in every calendar app.</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-calendar-replace-cancel @click="replaceOpen = false" />
        <AppButton label="Make a new address" :loading="working" data-calendar-replace-yes @click="replace" />
      </template>
    </AppDialog>

    <AppDialog v-model:open="offOpen" title="Turn the calendar feed off?">
      <div class="space-y-3" data-calendar-off-confirm>
        <p>The address stops working and calendar apps stop updating.</p>
      </div>
      <template #actions>
        <AppButton variant="secondary" label="Cancel" :disabled="working" data-calendar-off-cancel @click="offOpen = false" />
        <AppButton variant="danger" label="Turn off" :loading="working" data-calendar-off-yes @click="turnOff" />
      </template>
    </AppDialog>
  </section>
</template>
