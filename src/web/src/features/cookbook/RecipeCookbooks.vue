<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiProblem } from '@/api'
import { toFailure } from '@/features/recipe/recipeSource'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import { useErrorToast } from '@/ui/useErrorToast'
import {
  type CookbookSummary,
  type RecipeCookbook,
  NAME_MAX_LENGTH,
  addRecipeTo,
  createNamedCookbook,
  getFailureMessage,
  loadCookbooks,
  loadCookbooksOfRecipe,
  removeRecipeFrom,
} from './cookbookSource'

const props = defineProps<{ recipeId: string; title: string; offline?: boolean }>()

const holding = ref<RecipeCookbook[]>([])
const all = ref<CookbookSummary[]>([])
const loaded = ref(false)
const open = defineModel<boolean>('open', { default: false })
const status = ref('')
const problem = ref<string | null>(null)
useErrorToast(problem)
const busy = ref<string | null>(null)
const newName = ref('')
const nameError = ref<string | undefined>()

const held = computed(() => new Set(holding.value.map((cookbook) => cookbook.id)))
const compareByName = (a: { name: string }, b: { name: string }) => a.name.localeCompare(b.name)

async function load() {
  if (props.offline) return
  try {
    const [of, every] = await Promise.all([loadCookbooksOfRecipe(props.recipeId), loadCookbooks()])
    holding.value = of
    all.value = every
    loaded.value = true
  } catch {
    // The control stays hidden when the cookbooks cannot be read.
  }
}
void load()

watch(open, (now) => {
  if (!now) return
  problem.value = null
  status.value = ''
  nameError.value = undefined
})

defineExpose({ loaded })

async function toggle(cookbook: { id: string; name: string }, on: boolean) {
  if (busy.value) return
  busy.value = cookbook.id
  problem.value = null
  try {
    if (on) {
      await addRecipeTo(cookbook.id, props.recipeId)
      holding.value = [...holding.value, { id: cookbook.id, name: cookbook.name }].sort(compareByName)
      status.value = `${props.title} added to ${cookbook.name}.`
    } else {
      await removeRecipeFrom(cookbook.id, props.recipeId)
      holding.value = holding.value.filter((c) => c.id !== cookbook.id)
      status.value = `${props.title} removed from ${cookbook.name}.`
    }
  } catch (error) {
    problem.value = `Could not change ${cookbook.name}. ${getFailureMessage(toFailure(error))}`
    status.value = ''
  } finally {
    busy.value = null
  }
}

async function create() {
  if (busy.value) return
  nameError.value = undefined
  problem.value = null
  const name = newName.value.trim().replace(/\s+/g, ' ')
  if (!name) {
    nameError.value = 'Give the cookbook a name.'
    return
  }
  if (name.length > NAME_MAX_LENGTH) {
    nameError.value = `A cookbook's name is at most ${NAME_MAX_LENGTH} characters.`
    return
  }
  busy.value = 'new'
  try {
    const made = await createNamedCookbook(name, '')
    all.value = [...all.value, made].sort(compareByName)
    newName.value = ''
    busy.value = null
    await toggle(made, true)
  } catch (error) {
    const type = error instanceof ApiProblem ? (error.type?.split(':').pop() ?? '') : ''
    const message = getFailureMessage(toFailure(error))
    if (type === 'cookbook-name-invalid' || type === 'cookbook-name-taken') nameError.value = message
    else problem.value = message
  } finally {
    if (busy.value === 'new') busy.value = null
  }
}
</script>

<template>
  <section v-if="loaded && !offline" aria-label="Cookbooks" data-recipe-cookbooks>
    <p v-if="holding.length > 0" class="mt-3 min-w-0 break-words" data-recipe-cookbook-links>
      In
      <template v-for="(cookbook, at) in holding" :key="cookbook.id">
        <RouterLink :to="`/cookbooks/${cookbook.id}`" class="inline-flex min-h-(--kf-hit) items-center [overflow-wrap:anywhere] underline" data-recipe-cookbook-link>{{ cookbook.name }}</RouterLink
        ><template v-if="at < holding.length - 1">, </template>
      </template>
    </p>
    <AppDialog v-model:open="open" title="Cookbooks">
      <div class="space-y-3" data-recipe-cookbooks-panel>
        <ul v-if="all.length > 0" class="grid">
          <li v-for="cookbook in all" :key="cookbook.id">
            <AppCheckbox
              :model-value="held.has(cookbook.id)"
              :label="cookbook.name"
              data-cookbook-tick
              @update:model-value="toggle(cookbook, $event)"
            />
          </li>
        </ul>
        <div class="flex items-end gap-2">
          <div class="min-w-0 flex-1">
            <AppField v-model="newName" label="New cookbook…" name="new-cookbook-name" autocomplete="off" :error="nameError" @keydown.enter.prevent="create" />
          </div>
          <AppButton variant="secondary" label="Create" :loading="busy === 'new'" data-cookbook-create @click="create" />
        </div>
        <p role="status" class="text-sm text-ink-muted" data-recipe-cookbooks-status>{{ status }}</p>
      </div>
      <template #actions>
        <AppButton label="Done" @click="open = false" />
      </template>
    </AppDialog>
  </section>
</template>
