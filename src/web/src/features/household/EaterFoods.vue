<script setup lang="ts">
import { onMounted, ref } from 'vue'
import type { EaterSummary } from '@/api'
import { useOnline } from '@/features/export/useOnline'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import EaterFoodsEditor from './EaterFoodsEditor.vue'
import { loadEaters, needsConnection } from './eaterFoodsSource'
import { conflictsLimit, foodCoversOnlyItself } from './foodLimits'

const props = defineProps<{ offline?: boolean }>()

const online = useOnline()
const eaters = ref<EaterSummary[] | null>(null)
const failure = ref<string | null>(null)

onMounted(async () => {
  try {
    eaters.value = await loadEaters()
  } catch (error) {
    failure.value = failureOf(error).message
  }
})

const replace = (saved: EaterSummary) => {
  eaters.value = (eaters.value ?? []).map((eater) => (eater.id === saved.id ? saved : eater))
}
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

    <AppAlert v-if="failure" tone="caution" class="mt-4" data-eater-foods-load-failed>{{ failure }}</AppAlert>
    <p v-else-if="!eaters" class="mt-4 text-ink-muted">Loading…</p>
    <div v-else class="mt-2 divide-y divide-line">
      <EaterFoodsEditor v-for="eater in eaters" :key="eater.id" :eater="eater" :offline="!!props.offline || !online" @saved="replace" />
    </div>
  </section>
</template>
