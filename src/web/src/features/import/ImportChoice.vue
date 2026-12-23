<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { ImportDetail } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppInfo from '@/ui/AppInfo.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import DiscardImport from './DiscardImport.vue'
import { chooseRecipesOf, chooseWholeOf } from './importSource'
import { getStateLabel } from './useImportQueue'

const props = defineProps<{ detail: ImportDetail }>()
const emit = defineEmits<{ chosen: []; discarded: [] }>()

const picked = ref<Set<number>>(new Set())
const working = ref(false)
const problem = ref<string>()
useErrorToast(problem, 'The recipes were not started')
const started = ref('')

const what = computed(() => (props.detail.kind === 'File' ? 'file' : 'text'))
const found = computed(() =>
  (props.detail.found ?? []).map((recipe) => ({
    ...recipe,
    index: Number(recipe.index),
    ingredientLines: Number(recipe.ingredientLines),
    steps: Number(recipe.steps),
  })),
)
const children = computed(() => props.detail.children ?? [])
const wholeChosen = computed(() => children.value.some((child) => Number(child.partIndex) === -1))
const taken = computed(() => new Set(children.value.map((child) => Number(child.partIndex))))
const open = computed(() => found.value.filter((recipe) => !taken.value.has(recipe.index)))
const all = computed(() => open.value.length > 0 && open.value.every((recipe) => picked.value.has(recipe.index)))
const count = computed(() => open.value.filter((recipe) => picked.value.has(recipe.index)).length)
// Only a Paprika file has entries that can be left out, so only its detail carries the list.
const paprika = computed(() => props.detail.skipped != null)
const skipped = computed(() => props.detail.skipped ?? [])
const title = computed(() => `This ${what.value} holds ${found.value.length === 1 ? '1 recipe' : `${found.value.length} recipes`}`)
const name = computed(() => props.detail.fileName ?? 'Pasted text')

function toggle(index: number, on: boolean) {
  const next = new Set(picked.value)
  if (on) next.add(index)
  else next.delete(index)
  picked.value = next
}

const selectAll = () => (picked.value = new Set(open.value.map((recipe) => recipe.index)))
const clear = () => (picked.value = new Set())

async function start(whole = false) {
  if (!whole && count.value === 0) return
  working.value = true
  problem.value = undefined
  try {
    const indexes = open.value.filter((recipe) => picked.value.has(recipe.index)).map((recipe) => recipe.index)
    if (whole) await chooseWholeOf(props.detail.id)
    else await chooseRecipesOf(props.detail.id, indexes)
    const made = whole ? 1 : indexes.length
    started.value = `${made === 1 ? '1 recipe was' : `${made} recipes were`} started.`
    if (!whole) picked.value = new Set()
    emit('chosen')
  } catch (error) {
    const failure = toFailure(error)
    problem.value =
      failure.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : failure.message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div data-import-choice class="max-w-3xl">
    <h1 data-page-heading tabindex="-1" class="text-title font-semibold">{{ title }}</h1>
    <p class="break-words text-ink-muted" data-import-choice-name>{{ name }}</p>
    <div class="mt-4 space-y-4">
      <div class="sr-only" role="status" aria-live="polite">{{ started }}</div>

      <section v-if="open.length > 0" aria-labelledby="found-heading" class="space-y-3">
        <h2 id="found-heading" class="sr-only">Recipes found</h2>
        <div class="flex flex-wrap items-center gap-2">
          <AppButton
            label="Import the selected recipes"
            :disabled="count === 0"
            :loading="working"
            :aria-describedby="count === 0 ? 'choose-reason' : undefined"
            data-choose
            @click="start()"
          />
          <AppButton variant="secondary" label="Select all" :disabled="all" data-select-all @click="selectAll" />
          <AppButton variant="secondary" label="Clear" :disabled="count === 0" data-clear @click="clear" />
          <DiscardImport :import-id="detail.id" state="NeedsChoice" :kind="detail.kind" :name="name" @discarded="emit('discarded')" />
        </div>
        <p v-if="count === 0" id="choose-reason" class="text-sm text-ink-muted" data-choose-reason>Tick at least one recipe to import it.</p>
        <ul class="divide-y divide-line">
          <li v-for="recipe in open" :key="recipe.index" class="relative py-1" data-found-recipe :data-index="recipe.index">
            <div class="flex min-w-0 flex-wrap items-center gap-x-3">
              <AppCheckbox
                stretch
                :model-value="picked.has(recipe.index)"
                :label="recipe.title"
                :describedby="`found-${recipe.index}-facts`"
                @update:model-value="toggle(recipe.index, $event)"
              />
              <span :id="`found-${recipe.index}-facts`" class="text-sm text-ink-muted" data-found-counts>
                {{ recipe.ingredientLines === 1 ? '1 ingredient line' : `${recipe.ingredientLines} ingredient lines` }},
                {{ recipe.steps === 1 ? '1 step' : `${recipe.steps} steps` }}
              </span>
            </div>
            <p v-if="recipe.preview.length > 0" class="truncate pl-[calc(var(--kf-check)+0.5rem)] text-sm text-ink-muted" data-found-preview>{{ recipe.preview.join(', ') }}</p>
          </li>
        </ul>
      </section>
      <section v-else>
        <DiscardImport :import-id="detail.id" state="NeedsChoice" :kind="detail.kind" :name="name" @discarded="emit('discarded')" />
      </section>

      <section v-if="skipped.length > 0" aria-labelledby="skipped-heading" class="space-y-2" data-skipped>
        <h2 id="skipped-heading" class="text-base font-semibold">Left out</h2>
        <ul class="divide-y divide-line">
          <li v-for="(entry, at) in skipped" :key="at" class="py-2 text-sm" data-skipped-entry>
            <p class="font-medium break-words">{{ entry.name }}</p>
            <p class="text-ink-muted">{{ entry.reason }}</p>
          </li>
        </ul>
      </section>

      <section v-if="!wholeChosen && !paprika" class="flex items-center gap-1" data-import-whole-section>
        <AppButton variant="secondary" label="Import it all as one recipe" :disabled="working" data-import-whole @click="start(true)" />
        <AppInfo label="About importing it all as one recipe" data-import-whole-about>
          <p>Use this if the {{ what }} is really one recipe in several parts, such as a cake and its icing.</p>
        </AppInfo>
      </section>

      <section v-if="children.length > 0" aria-labelledby="chosen-heading" class="space-y-1" data-chosen>
        <h2 id="chosen-heading" class="text-base font-semibold">Already chosen</h2>
        <ul class="divide-y divide-line">
          <li
            v-for="child in children"
            :key="child.id"
            class="grid min-h-(--kf-row) grid-cols-1 items-center gap-x-3 py-1 sm:grid-cols-[minmax(0,16rem)_minmax(0,1fr)]"
            data-chosen-recipe
            :data-import-id="child.id"
            :data-state="child.state"
          >
            <RouterLink
              :to="child.state === 'Saved' && child.recipeId ? `/recipes/${child.recipeId}` : { name: 'import', params: { importId: child.id } }"
              class="flex min-h-(--kf-hit) items-center font-medium [overflow-wrap:anywhere] underline"
              :aria-describedby="`chosen-${child.id}-status`"
              >{{ child.name }}</RouterLink
            >
            <div class="text-ink-muted">
              <p :id="`chosen-${child.id}-status`">
                {{ child.state === 'Saved' ? 'Saved as a recipe' : getStateLabel(child.state) }}
              </p>
              <p v-if="child.state === 'Failed' && child.failure" class="text-sm text-ink">{{ child.failure.message }}</p>
            </div>
          </li>
        </ul>
      </section>
    </div>
  </div>
</template>
