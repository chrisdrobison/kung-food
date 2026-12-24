<script setup lang="ts">
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import type { TimerRow } from './useCookTimers'

defineProps<{ rows: TimerRow[] }>()
const emit = defineEmits<{ goTo: [step: number]; addMinute: [id: string]; dismiss: [id: string] }>()
</script>

<template>
  <section v-if="rows.length > 0" aria-label="Timers" class="pt-2" data-timer-tray>
    <ul class="grid max-h-[min(12rem,30dvh)] gap-2 overflow-y-auto p-0.5 lg:grid-cols-2">
      <li
        v-for="row in rows"
        :key="row.id"
        role="group"
        :aria-label="`${row.name} timer`"
        class="flex min-h-14 items-center gap-2 rounded-xl border px-2 only:col-span-full"
        :class="row.state === 'done' ? 'border-primary bg-primary text-(--kf-on-primary) [--kf-focus:var(--kf-on-primary)]' : 'border-line bg-surface'"
        :data-timer-id="row.id"
        :data-timer-state="row.state"
      >
        <button type="button" class="flex min-h-11 min-w-0 flex-1 cursor-pointer items-center gap-2.5 rounded-md px-1 text-left" :aria-label="`${row.name}, go to step ${row.step}`" @click="emit('goTo', row.step)">
          <AppIcon name="lucide:timer" class="size-5 shrink-0" aria-hidden="true" />
          <span class="min-w-0 flex-1">
            <span class="block truncate font-bold"><span data-timer-name>{{ row.name }}</span><span v-if="row.state === 'done'" data-timer-done> is done</span></span>
            <span v-if="row.endedAgo" class="block text-sm" data-timer-ago>{{ row.endedAgo }}</span>
          </span>
          <span v-if="row.state === 'paused'" class="text-sm text-ink-muted" data-timer-paused>Paused</span>
          <span v-if="row.state !== 'done'" class="text-xl font-bold tabular-nums" data-timer-clock>{{ row.clock }}</span>
        </button>
        <template v-if="row.state === 'done'">
          <AppButton class="min-h-11! bg-transparent text-(--kf-on-primary)! ring-(--kf-on-primary)! hover:bg-transparent" variant="secondary" label="+1 min" :aria-label="`+1 min, ${row.name} timer`" @click="emit('addMinute', row.id)" />
          <AppButton class="min-h-11! min-w-13 bg-(--kf-on-primary)! text-primary! hover:bg-(--kf-on-primary)" variant="quiet" label="OK" :aria-label="`OK, ${row.name} timer`" @click="emit('dismiss', row.id)" />
        </template>
      </li>
    </ul>
  </section>
</template>
