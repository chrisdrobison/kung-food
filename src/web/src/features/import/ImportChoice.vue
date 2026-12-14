<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import type { ImportDetail } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import DiscardImport from './DiscardImport.vue'
import { chooseRecipesOf, chooseWholeOf } from './importSource'
import { stateLabel } from './useImportQueue'

const props = defineProps<{ detail: ImportDetail }>()
const emit = defineEmits<{ chosen: []; discarded: [] }>()

const picked = ref<Set<number>>(new Set())
const working = ref(false)
const problem = ref<string>()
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
    const failure = failureOf(error)
    problem.value =
      failure.kind === 'unreachable' ? 'Importing needs a connection. Try again when you are back online.' : failure.message
  } finally {
    working.value = false
  }
}
</script>

<template>
  <div data-import-choice>
    <h1 data-page-heading tabindex="-1" class="text-2xl font-semibold">{{ title }}</h1>
    <div class="mt-2 mb-4 h-1 w-12 rounded-full bg-highlight" />
    <div class="space-y-6 sm:max-w-xl">
      <p class="break-words text-ink-muted">
        Choose the recipes to import from <span class="font-medium text-ink">{{ name }}</span
        >.
      </p>
      <div class="sr-only" role="status" aria-live="polite">{{ started }}</div>
      <AppAlert v-if="problem" title="The recipes were not started">{{ problem }}</AppAlert>

      <section v-if="open.length > 0" aria-labelledby="found-heading" class="space-y-3">
        <h2 id="found-heading" class="text-xl font-semibold">Recipes found</h2>
        <div class="flex flex-wrap gap-2">
          <AppButton variant="secondary" label="Select all" :disabled="all" data-select-all @click="selectAll" />
          <AppButton variant="secondary" label="Clear" :disabled="count === 0" data-clear @click="clear" />
        </div>
        <ul class="divide-y divide-line">
          <li v-for="recipe in open" :key="recipe.index" class="py-2" data-found-recipe :data-index="recipe.index">
            <AppCheckbox
              :model-value="picked.has(recipe.index)"
              :label="recipe.title"
              :describedby="`found-${recipe.index}-facts`"
              @update:model-value="toggle(recipe.index, $event)"
            />
            <div :id="`found-${recipe.index}-facts`" class="ml-9 min-w-0 text-sm text-ink-muted">
              <p>
                {{ recipe.ingredientLines === 1 ? '1 ingredient line' : `${recipe.ingredientLines} ingredient lines` }},
                {{ recipe.steps === 1 ? '1 step' : `${recipe.steps} steps` }}
              </p>
              <ul v-if="recipe.preview.length > 0" class="mt-1 list-inside list-disc break-words">
                <li v-for="(line, at) in recipe.preview" :key="at">{{ line }}</li>
              </ul>
            </div>
          </li>
        </ul>
        <div class="flex flex-wrap items-center gap-3">
          <AppButton
            label="Import the selected recipes"
            :disabled="count === 0"
            :loading="working"
            :aria-describedby="count === 0 ? 'choose-reason' : undefined"
            data-choose
            @click="start()"
          />
          <DiscardImport :import-id="detail.id" state="NeedsChoice" :kind="detail.kind" :name="name" @discarded="emit('discarded')" />
        </div>
        <p v-if="count === 0" id="choose-reason" class="text-sm text-ink-muted" data-choose-reason>Tick at least one recipe to import it.</p>
      </section>
      <section v-else class="space-y-3">
        <p data-all-chosen>Every recipe found has been chosen.</p>
        <DiscardImport :import-id="detail.id" state="NeedsChoice" :kind="detail.kind" :name="name" @discarded="emit('discarded')" />
      </section>

      <section v-if="skipped.length > 0" aria-labelledby="skipped-heading" class="space-y-2" data-skipped>
        <h2 id="skipped-heading" class="text-xl font-semibold">Left out</h2>
        <ul class="divide-y divide-line">
          <li v-for="(entry, at) in skipped" :key="at" class="py-2 text-sm" data-skipped-entry>
            <p class="break-words font-medium">{{ entry.name }}</p>
            <p class="text-ink-muted">{{ entry.reason }}</p>
          </li>
        </ul>
      </section>

      <section v-if="!wholeChosen && !paprika" class="space-y-2" data-import-whole-section>
        <AppButton
          variant="secondary"
          label="Import it all as one recipe"
          :disabled="working"
          aria-describedby="whole-help"
          data-import-whole
          @click="start(true)"
        />
        <p id="whole-help" class="text-sm text-ink-muted">Use this if the {{ what }} is really one recipe.</p>
      </section>

      <section v-if="children.length > 0" aria-labelledby="chosen-heading" class="space-y-2" data-chosen>
        <h2 id="chosen-heading" class="text-xl font-semibold">Already chosen</h2>
        <ul class="divide-y divide-line">
          <li
            v-for="child in children"
            :key="child.id"
            class="flex flex-wrap items-center justify-between gap-x-3 gap-y-1 py-2"
            data-chosen-recipe
            :data-import-id="child.id"
            :data-state="child.state"
          >
            <div class="min-w-0 flex-1 basis-48">
              <RouterLink
                :to="child.state === 'Saved' && child.recipeId ? `/recipes/${child.recipeId}` : { name: 'import', params: { importId: child.id } }"
                class="break-words font-medium underline"
                :aria-describedby="`chosen-${child.id}-status`"
                >{{ child.name }}</RouterLink
              >
              <p :id="`chosen-${child.id}-status`" class="text-sm text-ink-muted">
                {{ child.state === 'Saved' ? 'Saved as a recipe' : stateLabel(child.state) }}
              </p>
              <p v-if="child.state === 'Failed' && child.failure" class="text-sm">{{ child.failure.message }}</p>
            </div>
          </li>
        </ul>
      </section>
    </div>
  </div>
</template>
