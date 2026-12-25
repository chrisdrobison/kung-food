<script setup lang="ts">
import { computed, ref } from 'vue'
import AppButton from '@/ui/AppButton.vue'
import AppLongRows from '@/ui/AppLongRows.vue'
import AppSearchField from '@/ui/AppSearchField.vue'
import { useRecipeList } from '../useRecipes'
import { useRecipeSearch } from '../useRecipeSearch'
import type { SubRecipe } from './recipeEditor'

const props = defineProps<{ excludeId?: string }>()
const emit = defineEmits<{ choose: [recipe: SubRecipe] }>()

const text = ref('')
const list = useRecipeList()
const search = useRecipeSearch(text)

const loaded = computed(() => (text.value ? search.results.value : list.data.value))
const shown = computed(() => (loaded.value ?? []).filter((recipe) => recipe.id !== props.excludeId))
const settled = computed(() => loaded.value !== null && !search.searching.value)
</script>

<template>
  <div class="grid gap-3" data-link-recipe>
    <AppSearchField v-model="text" label="Search recipes" name="search-recipes" @clear="text = ''" />
    <ul v-if="shown.length > 0" class="grid gap-1" data-link-recipe-results>
      <AppLongRows v-slot="{ item: recipe }" :items="shown" :label="(recipe) => recipe.title">
        <li>
          <AppButton class="w-full justify-start" variant="quiet" :label="recipe.title" data-link-recipe-row @click="emit('choose', { id: recipe.id, title: recipe.title })" />
        </li>
      </AppLongRows>
    </ul>
    <p v-else-if="settled" class="text-ink-muted" role="status" data-link-recipe-none>No recipes match.</p>
  </div>
</template>
