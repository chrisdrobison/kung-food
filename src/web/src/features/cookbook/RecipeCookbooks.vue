<script setup lang="ts">
import { computed, ref } from 'vue'
import { RouterLink } from 'vue-router'
import { ApiProblem } from '@/api'
import { failureOf } from '@/features/recipe/recipeSource'
import AppAlert from '@/ui/AppAlert.vue'
import AppButton from '@/ui/AppButton.vue'
import AppCheckbox from '@/ui/AppCheckbox.vue'
import AppDialog from '@/ui/AppDialog.vue'
import AppField from '@/ui/AppField.vue'
import {
  type CookbookSummary,
  type RecipeCookbook,
  NAME_MAX_LENGTH,
  addRecipeTo,
  createCookbookOf,
  failureMessage,
  loadCookbooks,
  loadCookbooksOfRecipe,
  removeRecipeFrom,
} from './cookbookSource'

const props = defineProps<{ recipeId: string; title: string; offline?: boolean }>()

const holding = ref<RecipeCookbook[]>([])
const all = ref<CookbookSummary[]>([])
const loaded = ref(false)
const open = ref(false)
const status = ref('')
const problem = ref<string | null>(null)
const busy = ref<string | null>(null)
const newName = ref('')
const nameError = ref<string | undefined>()

const held = computed(() => new Set(holding.value.map((cookbook) => cookbook.id)))
const byName = (a: { name: string }, b: { name: string }) => a.name.localeCompare(b.name)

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

function ask() {
  problem.value = null
  status.value = ''
  nameError.value = undefined
  open.value = true
}

async function toggle(cookbook: { id: string; name: string }, on: boolean) {
  if (busy.value) return
  busy.value = cookbook.id
  problem.value = null
  try {
    if (on) {
      await addRecipeTo(cookbook.id, props.recipeId)
      holding.value = [...holding.value, { id: cookbook.id, name: cookbook.name }].sort(byName)
      status.value = `${props.title} added to ${cookbook.name}.`
    } else {
      await removeRecipeFrom(cookbook.id, props.recipeId)
      holding.value = holding.value.filter((c) => c.id !== cookbook.id)
      status.value = `${props.title} removed from ${cookbook.name}.`
    }
  } catch (error) {
    problem.value = `Could not change ${cookbook.name}. ${failureMessage(failureOf(error))}`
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
    const made = await createCookbookOf(name, '')
    all.value = [...all.value, made].sort(byName)
    newName.value = ''
    busy.value = null
    await toggle(made, true)
  } catch (error) {
    const type = error instanceof ApiProblem ? (error.type?.split(':').pop() ?? '') : ''
    const message = failureMessage(failureOf(error))
    if (type === 'cookbook-name-invalid' || type === 'cookbook-name-taken') nameError.value = message
    else problem.value = message
  } finally {
    if (busy.value === 'new') busy.value = null
  }
}
</script>

<template>
  <section v-if="loaded && !offline" class="mt-3" aria-label="Cookbooks" data-recipe-cookbooks>
    <div class="flex flex-wrap items-center gap-x-3 gap-y-1">
      <p v-if="holding.length > 0" class="min-w-0 break-words" data-recipe-cookbook-links>
        In
        <template v-for="(cookbook, at) in holding" :key="cookbook.id">
          <RouterLink :to="`/cookbooks/${cookbook.id}`" class="underline" data-recipe-cookbook-link>{{ cookbook.name }}</RouterLink
          ><template v-if="at < holding.length - 1">, </template>
        </template>
      </p>
      <p v-else class="text-ink-muted" data-recipe-cookbook-none>Not in a cookbook yet.</p>
      <AppButton variant="quiet" label="Cookbooks" data-recipe-cookbooks-open @click="ask" />
    </div>
    <AppDialog v-model:open="open" title="Cookbooks" :description="`Choose the cookbooks that hold ${title}.`">
      <div class="space-y-3" data-recipe-cookbooks-panel>
        <p v-if="all.length === 0" class="text-ink-muted">You have no cookbooks yet. Make the first below.</p>
        <ul v-else class="grid">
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
        <AppAlert v-if="problem">{{ problem }}</AppAlert>
      </div>
      <template #actions>
        <AppButton label="Done" @click="open = false" />
      </template>
    </AppDialog>
  </section>
</template>
