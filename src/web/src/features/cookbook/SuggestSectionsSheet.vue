<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import type { RecipeListItem } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppChip from '@/ui/AppChip.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { type SuggestedSection, getFailureMessage, formatRecipeCount } from './cookbookSource'
import type { AcceptedSections, SectionSuggestion } from './useCookbookRecipes'

interface Row {
  key: string
  sectionId: string | null
  /** The name as suggested; it names the controls of the row however the name is edited. */
  original: string
  name: string
  draft: string
  editing: boolean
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
      draft: section.name,
      editing: false,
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

function tickSection(row: Row, on: boolean) {
  for (const id of row.recipeIds) row.ticks[id] = on
}

const chosen = computed<SuggestedSection[]>(() =>
  rows.value.filter(hasTickedRecipes).map((row) => ({ sectionId: row.sectionId, name: row.name, recipeIds: getTickedRecipeIds(row) })),
)
const moved = computed(() => chosen.value.reduce((sum, section) => sum + section.recipeIds.length, 0))
const summary = computed(() =>
  moved.value === 0
    ? 'Nothing moves.'
    : `${moved.value} of ${total.value} recipes ${moved.value === 1 ? 'moves' : 'move'} into ${chosen.value.length} ${chosen.value.length === 1 ? 'section' : 'sections'}.`,
)

async function startRename(row: Row) {
  row.draft = row.name
  row.editing = true
  await nextTick()
  document.querySelector<HTMLInputElement>(`[data-suggest-rename="${row.key}"] input`)?.focus()
}

function finishRename(row: Row) {
  if (!row.editing) return
  row.name = row.draft.trim() === '' ? row.name : row.draft
  row.editing = false
}

async function finishRenameByEnter(row: Row) {
  finishRename(row)
  await nextTick()
  document.querySelector<HTMLElement>(`[data-suggest-rename-open="${row.key}"]`)?.focus()
}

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
  <AppSidePanel v-model:open="open" title="Suggest sections" :focus-after-close="focusAfterClose">
    <p v-if="stage === 'asking'" class="text-ink-muted" role="status" data-suggest-asking>Sorting the recipes…</p>

    <div v-else-if="stage === 'failed'" class="space-y-3" data-suggest-failed>
      <AppAlert>{{ failure }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton label="Try again" data-suggest-retry @click="ask" />
      </div>
    </div>

    <p v-else-if="stage === 'none'" class="text-ink-muted" data-suggest-none>No sections to suggest.</p>

    <form v-else class="space-y-4" novalidate data-suggest-sections @submit.prevent="confirm">
      <p class="text-ink-muted" role="status" data-suggest-summary>{{ summary }}</p>
      <ul class="space-y-3">
        <li v-for="row in rows" :key="row.key" data-suggest-section :data-section-name="row.name">
          <div class="flex items-center gap-2">
            <AppField
              v-if="row.editing"
              v-model="row.draft"
              :label="`Name of ${row.original}`"
              hide-label
              autocomplete="off"
              class="min-w-0 flex-1"
              :data-suggest-rename="row.key"
              @keydown.enter.prevent="finishRenameByEnter(row)"
              @focusout="finishRename(row)"
            />
            <AppCheckbox v-else class="min-w-0 flex-1" :model-value="hasTickedRecipes(row)" :label="row.name" @update:model-value="tickSection(row, $event)">
              <template #label>
                <span class="font-semibold break-words">{{ row.name }}</span>
                <span class="ml-2 text-ink-muted">{{ formatRecipeCount(row.recipeIds.length) }}</span>
              </template>
            </AppCheckbox>
            <AppChip v-if="row.sectionId === null" label="New" />
            <AppIconButton
              v-if="row.sectionId === null && !row.editing"
              icon="lucide:pencil"
              :label="`Rename ${row.name}`"
              :data-suggest-rename-open="row.key"
              @click="startRename(row)"
            />
          </div>
          <ul class="ml-8 mt-1" :aria-label="`Recipes for ${row.name}`">
            <li v-for="id in row.recipeIds" :key="id">
              <AppCheckbox v-model="row.ticks[id]" :label="titles.get(id) ?? ''" />
            </li>
          </ul>
        </li>
      </ul>
      <div v-if="leftOut.length > 0" data-suggest-left-out>
        <h3 class="font-semibold">Stay in no section</h3>
        <ul class="ml-8 list-disc text-ink-muted">
          <li v-for="(title, at) in leftOut" :key="at" class="break-words">{{ title }}</li>
        </ul>
      </div>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Use these sections" :loading="working" :disabled="chosen.length === 0" data-suggest-confirm />
      </div>
    </form>
  </AppSidePanel>
</template>
