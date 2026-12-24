<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { RecipeListItem } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppField from '@/ui/AppField.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { type SuggestedSection, getFailureMessage } from './cookbookSource'
import type { AcceptedSections, SectionSuggestion } from './useCookbookRecipes'

interface Row {
  key: string
  sectionId: string | null
  /** The name as suggested; it names the field however the name is edited. */
  original: string
  name: string
  recipeIds: string[]
  ticks: Record<string, boolean>
}

const props = defineProps<{
  suggest: () => Promise<SectionSuggestion>
  accept: (chosen: SuggestedSection[]) => Promise<AcceptedSections>
  /** Where focus goes once the sheet has closed after a save. */
  focusAfter?: (sectionId: string) => HTMLElement | null | undefined
}>()
const open = defineModel<boolean>('open', { default: false })

const stage = ref<'asking' | 'failed' | 'none' | 'suggested'>('asking')
const failure = ref<string | null>(null)
const refusal = ref<string | null>(null)
useErrorToast(refusal)
const rows = ref<Row[]>([])
const titles = ref(new Map<string, string>())
const leftOut = ref<string[]>([])
const total = ref(0)
const working = ref(false)
const focusTarget = ref<string | null>(null)
let epoch = 0

async function ask() {
  const mine = ++epoch
  stage.value = 'asking'
  failure.value = null
  refusal.value = null
  focusTarget.value = null
  try {
    const answer = await props.suggest()
    if (mine !== epoch) return
    titles.value = new Map(answer.loose.map((recipe: RecipeListItem) => [recipe.id, recipe.title]))
    total.value = answer.loose.length
    const placed = new Set(answer.sections.flatMap((section) => section.recipeIds))
    leftOut.value = answer.loose.filter((recipe) => !placed.has(recipe.id)).map((recipe) => recipe.title)
    rows.value = answer.sections.map((section, at) => ({
      key: `${at}`,
      sectionId: section.sectionId,
      original: section.name,
      name: section.name,
      recipeIds: section.recipeIds,
      ticks: Object.fromEntries(section.recipeIds.map((id) => [id, true])),
    }))
    stage.value = rows.value.length === 0 ? 'none' : 'suggested'
  } catch (error) {
    if (mine !== epoch) return
    failure.value = getFailureMessage(toFailure(error))
    stage.value = 'failed'
  }
}

watch(
  open,
  (now) => {
    epoch += 1
    rows.value = []
    leftOut.value = []
    if (now) void ask()
  },
  { immediate: true },
)

const getTickedRecipeIds = (row: Row) => row.recipeIds.filter((id) => row.ticks[id])
const hasTickedRecipes = (row: Row) => getTickedRecipeIds(row).length > 0

const chosen = computed<SuggestedSection[]>(() =>
  rows.value
    .filter(hasTickedRecipes)
    .map((row) => ({ sectionId: row.sectionId, name: row.name.trim() || row.original, recipeIds: getTickedRecipeIds(row) })),
)
const confirmLabel = computed(() => {
  const count = chosen.value.length
  if (count === 0) return 'Use these sections'
  return count === 1 ? 'Use this one' : `Use these ${count}`
})
const moved = computed(() => chosen.value.reduce((sum, section) => sum + section.recipeIds.length, 0))
const summary = computed(() =>
  moved.value === 0
    ? 'Nothing moves.'
    : `${moved.value} of ${total.value} recipes ${moved.value === 1 ? 'moves' : 'move'} into ${chosen.value.length} ${chosen.value.length === 1 ? 'section' : 'sections'}.`,
)

async function confirm() {
  if (working.value || chosen.value.length === 0) return
  const mine = epoch
  working.value = true
  refusal.value = null
  try {
    const result = await props.accept(chosen.value)
    if (mine !== epoch) return
    if (result.status === 'saved') focusTarget.value = result.first
    open.value = false
  } catch (error) {
    if (mine === epoch) refusal.value = getFailureMessage(toFailure(error))
  } finally {
    working.value = false
  }
}

const focusAfterClose = () => (focusTarget.value ? props.focusAfter?.(focusTarget.value) : undefined)
</script>

<template>
  <AppSidePanel v-model:open="open" beside title="Suggested sections" :focus-after-close="focusAfterClose">
    <p v-if="stage === 'asking'" class="text-ink-muted" role="status" data-suggest-asking>Sorting the recipes…</p>

    <div v-else-if="stage === 'failed'" data-suggest-failed>
      <AppAlert>{{ failure }}</AppAlert>
    </div>

    <p v-else-if="stage === 'none'" class="text-ink-muted" data-suggest-none>No sections to suggest.</p>

    <form v-else class="space-y-5" novalidate data-suggest-sections @submit.prevent="confirm">
      <p class="text-ink-muted" role="status" data-suggest-summary>{{ summary }}</p>
      <ul class="space-y-5">
        <li v-for="row in rows" :key="row.key" class="space-y-1" data-suggest-section :data-section-name="row.name">
          <AppField
            v-if="row.sectionId === null"
            v-model="row.name"
            :label="`Name of ${row.original}`"
            hide-label
            autocomplete="off"
            input-class="font-heading text-lg! font-bold"
            :data-suggest-rename="row.key"
          />
          <h3 v-else class="text-lg font-bold [overflow-wrap:anywhere]">{{ row.name }}</h3>
          <ul :aria-label="`Recipes for ${row.original}`">
            <li v-for="id in row.recipeIds" :key="id">
              <AppCheckbox v-model="row.ticks[id]" :label="titles.get(id) ?? ''" />
            </li>
          </ul>
        </li>
      </ul>
      <div v-if="leftOut.length > 0" data-suggest-left-out>
        <h3 class="font-sans text-sm font-semibold">Stay in no section</h3>
        <ul class="ml-6 list-disc text-ink-muted">
          <li v-for="(title, at) in leftOut" :key="at" class="break-words">{{ title }}</li>
        </ul>
      </div>
    </form>

    <template v-if="stage === 'failed' || stage === 'suggested'" #foot>
      <AppButton v-if="stage === 'failed'" class="flex-1" label="Try again" data-suggest-retry @click="ask" />
      <AppButton v-else class="flex-1" :label="confirmLabel" :loading="working" :disabled="chosen.length === 0" data-suggest-confirm @click="confirm" />
      <AppButton variant="secondary" label="Cancel" @click="open = false" />
    </template>
  </AppSidePanel>
</template>
