<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import type { RecipeListItem } from '@/api'
import { dateInWords, todayLocal } from '@/features/cookLog/cookLog'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppSheet from '@/ui/AppSheet.vue'
import { type DuplicateGroup, duplicateReasonWords, failureMessage } from './cookbookSource'
import type { DuplicatesFound } from './useCookbookRecipes'

const props = defineProps<{
  find: () => Promise<DuplicatesFound>
  /** True once the recipe is out of the cookbook; a refusal is in `problem`. */
  remove: (recipeId: string) => Promise<boolean>
  problem: string | null
}>()
const open = defineModel<boolean>('open', { default: false })

const stage = ref<'asking' | 'failed' | 'found'>('asking')
const failure = ref<string | null>(null)
const refusal = ref<string | null>(null)
const groups = ref<DuplicateGroup[]>([])
const recipes = ref(new Map<string, RecipeListItem>())
const removing = ref<string | null>(null)
const removedAny = ref(false)
const message = ref<HTMLElement | null>(null)
const root = ref<HTMLElement | null>(null)
let epoch = 0

function show(found: DuplicatesFound) {
  recipes.value = new Map(found.recipes.map((recipe) => [recipe.id, recipe]))
  groups.value = found.groups
}

async function ask() {
  const mine = ++epoch
  stage.value = 'asking'
  failure.value = null
  refusal.value = null
  removedAny.value = false
  try {
    const answer = await props.find()
    if (mine !== epoch) return
    show(answer)
    stage.value = 'found'
  } catch (error) {
    if (mine !== epoch) return
    failure.value = failureMessage(failureOf(error))
    stage.value = 'failed'
  }
}

watch(
  open,
  (now) => {
    epoch += 1
    groups.value = []
    removing.value = null
    if (now) void ask()
  },
  { immediate: true },
)

const order = () => groups.value.flatMap((group) => group.recipeIds)

const summary = computed(() => {
  const count = groups.value.length
  return count === 1 ? '1 group of recipes looks alike.' : `${count} groups of recipes look alike.`
})

const titleOf = (id: string) => recipes.value.get(id)?.title ?? ''

function datesOf(id: string) {
  const recipe = recipes.value.get(id)
  if (!recipe) return ''
  const added = `Added ${dateInWords(todayLocal(new Date(recipe.createdAt)))}`
  return recipe.lastCookedOn ? `${added} · Cooked ${dateInWords(recipe.lastCookedOn)}` : `${added} · Not cooked yet`
}

const without = (id: string) =>
  groups.value
    .map((group) => ({ ...group, recipeIds: group.recipeIds.filter((other) => other !== id) }))
    .filter((group) => group.recipeIds.length > 1)

// Recipes can be alike only through the removed one, so the server compares again.
async function foundAfter(id: string): Promise<DuplicatesFound> {
  try {
    return await props.find()
  } catch {
    return { groups: without(id), recipes: [...recipes.value.values()] }
  }
}

async function take(id: string) {
  if (removing.value !== null) return
  const mine = epoch
  const before = order()
  const at = before.indexOf(id)
  removing.value = id
  refusal.value = null
  try {
    const removed = await props.remove(id)
    if (mine !== epoch) return
    if (!removed) {
      await nextTick()
      refusal.value = props.problem
      return
    }
    const after = await foundAfter(id)
    if (mine !== epoch) return
    removedAny.value = true
    removing.value = null
    show(after)
    const left = new Set(order())
    const next = before.slice(at + 1).find((other) => left.has(other)) ?? before.slice(0, at).reverse().find((other) => left.has(other))
    await nextTick()
    const target = next ? root.value?.querySelector<HTMLElement>(`[data-duplicate-remove="${next}"]`) : message.value
    target?.focus()
  } finally {
    if (mine === epoch) removing.value = null
  }
}
</script>

<template>
  <AppSheet v-model:open="open" title="Find duplicates">
    <div ref="root">
      <p v-if="stage === 'asking'" class="text-ink-muted" role="status" data-duplicates-asking>Comparing the recipes…</p>

      <div v-else-if="stage === 'failed'" class="space-y-3" data-duplicates-failed>
        <AppAlert>{{ failure }}</AppAlert>
        <div class="flex justify-end gap-2">
          <AppButton variant="secondary" label="Cancel" @click="open = false" />
          <AppButton label="Try again" data-duplicates-retry @click="ask" />
        </div>
      </div>

      <div v-else class="space-y-4">
        <p v-if="groups.length === 0" ref="message" tabindex="-1" class="text-ink-muted outline-none" role="status" data-duplicates-none>
          {{ removedAny ? 'No duplicates left.' : 'No duplicates found.' }}
        </p>
        <template v-else>
          <p ref="message" tabindex="-1" role="status" class="outline-none" data-duplicates-summary>{{ summary }}</p>
          <p class="text-ink-muted">A recipe you remove here stays in your recipes.</p>
          <ul class="space-y-6">
            <li v-for="group in groups" :key="group.recipeIds[0]" data-duplicate-group>
              <p class="text-sm text-ink-muted" data-duplicate-reasons>{{ group.reasons.map((reason) => duplicateReasonWords[reason]).join(' · ') }}</p>
              <ul class="mt-1 space-y-3">
                <li v-for="id in group.recipeIds" :key="id" class="flex items-center justify-between gap-3" data-duplicate-recipe>
                  <div class="min-w-0">
                    <RouterLink :to="`/recipes/${id}`" class="inline-flex min-h-(--kf-hit) items-center font-semibold break-words underline">{{ titleOf(id) }}</RouterLink>
                    <p :id="`duplicate-dates-${id}`" class="text-sm text-ink-muted">{{ datesOf(id) }}</p>
                  </div>
                  <AppButton
                    variant="secondary"
                    label="Remove"
                    class="shrink-0"
                    :aria-label="`Remove ${titleOf(id)} from cookbook`"
                    :aria-describedby="`duplicate-dates-${id}`"
                    :loading="removing === id"
                    :disabled="removing !== null"
                    :data-duplicate-remove="id"
                    @click="take(id)"
                  />
                </li>
              </ul>
            </li>
          </ul>
        </template>
        <AppAlert v-if="refusal" data-duplicates-refusal>{{ refusal }}</AppAlert>
        <div class="flex justify-end">
          <AppButton label="Done" data-duplicates-done @click="open = false" />
        </div>
      </div>
    </div>
  </AppSheet>
</template>
