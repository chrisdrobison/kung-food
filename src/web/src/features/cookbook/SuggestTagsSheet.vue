<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { toFailure } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppChip from '@/ui/AppChip.vue'
import AppField from '@/ui/AppField.vue'
import AppIconButton from '@/ui/AppIconButton.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { type AcceptedTag, getFailureMessage, formatRecipeCount } from './cookbookSource'
import type { AcceptedTags, TagSuggestion } from './useCookbookRecipes'

interface Row {
  key: string
  isNew: boolean
  /** The label as suggested; it names the controls of the row however the label is edited. */
  original: string
  label: string
  draft: string
  editing: boolean
  recipes: { id: string; title: string }[]
  ticks: Record<string, boolean>
}

const props = defineProps<{
  suggest: () => Promise<TagSuggestion>
  accept: (chosen: AcceptedTag[]) => Promise<AcceptedTags>
}>()
const open = defineModel<boolean>('open', { default: false })

const stage = ref<'asking' | 'failed' | 'none' | 'suggested'>('asking')
const failure = ref<string | null>(null)
const refusal = ref<string | null>(null)
useErrorToast(refusal)
const rows = ref<Row[]>([])
const working = ref(false)
let epoch = 0

async function ask() {
  const mine = ++epoch
  stage.value = 'asking'
  failure.value = null
  refusal.value = null
  try {
    const answer = await props.suggest()
    if (mine !== epoch) return
    rows.value = answer.tags.map((tag, at) => ({
      key: `${at}`,
      isNew: tag.isNew,
      original: tag.label,
      label: tag.label,
      draft: tag.label,
      editing: false,
      recipes: tag.recipes,
      ticks: Object.fromEntries(tag.recipes.map((recipe) => [recipe.id, true])),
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
    if (now) void ask()
  },
  { immediate: true },
)

const getTickedRecipeIds = (row: Row) => row.recipes.filter((recipe) => row.ticks[recipe.id]).map((recipe) => recipe.id)
const hasTickedRecipes = (row: Row) => getTickedRecipeIds(row).length > 0

function tickTag(row: Row, on: boolean) {
  for (const recipe of row.recipes) row.ticks[recipe.id] = on
}

const chosen = computed<AcceptedTag[]>(() => rows.value.filter(hasTickedRecipes).map((row) => ({ label: row.label, recipeIds: getTickedRecipeIds(row) })))
const recipesTagged = computed(() => new Set(chosen.value.flatMap((tag) => tag.recipeIds)).size)
const summary = computed(() =>
  chosen.value.length === 0
    ? 'Nothing is added.'
    : `${chosen.value.length} ${chosen.value.length === 1 ? 'tag goes' : 'tags go'} on ${formatRecipeCount(recipesTagged.value)}.`,
)

async function startRename(row: Row) {
  row.draft = row.label
  row.editing = true
  await nextTick()
  document.querySelector<HTMLInputElement>(`[data-suggest-rename="${row.key}"] input`)?.focus()
}

function finishRename(row: Row) {
  if (!row.editing) return
  row.label = row.draft.trim() === '' ? row.label : row.draft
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
    await props.accept(chosen.value)
    if (mine !== epoch) return
    open.value = false
  } catch (error) {
    if (mine === epoch) refusal.value = getFailureMessage(toFailure(error))
  } finally {
    working.value = false
  }
}
</script>

<template>
  <AppSidePanel v-model:open="open" beside title="Suggested tags">
    <p v-if="stage === 'asking'" class="text-ink-muted" role="status" data-suggest-asking>Finding tags…</p>

    <div v-else-if="stage === 'failed'" class="space-y-3" data-suggest-failed>
      <AppAlert>{{ failure }}</AppAlert>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton label="Try again" data-suggest-retry @click="ask" />
      </div>
    </div>

    <p v-else-if="stage === 'none'" class="text-ink-muted" data-suggest-none>No tags to suggest.</p>

    <form v-else class="space-y-4" novalidate data-suggest-tags @submit.prevent="confirm">
      <p class="text-ink-muted" role="status" data-suggest-summary>{{ summary }}</p>
      <ul class="space-y-3">
        <li v-for="row in rows" :key="row.key" data-suggest-tag :data-tag-label="row.label">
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
            <AppCheckbox v-else class="min-w-0 flex-1" :model-value="hasTickedRecipes(row)" :label="row.label" @update:model-value="tickTag(row, $event)">
              <template #label>
                <span class="font-semibold break-words">{{ row.label }}</span>
                <span class="ml-2 text-ink-muted">{{ formatRecipeCount(row.recipes.length) }}</span>
              </template>
            </AppCheckbox>
            <AppChip v-if="row.isNew" label="New" />
            <AppIconButton v-if="row.isNew && !row.editing" icon="lucide:pencil" :label="`Rename ${row.label}`" :data-suggest-rename-open="row.key" @click="startRename(row)" />
          </div>
          <ul class="ml-8 mt-1" :aria-label="`Recipes for ${row.label}`">
            <li v-for="recipe in row.recipes" :key="recipe.id">
              <AppCheckbox v-model="row.ticks[recipe.id]" :label="recipe.title" />
            </li>
          </ul>
        </li>
      </ul>
      <div class="flex justify-end gap-2">
        <AppButton variant="secondary" label="Cancel" @click="open = false" />
        <AppButton type="submit" label="Add tags" :loading="working" :disabled="chosen.length === 0" data-suggest-confirm />
      </div>
    </form>
  </AppSidePanel>
</template>
