import {
  addRecipeToShoppingList,
  addShoppingItem,
  clearCheckedShoppingItems,
  deleteShoppingItem,
  getShoppingList,
  removeRecipeFromShoppingList,
  setShoppingItemChecked,
  type Fraction,
  type ShoppingListDetail,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { failureOf } from '@/features/recipe/recipeSource'

export const needsConnection = 'The shopping list needs a connection.'

export async function loadShoppingList(): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await getShoppingList({ path: { householdId } })).data
}

export async function putRecipeOnList(recipeId: string, scale: Fraction, leftOut: string[]): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addRecipeToShoppingList({ path: { householdId, recipeId }, body: { scale, leftOut } })).data
}

export async function takeRecipeOffList(recipeId: string): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await removeRecipeFromShoppingList({ path: { householdId, recipeId } })).data
}

export async function addByHand(text: string): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addShoppingItem({ path: { householdId }, body: { text } })).data
}

export async function setChecked(itemId: string, checked: boolean): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await setShoppingItemChecked({ path: { householdId, itemId }, body: { checked } })).data
}

export async function removeItem(itemId: string): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await deleteShoppingItem({ path: { householdId, itemId } })).data
}

export async function clearChecked(): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await clearCheckedShoppingItems({ path: { householdId } })).data
}

export const failureMessage = (error: unknown) => {
  const failure = failureOf(error)
  return failure.kind === 'unreachable' ? needsConnection : failure.message
}
