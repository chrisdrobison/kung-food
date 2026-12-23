# Design

The drawings for the new look of the web app. [Plan 12](../plans/12-design-upgrade.md) says what they mean, what is new behaviour and the order of the work; the issue you are on says which drawings it builds.

## How to use a drawing

- `pictures/<Name>.png` is what the screen looks like. Look at it first.
- `boards/<Name>.html` is the same drawing as a plain page with no script. Read it for exact words, sizes, colours and spacing, or open it in a browser. It shows one state; buttons do nothing.
- `art/` holds the nine drawn dishes the pictures use.

A drawing is a target for the look and the words, not code to copy: build with the `ui/` wrappers and the tokens in `theme.css`. Every name, recipe and address in them is invented.

A drawing is not changed after its screen is built. Where the app differs on purpose, the slice's ADR says so.

The working copy, where the buttons work, is [a canvas private to the owner's account](https://claude.ai/artifact/PThQ5mtHjRfYDUTUzS11WL). It uses the same names. A new drawing made there is exported here before a slice builds it.

## Tonight

| Drawing | Shows |
|---|---|
| [MTonight](pictures/MTonight.png) ([page](boards/MTonight.html)) | Tonight |
| [MTonightPhone](pictures/MTonightPhone.png) ([page](boards/MTonightPhone.html)) | Tonight, phone |
| [MHowPhone](pictures/MHowPhone.png) ([page](boards/MHowPhone.html)) | The day after a planned dinner, phone |
| [DTonight](pictures/DTonight.png) ([page](boards/DTonight.html)) | Tonight, dark |
| [DTonightPhone](pictures/DTonightPhone.png) ([page](boards/DTonightPhone.html)) | Tonight, phone, dark |
| [DHowPhone](pictures/DHowPhone.png) ([page](boards/DHowPhone.html)) | The day after a planned dinner, phone, dark |

## Recipes list

| Drawing | Shows |
|---|---|
| [MRecipes](pictures/MRecipes.png) ([page](boards/MRecipes.html)) | Recipes |
| [MFilters](pictures/MFilters.png) ([page](boards/MFilters.html)) | Filter while the recipes narrow down |
| [MRecipesPhone](pictures/MRecipesPhone.png) ([page](boards/MRecipesPhone.html)) | Find any recipe, phone |
| [MFilterPhone](pictures/MFilterPhone.png) ([page](boards/MFilterPhone.html)) | Filters, phone |
| [DRecipes](pictures/DRecipes.png) ([page](boards/DRecipes.html)) | Recipes, dark |
| [DRecipesPhone](pictures/DRecipesPhone.png) ([page](boards/DRecipesPhone.html)) | Find any recipe, phone, dark |

## A recipe and its cook history

| Drawing | Shows |
|---|---|
| [MRecipe](pictures/MRecipe.png) ([page](boards/MRecipe.html)) | A recipe |
| [MRecipeOpen](pictures/MRecipeOpen.png) ([page](boards/MRecipeOpen.html)) | On a computer: the history opens beside the recipe |
| [MRecipePhone](pictures/MRecipePhone.png) ([page](boards/MRecipePhone.html)) | See what everyone thought, phone |
| [MHistoryPhone](pictures/MHistoryPhone.png) ([page](boards/MHistoryPhone.html)) | Every time you cooked it, phone |
| [MCookedPhone](pictures/MCookedPhone.png) ([page](boards/MCookedPhone.html)) | Add a cook you never planned, phone |
| [DRecipe](pictures/DRecipe.png) ([page](boards/DRecipe.html)) | A recipe, dark |
| [DRecipePhone](pictures/DRecipePhone.png) ([page](boards/DRecipePhone.html)) | See what everyone thought, phone, dark |
| [DHistoryPhone](pictures/DHistoryPhone.png) ([page](boards/DHistoryPhone.html)) | Every time you cooked it, phone, dark |
| [DCookedPhone](pictures/DCookedPhone.png) ([page](boards/DCookedPhone.html)) | Add a cook you never planned, phone, dark |

## Recipe editor

| Drawing | Shows |
|---|---|
| [MEdit](pictures/MEdit.png) ([page](boards/MEdit.html)) | It looks like the recipe |
| [MEditLine](pictures/MEditLine.png) ([page](boards/MEditLine.html)) | An ingredient open |
| [MEditStep](pictures/MEditStep.png) ([page](boards/MEditStep.html)) | A step open |
| [MEditNew](pictures/MEditNew.png) ([page](boards/MEditNew.html)) | A new recipe |
| [MEditCheck](pictures/MEditCheck.png) ([page](boards/MEditCheck.html)) | Read from a photo of a card |
| [MEditPhone](pictures/MEditPhone.png) ([page](boards/MEditPhone.html)) | Edit, phone |
| [MEditLinePhone](pictures/MEditLinePhone.png) ([page](boards/MEditLinePhone.html)) | An ingredient open, phone |
| [MEditStepPhone](pictures/MEditStepPhone.png) ([page](boards/MEditStepPhone.html)) | A step open, phone |
| [MEditNewPhone](pictures/MEditNewPhone.png) ([page](boards/MEditNewPhone.html)) | A new recipe, phone |
| [MEditCheckPhone](pictures/MEditCheckPhone.png) ([page](boards/MEditCheckPhone.html)) | Read from a photo, phone |
| [DEdit](pictures/DEdit.png) ([page](boards/DEdit.html)) | It looks like the recipe, dark |
| [DEditLine](pictures/DEditLine.png) ([page](boards/DEditLine.html)) | An ingredient open, dark |
| [DEditNew](pictures/DEditNew.png) ([page](boards/DEditNew.html)) | A new recipe, dark |
| [DEditPhone](pictures/DEditPhone.png) ([page](boards/DEditPhone.html)) | Edit, phone, dark |
| [DEditLinePhone](pictures/DEditLinePhone.png) ([page](boards/DEditLinePhone.html)) | An ingredient open, phone, dark |
| [DEditNewPhone](pictures/DEditNewPhone.png) ([page](boards/DEditNewPhone.html)) | A new recipe, phone, dark |

## Cook mode

| Drawing | Shows |
|---|---|
| [CookPhone](pictures/CookPhone.png) ([page](boards/CookPhone.html)) | Get ready, phone |
| [CookStepPhone](pictures/CookStepPhone.png) ([page](boards/CookStepPhone.html)) | A step, with the rice on, phone |
| [CookTimerPhone](pictures/CookTimerPhone.png) ([page](boards/CookTimerPhone.html)) | A timer running, phone |
| [CookDonePhone](pictures/CookDonePhone.png) ([page](boards/CookDonePhone.html)) | The rice is done, phone |
| [CookHowPhone](pictures/CookHowPhone.png) ([page](boards/CookHowPhone.html)) | How was it?, phone |
| [CookLeftPhone](pictures/CookLeftPhone.png) ([page](boards/CookLeftPhone.html)) | What is left?, phone |
| [CookSoupPhone](pictures/CookSoupPhone.png) ([page](boards/CookSoupPhone.html)) | The soup, with last time’s note, phone |
| [Cook](pictures/Cook.png) ([page](boards/Cook.html)) | Get ready |
| [CookStep](pictures/CookStep.png) ([page](boards/CookStep.html)) | A step |
| [CookTablet](pictures/CookTablet.png) ([page](boards/CookTablet.html)) | A tablet on the counter |
| [CookHow](pictures/CookHow.png) ([page](boards/CookHow.html)) | How was it? |
| [CookSoup](pictures/CookSoup.png) ([page](boards/CookSoup.html)) | The soup, from its recipe |

## Week plan

| Drawing | Shows |
|---|---|
| [MPlan](pictures/MPlan.png) ([page](boards/MPlan.html)) | The week |
| [MPlanSuggest](pictures/MPlanSuggest.png) ([page](boards/MPlanSuggest.html)) | Suggest a dinner, with the week beside it |
| [MPlanDinner](pictures/MPlanDinner.png) ([page](boards/MPlanDinner.html)) | Click a dinner to open it |
| [MPlanShop](pictures/MPlanShop.png) ([page](boards/MPlanShop.html)) | Choose what the week needs |
| [MPlanPhone](pictures/MPlanPhone.png) ([page](boards/MPlanPhone.html)) | The week, phone |
| [MSuggestPhone](pictures/MSuggestPhone.png) ([page](boards/MSuggestPhone.html)) | Suggest, phone |
| [MDinnerPhone](pictures/MDinnerPhone.png) ([page](boards/MDinnerPhone.html)) | A dinner, phone |
| [MShopWeekPhone](pictures/MShopWeekPhone.png) ([page](boards/MShopWeekPhone.html)) | The week’s shopping, phone |
| [DPlan](pictures/DPlan.png) ([page](boards/DPlan.html)) | The week, dark |
| [DPlanDinner](pictures/DPlanDinner.png) ([page](boards/DPlanDinner.html)) | Click a dinner to open it, dark |
| [DPlanPhone](pictures/DPlanPhone.png) ([page](boards/DPlanPhone.html)) | The week, phone, dark |

## Shopping list

| Drawing | Shows |
|---|---|
| [MShop](pictures/MShop.png) ([page](boards/MShop.html)) | By type |
| [MShopDinner](pictures/MShopDinner.png) ([page](boards/MShopDinner.html)) | By dinner |
| [MShopItem](pictures/MShopItem.png) ([page](boards/MShopItem.html)) | One item |
| [MShopAway](pictures/MShopAway.png) ([page](boards/MShopAway.html)) | Put it away |
| [MShopOffPhone](pictures/MShopOffPhone.png) ([page](boards/MShopOffPhone.html)) | In the shop, no signal, phone |
| [MShopItemPhone](pictures/MShopItemPhone.png) ([page](boards/MShopItemPhone.html)) | One item, phone |
| [MShopCartPhone](pictures/MShopCartPhone.png) ([page](boards/MShopCartPhone.html)) | What is in the cart, phone |
| [MShopEndPhone](pictures/MShopEndPhone.png) ([page](boards/MShopEndPhone.html)) | All done, phone |
| [MShopAwayPhone](pictures/MShopAwayPhone.png) ([page](boards/MShopAwayPhone.html)) | Put it away, phone |
| [DShop](pictures/DShop.png) ([page](boards/DShop.html)) | By type, dark |
| [DShopDinner](pictures/DShopDinner.png) ([page](boards/DShopDinner.html)) | By dinner, dark |
| [MShopPhone](pictures/MShopPhone.png) ([page](boards/MShopPhone.html)) | Shopping, phone |
| [DShopPhone](pictures/DShopPhone.png) ([page](boards/DShopPhone.html)) | Shopping, phone, dark |

## Pantry

| Drawing | Shows |
|---|---|
| [MPantry](pictures/MPantry.png) ([page](boards/MPantry.html)) | Pantry |
| [MPantryFood](pictures/MPantryFood.png) ([page](boards/MPantryFood.html)) | Click a food to open it |
| [MPantryPhone](pictures/MPantryPhone.png) ([page](boards/MPantryPhone.html)) | Pantry, phone |
| [MFoodPhone](pictures/MFoodPhone.png) ([page](boards/MFoodPhone.html)) | A food, phone |
| [DPantry](pictures/DPantry.png) ([page](boards/DPantry.html)) | Pantry, dark |
| [DPantryPhone](pictures/DPantryPhone.png) ([page](boards/DPantryPhone.html)) | Pantry, phone, dark |

## Recipe import

| Drawing | Shows |
|---|---|
| [MImport](pictures/MImport.png) ([page](boards/MImport.html)) | One box for everything |
| [MImportLink](pictures/MImportLink.png) ([page](boards/MImportLink.html)) | A link pasted |
| [MImportPick](pictures/MImportPick.png) ([page](boards/MImportPick.html)) | A file with three recipes |
| [MImportButton](pictures/MImportButton.png) ([page](boards/MImportButton.html)) | For sites that block us |
| [MEditWeb](pictures/MEditWeb.png) ([page](boards/MEditWeb.html)) | Check it before it is saved |
| [MImportPhone](pictures/MImportPhone.png) ([page](boards/MImportPhone.html)) | Bring in a recipe, phone |
| [MImportLinkPhone](pictures/MImportLinkPhone.png) ([page](boards/MImportLinkPhone.html)) | A link pasted, phone |
| [MImportPickPhone](pictures/MImportPickPhone.png) ([page](boards/MImportPickPhone.html)) | A file with three recipes, phone |
| [MEditWebPhone](pictures/MEditWebPhone.png) ([page](boards/MEditWebPhone.html)) | Check it, phone |
| [DImport](pictures/DImport.png) ([page](boards/DImport.html)) | One box for everything, dark |
| [DEditWeb](pictures/DEditWeb.png) ([page](boards/DEditWeb.html)) | Check it, dark |
| [DImportPhone](pictures/DImportPhone.png) ([page](boards/DImportPhone.html)) | Bring in a recipe, phone, dark |

## Cookbooks

| Drawing | Shows |
|---|---|
| [MBooks](pictures/MBooks.png) ([page](boards/MBooks.html)) | The shelf |
| [MBook](pictures/MBook.png) ([page](boards/MBook.html)) | Inside one |
| [MBookAdd](pictures/MBookAdd.png) ([page](boards/MBookAdd.html)) | Add recipes |
| [MBookMove](pictures/MBookMove.png) ([page](boards/MBookMove.html)) | Move a recipe |
| [MBookShare](pictures/MBookShare.png) ([page](boards/MBookShare.html)) | Share it |
| [MBookSort](pictures/MBookSort.png) ([page](boards/MBookSort.html)) | Suggested sections |
| [MBooksPhone](pictures/MBooksPhone.png) ([page](boards/MBooksPhone.html)) | The shelf, phone |
| [MBookPhone](pictures/MBookPhone.png) ([page](boards/MBookPhone.html)) | Inside one, phone |
| [MBookAddPhone](pictures/MBookAddPhone.png) ([page](boards/MBookAddPhone.html)) | Add recipes, phone |
| [MBookMovePhone](pictures/MBookMovePhone.png) ([page](boards/MBookMovePhone.html)) | Move a recipe, phone |
| [MBookSharePhone](pictures/MBookSharePhone.png) ([page](boards/MBookSharePhone.html)) | Share it, phone |
| [DBooks](pictures/DBooks.png) ([page](boards/DBooks.html)) | The shelf, dark |
| [DBook](pictures/DBook.png) ([page](boards/DBook.html)) | Inside one, dark |
| [DBooksPhone](pictures/DBooksPhone.png) ([page](boards/DBooksPhone.html)) | The shelf, phone, dark |

## Shared cookbook and public page

| Drawing | Shows |
|---|---|
| [MShared](pictures/MShared.png) ([page](boards/MShared.html)) | From another household |
| [MSharedNews](pictures/MSharedNews.png) ([page](boards/MSharedNews.html)) | What’s new |
| [MSharedRecipe](pictures/MSharedRecipe.png) ([page](boards/MSharedRecipe.html)) | One of their recipes |
| [MSharedTalk](pictures/MSharedTalk.png) ([page](boards/MSharedTalk.html)) | Comments |
| [MSharedEdit](pictures/MSharedEdit.png) ([page](boards/MSharedEdit.html)) | If they let you edit |
| [MSharedJoin](pictures/MSharedJoin.png) ([page](boards/MSharedJoin.html)) | Someone sent you a cookbook |
| [MPublic](pictures/MPublic.png) ([page](boards/MPublic.html)) | Public page |
| [MPublicRecipe](pictures/MPublicRecipe.png) ([page](boards/MPublicRecipe.html)) | Public recipe |
| [MSharedPhone](pictures/MSharedPhone.png) ([page](boards/MSharedPhone.html)) | From another household, phone |
| [MSharedNewsPhone](pictures/MSharedNewsPhone.png) ([page](boards/MSharedNewsPhone.html)) | What’s new, phone |
| [MSharedRecipePhone](pictures/MSharedRecipePhone.png) ([page](boards/MSharedRecipePhone.html)) | One recipe, phone |
| [MSharedTalkPhone](pictures/MSharedTalkPhone.png) ([page](boards/MSharedTalkPhone.html)) | Comments, phone |
| [MSharedJoinPhone](pictures/MSharedJoinPhone.png) ([page](boards/MSharedJoinPhone.html)) | Someone sent you one, phone |
| [MPublicPhone](pictures/MPublicPhone.png) ([page](boards/MPublicPhone.html)) | Public page, phone |
| [DShared](pictures/DShared.png) ([page](boards/DShared.html)) | From another household, dark |
| [DSharedTalk](pictures/DSharedTalk.png) ([page](boards/DSharedTalk.html)) | Comments, dark |

## Menus

| Drawing | Shows |
|---|---|
| [MMenus](pictures/MMenus.png) ([page](boards/MMenus.html)) | Coming up and past |
| [MMenu](pictures/MMenu.png) ([page](boards/MMenu.html)) | One menu |
| [MMenuDish](pictures/MMenuDish.png) ([page](boards/MMenuDish.html)) | Make a dish ahead |
| [MMenuNow](pictures/MMenuNow.png) ([page](boards/MMenuNow.html)) | On the day |
| [MMenuNew](pictures/MMenuNew.png) ([page](boards/MMenuNew.html)) | New menu |
| [MMenuPast](pictures/MMenuPast.png) ([page](boards/MMenuPast.html)) | A dish with no times |
| [MMenusPhone](pictures/MMenusPhone.png) ([page](boards/MMenusPhone.html)) | Coming up, phone |
| [MMenuPhone](pictures/MMenuPhone.png) ([page](boards/MMenuPhone.html)) | One menu, phone |
| [MMenuNowPhone](pictures/MMenuNowPhone.png) ([page](boards/MMenuNowPhone.html)) | On the day, phone |
| [MMenuDishPhone](pictures/MMenuDishPhone.png) ([page](boards/MMenuDishPhone.html)) | Make a dish ahead, phone |
| [MMenuNewPhone](pictures/MMenuNewPhone.png) ([page](boards/MMenuNewPhone.html)) | New menu, phone |
| [DMenus](pictures/DMenus.png) ([page](boards/DMenus.html)) | Coming up, dark |
| [DMenu](pictures/DMenu.png) ([page](boards/DMenu.html)) | One menu, dark |
| [DMenuNowPhone](pictures/DMenuNowPhone.png) ([page](boards/DMenuNowPhone.html)) | On the day, phone, dark |

## Sign in

| Drawing | Shows |
|---|---|
| [MSignIn](pictures/MSignIn.png) ([page](boards/MSignIn.html)) | Sign in |
| [MSignBack](pictures/MSignBack.png) ([page](boards/MSignBack.html)) | Coming back |
| [MSignPass](pictures/MSignPass.png) ([page](boards/MSignPass.html)) | Wrong password |
| [MSignUp](pictures/MSignUp.png) ([page](boards/MSignUp.html)) | New account |
| [MSignInvite](pictures/MSignInvite.png) ([page](boards/MSignInvite.html)) | Invited to a household |
| [MSignNew](pictures/MSignNew.png) ([page](boards/MSignNew.html)) | First time in |
| [MSignInPhone](pictures/MSignInPhone.png) ([page](boards/MSignInPhone.html)) | Sign in, phone |
| [MSignBackPhone](pictures/MSignBackPhone.png) ([page](boards/MSignBackPhone.html)) | Coming back, phone |
| [MSignPassPhone](pictures/MSignPassPhone.png) ([page](boards/MSignPassPhone.html)) | Wrong password, phone |
| [MSignUpPhone](pictures/MSignUpPhone.png) ([page](boards/MSignUpPhone.html)) | New account, phone |
| [MSignOffPhone](pictures/MSignOffPhone.png) ([page](boards/MSignOffPhone.html)) | Offline, phone |
| [MSignForgotPhone](pictures/MSignForgotPhone.png) ([page](boards/MSignForgotPhone.html)) | Link sent, phone |
| [MSignResetPhone](pictures/MSignResetPhone.png) ([page](boards/MSignResetPhone.html)) | New password, phone |
| [MSignClosedPhone](pictures/MSignClosedPhone.png) ([page](boards/MSignClosedPhone.html)) | Invite only, phone |
| [DSignIn](pictures/DSignIn.png) ([page](boards/DSignIn.html)) | Sign in, dark |
| [DSignInPhone](pictures/DSignInPhone.png) ([page](boards/DSignInPhone.html)) | Sign in, phone, dark |
| [DSignPassPhone](pictures/DSignPassPhone.png) ([page](boards/DSignPassPhone.html)) | Wrong password, phone, dark |

## Account

| Drawing | Shows |
|---|---|
| [MAccount](pictures/MAccount.png) ([page](boards/MAccount.html)) | Account |
| [MAccountPerson](pictures/MAccountPerson.png) ([page](boards/MAccountPerson.html)) | Click a person to open them |
| [MAccountApps](pictures/MAccountApps.png) ([page](boards/MAccountApps.html)) | Connect Claude |
| [MAccountPhone](pictures/MAccountPhone.png) ([page](boards/MAccountPhone.html)) | Account, phone |
| [MPersonPhone](pictures/MPersonPhone.png) ([page](boards/MPersonPhone.html)) | A person, phone |
| [DAccount](pictures/DAccount.png) ([page](boards/DAccount.html)) | Account, dark |
| [DAccountPhone](pictures/DAccountPhone.png) ([page](boards/DAccountPhone.html)) | Account, phone, dark |

## Admin

| Drawing | Shows |
|---|---|
| [AdminHome](pictures/AdminHome.png) ([page](boards/AdminHome.html)) | Overview |
| [AdminHouseholds](pictures/AdminHouseholds.png) ([page](boards/AdminHouseholds.html)) | Click a household to open it |
| [AdminAccounts](pictures/AdminAccounts.png) ([page](boards/AdminAccounts.html)) | Click an account to open it |
| [AdminSignUps](pictures/AdminSignUps.png) ([page](boards/AdminSignUps.html)) | Sign-ups, making an invite |
| [AdminLimits](pictures/AdminLimits.png) ([page](boards/AdminLimits.html)) | Limits |
| [AdminActivity](pictures/AdminActivity.png) ([page](boards/AdminActivity.html)) | Activity |
| [AdminHomePhone](pictures/AdminHomePhone.png) ([page](boards/AdminHomePhone.html)) | Overview, phone |
| [AdminHouseholdsPhone](pictures/AdminHouseholdsPhone.png) ([page](boards/AdminHouseholdsPhone.html)) | Households, phone |
| [AdminHouseholdPhone](pictures/AdminHouseholdPhone.png) ([page](boards/AdminHouseholdPhone.html)) | A household, phone |
| [AdminSignUpsPhone](pictures/AdminSignUpsPhone.png) ([page](boards/AdminSignUpsPhone.html)) | Sign-ups, phone |
| [DAdminHome](pictures/DAdminHome.png) ([page](boards/DAdminHome.html)) | Overview, dark |
| [DAdminHouseholds](pictures/DAdminHouseholds.png) ([page](boards/DAdminHouseholds.html)) | Click a household to open it, dark |
| [DAdminAccounts](pictures/DAdminAccounts.png) ([page](boards/DAdminAccounts.html)) | Click an account to open it, dark |
| [DAdminSignUps](pictures/DAdminSignUps.png) ([page](boards/DAdminSignUps.html)) | Sign-ups, making an invite, dark |
| [DAdminLimits](pictures/DAdminLimits.png) ([page](boards/DAdminLimits.html)) | Limits, dark |
| [DAdminActivity](pictures/DAdminActivity.png) ([page](boards/DAdminActivity.html)) | Activity, dark |
| [DAdminHomePhone](pictures/DAdminHomePhone.png) ([page](boards/DAdminHomePhone.html)) | Overview, phone, dark |
| [DAdminHouseholdsPhone](pictures/DAdminHouseholdsPhone.png) ([page](boards/DAdminHouseholdsPhone.html)) | Households, phone, dark |
| [DAdminHouseholdPhone](pictures/DAdminHouseholdPhone.png) ([page](boards/DAdminHouseholdPhone.html)) | A household, phone, dark |
| [DAdminSignUpsPhone](pictures/DAdminSignUpsPhone.png) ([page](boards/DAdminSignUpsPhone.html)) | Sign-ups, phone, dark |
