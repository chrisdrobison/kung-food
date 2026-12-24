/** Where closing cook mode leads: back to Tonight or the plan when it was opened from there, otherwise the recipe. */
export const chooseCloseAddress = (back: unknown, recipePath: string): string =>
  typeof back === 'string' && /^\/(plan)?($|\?)/.test(back) ? back : recipePath
