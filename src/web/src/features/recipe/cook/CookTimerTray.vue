<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import type { TimerRow } from './useCookTimers'

defineProps<{ rows: TimerRow[]; soundOn: boolean }>()

const emit = defineEmits<{
  pause: [id: string]
  resume: [id: string]
  addMinute: [id: string]
  remove: [id: string]
  goTo: [step: number]
  toggleSound: []
}>()
</script>

<template>
  <section
    v-if="rows.length > 0"
    aria-label="Timers"
    class="border-t border-line pt-1 pr-[max(0.75rem,env(safe-area-inset-right))] pl-[max(0.75rem,env(safe-area-inset-left))]"
    data-timer-tray
  >
    <div class="flex items-center justify-between gap-2">
      <h2 class="text-sm font-semibold text-ink-muted">Timers</h2>
      <AppButton
        variant="quiet"
        :label="soundOn ? 'Sound on' : 'Sound off'"
        :icon="soundOn ? 'lucide:volume-2' : 'lucide:volume-x'"
        data-timer-sound
        @click="emit('toggleSound')"
      />
    </div>
    <ul class="max-h-[min(15rem,35dvh)] divide-y divide-line overflow-y-auto">
      <li
        v-for="row in rows"
        :key="row.id"
        tabindex="-1"
        role="group"
        :aria-label="`${row.name} timer`"
        class="py-1 outline-none"
        :data-timer-id="row.id"
        :data-timer-state="row.state"
      >
        <div class="flex items-center justify-between gap-3">
          <button
            type="button"
            class="min-h-11 min-w-0 flex-1 truncate rounded-sm text-left font-medium underline-offset-2 hover:underline"
            :aria-label="`${row.name}, go to its step`"
            data-timer-name
            @click="emit('goTo', row.step)"
          >
            {{ row.name }}
          </button>
          <span
            v-if="row.state === 'done'"
            class="rounded-sm bg-tone-good px-2 py-1 font-semibold text-tone-good-ink ring-1 ring-tone-good-line"
            data-timer-done
            >Done</span
          >
          <span v-else class="text-xl font-semibold tabular-nums" data-timer-clock>{{ row.clock }}</span>
          <span v-if="row.state === 'paused'" class="text-sm text-ink-muted" data-timer-paused>Paused</span>
        </div>
        <p v-if="row.endedAgo" class="text-sm text-ink-muted" data-timer-ago>
          {{ row.endedAgo }}
        </p>
        <div class="flex flex-wrap gap-2 pb-1">
          <template v-if="row.state !== 'done'">
            <AppButton
              v-if="row.state === 'running'"
              variant="secondary"
              label="Pause"
              :aria-label="`Pause ${row.name} timer`"
              @click="emit('pause', row.id)"
            />
            <AppButton v-else variant="secondary" label="Resume" :aria-label="`Resume ${row.name} timer`" @click="emit('resume', row.id)" />
            <AppButton variant="secondary" label="+1 min" :aria-label="`+1 min, ${row.name} timer`" @click="emit('addMinute', row.id)" />
            <AppButton variant="quiet" label="Cancel" :aria-label="`Cancel ${row.name} timer`" @click="emit('remove', row.id)" />
          </template>
          <AppButton v-else variant="secondary" label="Dismiss" :aria-label="`Dismiss ${row.name} timer`" @click="emit('remove', row.id)" />
        </div>
      </li>
    </ul>
  </section>
</template>
