<script setup lang="ts">
import { useOnline } from '@/features/export/useOnline'
import AppAlert from '@/ui/AppAlert.vue'
import EaterFoodsEditor from './EaterFoodsEditor.vue'
import { needsConnection } from './eaterFoodsSource'
import { conflictsLimit, foodCoversOnlyItself } from './foodLimits'
import type { Roster } from './useEaters'

const props = defineProps<{ roster: Roster; offline?: boolean }>()

const online = useOnline()
</script>

<template>
  <section aria-labelledby="eater-foods" class="rounded-lg border border-line bg-surface p-4 sm:p-6" data-eater-foods>
    <h2 id="eater-foods" class="text-lg font-semibold">Foods someone does not eat</h2>
    <p class="mt-2 text-ink-muted">
      Choose the foods each person does not eat, because of an allergy or for another reason. Recipes with them are named on the recipe and are left out when
      Kung Food suggests meals.
    </p>
    <p class="mt-2 text-ink-muted" data-conflicts-limit>{{ conflictsLimit }} {{ foodCoversOnlyItself }}</p>
    <p v-if="props.offline || !online" class="mt-2 text-ink-muted" data-eater-foods-offline>{{ needsConnection }}</p>

    <AppAlert v-if="roster.failure" tone="caution" class="mt-4" data-eater-foods-load-failed>{{ roster.failure }}</AppAlert>
    <p v-else-if="!roster.eaters" class="mt-4 text-ink-muted">Loading…</p>
    <div v-else class="mt-2 divide-y divide-line">
      <EaterFoodsEditor v-for="eater in roster.eaters" :key="eater.id" :eater="eater" :offline="!!props.offline || !online" @saved="roster.put" />
    </div>
  </section>
</template>
