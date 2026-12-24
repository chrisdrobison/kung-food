<script setup lang="ts">
import { computed } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import { formatShortDuration } from './cookTimers'
import type { TimerRow } from './useCookTimers'

const props = defineProps<{ row: TimerRow; compact?: boolean; soundOn: boolean }>()
const emit = defineEmits<{ pause: []; resume: []; addMinute: []; cancel: []; toggleSound: [] }>()

// One minute more can leave more than the timer was set for.
const elapsed = computed(() => Math.min(1, Math.max(0, 1 - props.row.leftMs / (props.row.seconds * 1000))))
</script>

<template>
  <div role="group" :aria-label="`${row.name} timer`" tabindex="-1" class="w-full rounded-lg outline-none" data-cook-timer :data-timer-id="row.id" :data-timer-state="row.state">
    <span class="sr-only" data-timer-name>{{ row.name }}</span>
    <p v-if="compact" class="text-sm font-semibold text-ink-muted" data-timer-length>{{ formatShortDuration(row.seconds) }}</p>
    <p class="leading-none font-bold text-primary tabular-nums" :class="compact ? 'text-5xl' : 'text-[4.75rem] lg:text-[6.5rem]'" data-timer-clock>{{ row.clock }}</p>
    <p v-if="row.state === 'paused'" class="mt-1 text-ink-muted" data-timer-paused>Paused</p>
    <div aria-hidden="true" class="mt-3 h-1.5 max-w-[28.75rem] overflow-hidden rounded-full bg-edge">
      <div class="h-full bg-primary" :style="{ width: `${elapsed * 100}%` }" />
    </div>
    <div class="mt-3 flex flex-wrap items-center gap-2">
      <AppButton v-if="row.state === 'running'" class="min-h-13! px-4!" variant="secondary" icon="lucide:pause" label="Pause" :aria-label="`Pause ${row.name} timer`" @click="emit('pause')" />
      <AppButton v-else class="min-h-13! px-4!" variant="secondary" icon="lucide:play" label="Resume" :aria-label="`Resume ${row.name} timer`" @click="emit('resume')" />
      <AppButton class="min-h-13! px-4!" variant="secondary" label="+1 min" :aria-label="`+1 min, ${row.name} timer`" @click="emit('addMinute')" />
      <AppButton class="min-h-13!" variant="quiet" label="Cancel" :aria-label="`Cancel ${row.name} timer`" @click="emit('cancel')" />
      <AppIconButton full :icon="soundOn ? 'lucide:volume-2' : 'lucide:volume-x'" label="Timer sound" :aria-pressed="soundOn" data-timer-sound @click="emit('toggleSound')" />
    </div>
  </div>
</template>
