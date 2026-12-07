import type { Recipe } from './recipeView'
import { sampleRecipe } from './sampleRecipe'

export const recipes: Recipe[] = [sampleRecipe]

export const findRecipe = (id: string) => recipes.find((recipe) => recipe.id === id)
