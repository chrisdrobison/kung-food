<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import type { ImportDetail } from '@/api'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppInfo from '@/ui/AppInfo.vue'
import AppSidePanel from '@/ui/AppSidePanel.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import { describeImport } from './describeImport'
import { chooseRecipesOf, chooseWholeOf, describeStartFailure } from './importSource'
import { useImport } from './useImport'

const props = defineProps<{ importId: string; focusAfterClose: () => Pick<HTMLElement, 'focus'> | null | undefined }>()
const emit = defineEmits<{
  close: []
  /** One recipe is on its way, or this import no longer waits for a choice: go to it. */
  open: [importId: string]
  /** The recipes were asked for: the page hears the outcome, also once this panel is closed. */
  asked: [made: Promise<ImportDetail[]>]
}>()

const { detail, failure, phase, retry } = useImport(props.importId)
const unticked = ref<Set<number>>(new Set())
const working = ref(false)
const problem = ref<string>()
useErrorToast(problem, 'The recipes were not started')

const found = computed(() =>
  (detail.value?.found ?? []).map((recipe) => ({
    ...recipe,
    index: Number(recipe.index),
    ingredientLines: Number(recipe.ingredientLines),
    steps: Number(recipe.steps),
  })),
)
const children = computed(() => detail.value?.children ?? [])
const wholeChosen = computed(() => children.value.some((child) => Number(child.partIndex) === -1))
const taken = computed(() => new Set(children.value.map((child) => Number(child.partIndex))))
const waiting = computed(() => found.value.filter((recipe) => !taken.value.has(recipe.index)))
const picked = computed(() => waiting.value.filter((recipe) => !unticked.value.has(recipe.index)).map((recipe) => recipe.index))
const allTicked = computed(() => picked.value.length === waiting.value.length)
// Only a Paprika file has entries that can be left out, so only its detail carries the list.
const paprika = computed(() => detail.value?.skipped != null)
const skipped = computed(() => detail.value?.skipped ?? [])
const what = computed(() => (detail.value?.kind === 'File' ? 'file' : 'text'))
const announced = computed(() =>
  phase.value === 'choose' && waiting.value.length > 0
    ? `${found.value.length === 1 ? '1 recipe' : `${found.value.length} recipes`} found. Choose which to get.`
    : '',
)
const name = computed(() => (detail.value ? (detail.value.fileName ?? 'Pasted text') : undefined))
const getLabel = computed(() =>
  picked.value.length === 0 ? 'Get recipes' : picked.value.length === 1 ? 'Get 1 recipe' : `Get ${picked.value.length} recipes`,
)

const title = computed(() => {
  switch (phase.value) {
    case 'choose':
      return found.value.length === 1 ? '1 recipe found' : `${found.value.length} recipes found`
    case 'notFound':
      return 'Import not found'
    case 'unreachable':
      return 'Importing needs a connection'
    case 'error':
      return 'Could not open the import'
    default:
      return 'Opening the import…'
  }
})

watch(
  () => detail.value?.state,
  (state) => {
    if (state && state !== 'NeedsChoice') emit('open', props.importId)
  },
)

function toggle(index: number, on: boolean) {
  const next = new Set(unticked.value)
  if (on) next.delete(index)
  else next.add(index)
  unticked.value = next
}

const toggleAll = () => (unticked.value = allTicked.value ? new Set(waiting.value.map((recipe) => recipe.index)) : new Set())

async function start(whole = false) {
  if (working.value || (!whole && picked.value.length === 0)) return
  working.value = true
  problem.value = undefined
  const made = whole ? chooseWholeOf(props.importId) : chooseRecipesOf(props.importId, picked.value)
  emit('asked', made)
  // Stays on after a success: the page leaves or closes the panel.
  try {
    await made
  } catch (error) {
    problem.value = describeStartFailure(error)
    working.value = false
  }
}

defineExpose({ reload: retry })
</script>

<template>
  <AppSidePanel :open="true" :title="title" :description="name" beside :focus-after-close="focusAfterClose" @update:open="emit('close')">
    <div data-import-choice class="space-y-4">
      <p role="status" class="sr-only" data-found-count>{{ announced }}</p>
      <template v-if="phase === 'unreachable' || phase === 'error'">
        <AppAlert v-if="phase === 'error'" tone="bad">{{ failure?.message }}</AppAlert>
        <AppButton variant="secondary" label="Try again" @click="retry" />
      </template>
      <p v-else-if="phase === 'notFound'">There is no import at this address.</p>

      <template v-else-if="phase === 'choose'">
        <div v-if="waiting.length > 0">
          <AppButton variant="quiet" small :label="allTicked ? 'Untick all' : 'Tick all'" data-tick-all @click="toggleAll" />
          <ul class="mt-1 divide-y divide-line border-y border-line">
            <li v-for="recipe in waiting" :key="recipe.index" class="relative py-2" data-found-recipe :data-index="recipe.index">
              <AppCheckbox
                stretch
                :model-value="!unticked.has(recipe.index)"
                :label="recipe.title"
                :describedby="`found-${recipe.index}-facts`"
                @update:model-value="toggle(recipe.index, $event)"
              />
              <div class="-mt-1.5 pl-[calc(var(--kf-check)+0.5rem)] text-sm text-ink-muted">
                <p :id="`found-${recipe.index}-facts`" data-found-counts>
                  {{ recipe.ingredientLines === 1 ? '1 ingredient' : `${recipe.ingredientLines} ingredients` }},
                  {{ recipe.steps === 1 ? '1 step' : `${recipe.steps} steps` }}
                </p>
                <p v-if="recipe.preview.length > 0" class="truncate" data-found-preview>{{ recipe.preview.join(', ') }}</p>
              </div>
            </li>
          </ul>
        </div>
        <p v-else class="font-semibold">All recipes chosen</p>

        <div v-if="!wholeChosen && !paprika" class="flex items-center gap-1">
          <AppButton variant="quiet" class="text-primary" label="It's all one recipe" :disabled="working" data-import-whole @click="start(true)" />
          <AppInfo label="About reading it all as one recipe" data-import-whole-about>
            <p>Use this if the {{ what }} is really one recipe in several parts, such as a cake and its icing.</p>
          </AppInfo>
        </div>

        <section v-if="skipped.length > 0" aria-labelledby="skipped-heading" data-skipped>
          <h3 id="skipped-heading" class="font-sans text-sm font-semibold">Left out</h3>
          <ul class="divide-y divide-line">
            <li v-for="(entry, at) in skipped" :key="at" class="py-2 text-sm" data-skipped-entry>
              <p class="font-medium break-words">{{ entry.name }}</p>
              <p class="text-ink-muted">{{ entry.reason }}</p>
            </li>
          </ul>
        </section>

        <section v-if="children.length > 0" aria-labelledby="chosen-heading" data-chosen>
          <h3 id="chosen-heading" class="font-sans text-sm font-semibold">Already chosen</h3>
          <ul class="divide-y divide-line">
            <li v-for="child in children" :key="child.id" class="py-2" data-chosen-recipe :data-import-id="child.id" :data-state="child.state">
              <RouterLink
                :to="child.state === 'Saved' && child.recipeId ? `/recipes/${child.recipeId}` : { name: 'import', params: { importId: child.id } }"
                class="inline-flex min-h-(--kf-hit) items-center font-medium [overflow-wrap:anywhere] underline"
                :aria-describedby="`chosen-${child.id}-status`"
                >{{ child.name }}</RouterLink
              >
              <p :id="`chosen-${child.id}-status`" class="text-sm" :class="child.state === 'Failed' ? 'text-tone-bad-ink' : 'text-ink-muted'">
                {{ describeImport(child, true).status }}
              </p>
            </li>
          </ul>
        </section>
      </template>
    </div>

    <template v-if="phase === 'choose'" #foot>
      <p v-if="waiting.length > 0 && picked.length === 0" id="choose-reason" class="w-full text-sm text-ink-muted" data-choose-reason>Tick at least one recipe.</p>
      <AppButton
        v-if="waiting.length > 0"
        class="flex-1"
        :label="getLabel"
        :disabled="picked.length === 0"
        :loading="working"
        :aria-describedby="picked.length === 0 ? 'choose-reason' : undefined"
        data-choose
        @click="start()"
      />
      <AppButton variant="secondary" :label="waiting.length > 0 ? 'Cancel' : 'Close'" @click="emit('close')" />
    </template>
  </AppSidePanel>
</template>
