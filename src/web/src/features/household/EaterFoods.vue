<script setup lang="ts">
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import AppInfo from '@/ui/AppInfo.vue'
import EaterFoodsEditor from './EaterFoodsEditor.vue'
import { needsConnection } from './eaterFoodsSource'
import { conflictsLimit, conflictsLimitDetail, foodCoversOnlyItself } from './foodLimits'
import type { Roster } from './useEaters'

const props = defineProps<{ roster: Roster; offline?: boolean }>()

const online = useOnline()
</script>

<template>
  <section aria-labelledby="eater-foods" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-eater-foods>
    <div class="flex items-center gap-1">
      <h2 id="eater-foods" class="text-lg font-semibold">Foods someone does not eat</h2>
      <AppInfo label="About foods someone does not eat" data-eater-foods-about>
        <p>A recipe with one of these foods says so above its ingredients and is left out when Kung Food suggests meals.</p>
        <p>{{ conflictsLimitDetail }}</p>
        <p>{{ foodCoversOnlyItself }}</p>
      </AppInfo>
    </div>
    <p class="text-ink-muted" data-conflicts-limit>{{ conflictsLimit }}</p>
    <p v-if="props.offline || !online" class="mt-2 text-ink-muted" data-eater-foods-offline>{{ needsConnection }}</p>

    <AppAlert v-if="roster.failure" tone="caution" class="mt-4" data-eater-foods-load-failed>{{ roster.failure }}</AppAlert>
    <p v-else-if="!roster.eaters" class="mt-4 text-ink-muted">Loading…</p>
    <div v-else class="mt-2 divide-y divide-line">
      <EaterFoodsEditor v-for="eater in roster.eaters" :key="eater.id" :eater="eater" :offline="!!props.offline || !online" @saved="roster.put" />
    </div>
  </section>
</template>
