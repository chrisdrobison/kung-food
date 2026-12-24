<script setup lang="ts">
import type { DrivePickerSettings } from '@/api'
import AppButton from '@/ui/AppButton.vue'
import { chooseAgain, useDriveImport } from './useDriveImport'

const props = defineProps<{
  settings: DrivePickerSettings
  label: string
  /** Whether the button is shown; what a run of several files says stays either way. */
  offered: boolean
  buttonClass?: string
}>()
const emit = defineEmits<{ started: [importId: string]; afterStart: [] }>()

const { working, message, lines, heading, stopped, choose } = useDriveImport({
  settings: props.settings,
  started: (importId) => emit('started', importId),
  afterStart: () => emit('afterStart'),
})

const describeLineStatus = (line: (typeof lines.value)[number]) =>
  line.state === 'waiting' ? 'Waiting' : line.state === 'sending' ? 'Sending' : line.state === 'started' ? 'Started' : (line.sentence ?? '')
</script>

<template>
  <div class="contents" data-import-drive>
    <AppButton v-if="offered" variant="secondary" icon="lucide:hard-drive" :class="buttonClass" :label="label" :loading="working" data-drive-choose @click="choose" />
    <p v-if="message" class="order-last w-full text-tone-bad-ink" role="alert" data-drive-message>{{ message }}</p>
    <div v-if="lines.length > 1" class="order-last w-full" data-drive-run>
      <p v-if="heading" class="font-semibold" role="status" data-drive-heading>{{ heading }}</p>
      <ul class="mt-1 divide-y divide-line">
        <li v-for="line in lines" :key="line.id" class="flex flex-col gap-0.5 py-2 sm:flex-row sm:gap-3" data-drive-file>
          <span class="min-w-0 break-words font-medium sm:flex-1">{{ line.name }}</span>{{ ' ' }}<span class="text-sm" :class="line.state === 'refused' ? 'text-tone-bad-ink' : 'text-ink-muted'" data-drive-state>{{ describeLineStatus(line) }}</span>
        </li>
      </ul>
      <p v-if="stopped" class="mt-1" data-drive-stopped>{{ chooseAgain }}</p>
    </div>
  </div>
</template>
