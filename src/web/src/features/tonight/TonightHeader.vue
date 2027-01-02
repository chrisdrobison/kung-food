<script setup lang="ts">
import { computed } from 'vue'
import { RouterLink } from 'vue-router'
import type { PlannedEaterDetail, PlannedMealDetail, ProposedRecipeDetail, RecipeDetail, RecipePantryFitDetail } from '@/api'
import { formatScaleText } from '@/features/cookLog/cookLog'
import { buildCookAddress } from '@/features/planning/cookAddress'
import PlannedMealConflicts from '@/features/planning/PlannedMealConflicts.vue'
import { getMealName } from '@/features/planning/plannedMeals'
import { formatDayInWords, formatWeekday } from '@/shared/weekDates'
import RecipePicture from '@/features/recipe/photo/RecipePicture.vue'
import { recipeFromApi } from '@/features/recipe/recipeFromApi'
import { parseScale } from '@/features/recipe/recipeModel'
import { formatFactor, listTimeFacts } from '@/features/recipe/scale/servings'
import { formatMinutes } from '@/shared/formatMinutes'
import AppAvatar from '@/ui/AppAvatar.vue'
import AppButton from '@/ui/AppButton.vue'
import AppIcon from '@/ui/AppIcon.vue'
import { describeEaters, describePantryFit } from './tonight'

const props = defineProps<{
  today: string
  meal: PlannedMealDetail | undefined
  week: string
  eaters: PlannedEaterDetail[]
  fit: RecipePantryFitDetail | null
  mayHaveSteps: boolean
  suggested: ProposedRecipeDetail | null
  suggestedRecipe: RecipeDetail | null
  noRecipes: boolean
  offline: boolean
  working: boolean
  phone: boolean
  readTone: (eaterId: string) => number
}>()
const emit = defineEmits<{ swap: []; plan: []; another: []; choose: [] }>()

const name = computed(() => (props.meal ? getMealName(props.meal) : 'Nothing planned'))
const isRecipe = computed(() => props.meal?.kind === 'Recipe' && !props.meal.recipeGone)
const answered = computed(() => (props.meal?.outcome.kind === 'Cooked' ? 'Cooked.' : props.meal?.outcome.kind === 'Skipped' ? 'Not cooked.' : null))
const startable = computed(() => isRecipe.value && !answered.value && props.mayHaveSteps)
const swappable = computed(() => !!props.meal && props.meal.outcome.kind !== 'Cooked')
const recipePath = computed(() => (props.meal?.recipeId && !props.meal.recipeGone ? `/recipes/${props.meal.recipeId}` : null))
const sourceWords = computed(() => (props.meal?.kind === 'Leftovers' && props.meal.sourceDay ? `Cooked on ${formatWeekday(props.meal.sourceDay)}` : null))
const time = computed(() => (isRecipe.value && props.meal?.totalMinutes != null ? formatMinutes(Number(props.meal.totalMinutes)) : null))
const scale = computed(() => {
  const text = props.meal && isRecipe.value ? formatScaleText(props.meal.scale) : '1'
  return text === '1' ? null : formatFactor(parseScale(text))
})
/** A phone says who eats only when it is not everyone. */
const eating = computed(() => (props.meal && props.meal.kind !== 'EatingOut' && !(props.phone && props.meal.everyone) ? describeEaters(props.meal, props.eaters) : null))
const eatingPeople = computed(() => props.eaters.filter((eater) => props.meal?.eaterIds.includes(eater.id)))
const pantry = computed(() => (isRecipe.value && !answered.value ? describePantryFit(props.fit) : null))
const phoneFacts = computed(() => [time.value, scale.value, eating.value].filter(Boolean).map((fact) => `${fact}. `).join(''))

const separate = (at: number) => {
  const { toBuy, more } = pantry.value!
  if (at === toBuy.length - 1) return more > 0 ? ` and ${more} more.` : '.'
  return at === toBuy.length - 2 && more === 0 ? ' and ' : ', '
}

const suggestedWords = computed(() => {
  if (!props.suggested) return ''
  const recipe = props.suggestedRecipe?.id === props.suggested.recipeId ? props.suggestedRecipe : null
  const total = recipe ? listTimeFacts(recipeFromApi(recipe)).find((fact) => fact.key === 'total') : undefined
  return [total && formatMinutes(total.minutes), ...props.suggested.reasons].filter(Boolean).map((part) => `${part}.`).join(' ')
})

const picture = computed(() => {
  if (props.meal) {
    const { recipeId, photo } = props.meal
    return recipeId && !props.meal.recipeGone ? { recipeId, title: props.meal.title ?? '', photo } : null
  }
  const recipe = props.suggestedRecipe
  return recipe && recipe.id === props.suggested?.recipeId ? { recipeId: recipe.id, title: recipe.title, photo: recipe.photo } : null
})

const titleSize = computed(() =>
  name.value.length > 40 ? 'text-[1.875rem] lg:text-[2.25rem] xl:text-[3rem]' : 'text-[2.625rem] lg:text-[3rem] xl:text-[4.25rem]',
)
</script>

<template>
  <header :class="picture ? 'lg:grid lg:grid-cols-2 lg:bg-tint' : 'lg:bg-tint'" data-tonight-header>
    <div v-if="picture" class="relative h-79.5 lg:order-2 lg:h-auto lg:min-h-110">
      <RecipePicture :key="`${picture.recipeId}-${picture.photo?.version ?? ''}`" class="absolute inset-0" :recipe-id="picture.recipeId" :title="picture.title" :photo="picture.photo" />
      <!-- The phone's drawing has no "See the recipe" beside Start cooking, so the picture leads there. -->
      <RouterLink v-if="phone && startable && recipePath" :to="recipePath" class="absolute inset-0" aria-label="See the recipe" data-tonight-see />
    </div>
    <div class="flex min-w-0 flex-col justify-center gap-3.5 px-5 pt-5.5 pb-4 sm:gap-5 sm:px-6 lg:order-1 lg:py-10 lg:pr-9 lg:pl-10" :class="picture ? '' : 'max-lg:pt-20'">
      <p v-if="offline" class="text-sm text-ink-muted" data-tonight-offline>Offline: the plan as last read on this device.</p>
      <p class="font-semibold text-cook-text">Tonight, {{ formatDayInWords(today) }}</p>
      <h1 tabindex="-1" class="leading-[0.98]! font-extrabold tracking-[-0.025em] break-words outline-none" :class="titleSize">{{ name }}</h1>

      <template v-if="meal">
        <p v-if="sourceWords">{{ sourceWords }}</p>
        <p v-if="meal.recipeGone">This recipe was deleted.</p>
        <div v-if="!phone && (time || scale || eating)" class="flex flex-wrap items-center gap-x-5 gap-y-2">
          <span v-if="time" class="inline-flex items-center gap-1.5"><AppIcon name="lucide:clock" class="size-4.5" aria-hidden="true" />{{ time }}</span>
          <span v-if="scale">{{ scale }}</span>
          <span v-if="eating" class="inline-flex items-center gap-2">
            <span class="inline-flex" aria-hidden="true">
              <AppAvatar v-for="person in eatingPeople" :key="person.id" small class="size-6.5! text-[0.6875rem]! not-first:-ml-1.5" :name="person.name" :tone="readTone(person.id)" />
            </span>
            {{ eating }}
          </span>
        </div>
        <p v-if="meal.note" class="max-w-[26em] break-words">{{ meal.note }}</p>
        <PlannedMealConflicts :name="name" :conflicts="meal.foodConflicts" />
        <p v-if="(phone && phoneFacts) || answered || pantry" class="max-w-[26em] break-words sm:text-[1.0625rem]">
          <template v-if="phone">{{ phoneFacts }}</template>
          <template v-if="answered">{{ answered }}</template>
          <span v-else-if="pantry" data-pantry-words>
            <template v-if="!phone || pantry.toBuy.length === 0">{{ pantry.lead }}{{ ' ' }}</template>
            <template v-if="pantry.toBuy.length > 0">Still to buy: <template v-for="(food, at) in pantry.toBuy" :key="food"><strong class="font-semibold">{{ food }}</strong>{{ separate(at) }}</template>{{ ' ' }}</template>
            <template v-for="words in pantry.rest" :key="words">{{ words }}{{ ' ' }}</template>
          </span>
        </p>
      </template>
      <template v-else-if="suggested">
        <p class="break-words sm:text-[1.0625rem]">How about <strong class="font-semibold">{{ suggested.title }}</strong>?</p>
        <p v-if="suggestedWords" class="break-words text-ink-muted">{{ suggestedWords }}</p>
      </template>
      <p v-else-if="noRecipes">There are no recipes to plan yet.</p>

      <div class="flex flex-wrap gap-2.5 [--kf-control:3.375rem] [--kf-px:1.125rem] sm:[--kf-control:3.25rem]" data-tonight-actions>
        <template v-if="meal">
          <AppButton v-if="startable" variant="cook" class="text-[1.0625rem]! max-sm:flex-1 sm:px-6!" label="Start cooking" icon="lucide:flame" :to="buildCookAddress(meal.recipeId!, meal.scale, week, meal.id)" data-tonight-start />
          <AppButton v-if="recipePath && !(phone && startable)" variant="secondary" label="See the recipe" :to="recipePath" data-tonight-see />
          <AppButton v-if="swappable" :variant="phone ? 'secondary' : 'quiet'" :class="phone ? '' : 'text-primary'" label="Swap" :disabled="offline || working" data-tonight-swap @click="emit('swap')" />
        </template>
        <AppButton v-else-if="noRecipes" label="Go to recipes" to="/recipes" data-go-to-recipes />
        <template v-else-if="suggested">
          <AppButton label="Plan it" :disabled="working" data-suggestion-plan @click="emit('plan')" />
          <AppButton variant="secondary" label="Another" :disabled="working" data-suggestion-another @click="emit('another')" />
          <AppButton variant="quiet" class="text-primary" label="Choose a dinner" :disabled="working" data-choose-dinner @click="emit('choose')" />
        </template>
        <AppButton v-else label="Choose a dinner" :disabled="offline || working" data-choose-dinner @click="emit('choose')" />
      </div>
    </div>
  </header>
</template>
