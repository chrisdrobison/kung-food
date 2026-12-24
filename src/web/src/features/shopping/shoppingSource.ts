import {
  ApiProblem,
  addRecipeToShoppingList,
  addShoppingItem,
  changeShoppingItemAmount,
  clearCheckedShoppingItems,
  deleteShoppingItem,
  getShoppingList,
  removeRecipeFromShoppingList,
  setShoppingItemChecked,
  type Fraction,
  type ShoppingListDetail,
} from '@/api'
import { useHouseholdStore } from '@/features/household/useHouseholdStore'
import { toFailure } from '@/features/recipe/recipeSource'
import type { TypedAmount } from './shoppingAmountText'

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

export async function addByHand(text: string, id?: string): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await addShoppingItem({ path: { householdId }, body: { text, id } })).data
}

export async function setChecked(itemId: string, checked: boolean): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await setShoppingItemChecked({ path: { householdId, itemId }, body: { checked } })).data
}

export async function changeAmount(itemId: string, amount: TypedAmount | null): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await changeShoppingItemAmount({ path: { householdId, itemId }, body: amount ?? {} })).data
}

export async function removeItem(itemId: string): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await deleteShoppingItem({ path: { householdId, itemId } })).data
}

export async function clearChecked(): Promise<ShoppingListDetail> {
  const householdId = await useHouseholdStore().resolve()
  return (await clearCheckedShoppingItems({ path: { householdId } })).data
}

/** The server could not be reached, or failed itself: the change may be sent again later. */
export const mayRetry = (error: unknown) => !(error instanceof ApiProblem) || error.status >= 500

/** The server says the item is not on the list: a tick or delete of it is already as good as done. */
export const isGone = (error: unknown) =>
  error instanceof ApiProblem && error.status === 404 && error.type === 'urn:kungfood:problem:no-such-shopping-item'

export const getFailureMessage = (error: unknown) => {
  const failure = toFailure(error)
  return failure.kind === 'unreachable' ? needsConnection : failure.message
}
