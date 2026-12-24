# KungFood.Acceptance

A few journeys, written in Gherkin in the glossary's words and run in a real Chromium against the whole system the AppHost starts. Reqnroll.TUnit turns the `.feature` files into TUnit tests, so they run like every other tier.

Google sign-in has its own feature (`Features/SigningInWithGoogle.feature`): a new visitor continues with Google and lands signed in, and a person with a passkey account links Google, signs out and continues with Google into the same account. The system always starts with Google set up against `StandInGoogle` (`KungFood.StandIns`), a stand-in provider whose authorize page is a small form where the person says which Google account is signing in, so every scenario sees the sign-in screens of a configured server. Real Google is never called.

Reading recipes (`Features/ReadingRecipes.feature`): a member opens a recipe from the list, and a household with no recipes is told so. A recipe with a photo shows its first ingredient fully inside a 1280 by 800 window and, on a `@phone`, above the tab bar; and with thirty steps scrolled to the last one the ingredients are still in the window, because they stay in view beside the method (`Screens/RecipesScreen.cs`). The less used actions of a recipe, a cookbook and a line sit in `More for ...` menus that the screens open through `Screens/MoreMenu.cs`. A recipe is seeded through the API with the person's own session (`Support/RecipeSeeder.cs`). Offline use is not a journey here: the AppHost serves the Vite dev server, which has no service worker, so the browser cannot reload modules offline; it is covered in Vitest against IndexedDB. The shopping list's offline journey (`Features/ShoppingWithoutAConnection.feature`) works around that: it goes offline in the open page for the ticks and the added item, and reopens the app by cutting only the shopping list's own requests (`Device.CutOffShoppingListAsync`), so the page loads and the device's copy and waiting changes show; the connection then returns and the other device follows.

Following the list live (`Features/FollowingTheShoppingListLive.feature`): an item added, and an amount changed, on one device shows on the other without a reload.

Weight view (`Features/WeightView.feature`): a member chooses **Weight** on a recipe with flour in cups, butter in grams and a line no food matches, sees the flour as an estimate ("~250 g", named "about 250 g, estimated") with the note in the info popover beside Units, the butter unmarked and the unmatched line as in Metric, then sets the servings from 4 to 6 and sees the exact scale (`Screens/WeightViewScreen.cs`).

Writing recipes (`Features/WritingRecipes.feature`): a member writes a recipe with two ingredient groups, sees a typed line read into quantity, unit, food and note chips, saves, reopens it in the editor, changes the title and sees it in the recipe view; a recipe with no title is not saved. The same feature covers reordering: an ingredient moves into another group with Alt+ArrowDown and a screen reader is told; on a phone context (`@phone`, touch emulated through the Chrome DevTools protocol) a line is dragged into another group; removing a group keeps its lines in the adjacent one; a pasted block with two headings becomes three groups (the paste is a dispatched `paste` event carrying a `DataTransfer`), Undo removes them, and pasting again is saved and shown on the recipe page. All three save and check the recipe page. Everything is driven through the UI (`Screens/RecipeEditorScreen.cs`), by role and label.

Recipe history (`Features/RecipeHistory.feature`): a member saves a recipe, changes an amount, opens its versions, reads the change as a sentence, restores the first version (the restore is a third version) and sees the original amount on the recipe page (`Screens/RecipeHistoryScreen.cs`).

Importing recipes (`Features/ImportingRecipes.feature`): a member pastes the address of a recipe page and saves the draft, which shows its source (`Screens/ImportScreen.cs`); corrects an ingredient line the reader was unsure of; leaves a draft without saving and finds no recipe; opens an import that failed and tries again; deletes an imported recipe, also after editing it, and finds the import saying its recipe was deleted; pastes a recipe's text (saved with pasted-text provenance, or unsplit and sorted by hand), and uploads a PDF of three recipes, ticks two, finds them under the file in the queue of imports in progress, opens one and saves it. Each scenario publishes one saved page from `src/fixtures/recipe-pages` on its own `StandInRecipeSite` (`Support/ScenarioRecipeSite.cs`). The API fetches loopback only because `SystemUnderTest` adds the environment variable `KUNGFOOD_TEST_ALLOW_LOOPBACK` to the API resource of the AppHost it builds; it is not a setting, and the AppHost never sets it.

The first journey (`Features/SigningIn.feature`): a new person creates an account with a passkey and lands on the signed-in home screen, then signs out and signs back in. The home screen is Tonight. On a phone only Tonight has the link to the account, so `Screens/AccountMenu.cs` goes there first when a page has none. The app shows no household name, so the journey proves the session by the display name in the account menu and the app shell around it.

Recipe photos (`Features/RecipePhotos.feature`): a member adds a photo (a fixture JPEG) to a recipe, waits while it is prepared, sees it on the recipe and as a thumbnail in the list, and removes it after confirming (`Screens/RecipePhotoScreen.cs`); a second scenario holds a photo stored sideways (EXIF orientation 6, 960 by 720), turns it left in Crop and rotate, saves, and sees the recipe's photo 960 wide and 720 high, the only test of the real canvas encode.

Searching recipes (`Features/SearchingRecipes.feature`): a member with two recipes searches a misspelled ingredient, sees the matching recipe with its match line, clears the search and sees both; a search nothing matches says so and offers **Clear** (`Screens/SearchScreen.cs`).

Browsing from the side bar (`Features/BrowsingRecipesFromTheSideBar.feature`): a cookbook chosen in the side bar from the plan opens the recipe list filtered by it, with the address and the marked entry; the first recipe starts in the top fifth of a 1280 by 800 window and in the top quarter of a 390 by 844 phone, where the chip row scrolls sideways and the page does not (`Screens/SideBarScreen.cs`). Tags and cookbooks are chosen in the Filter sheet (`Screens/FilterSheet.cs`) and a recipe is added from the Add menu (`Screens/AddMenu.cs`).

Tonight (`Features/Tonight.feature`, `Screens/TonightScreen.cs`): a recipe planned for today is the heading of Tonight, Start cooking leads to cook mode and saving the cook there makes Tonight say it is cooked; on a `@phone` the account is reached from Tonight.

Taking recipes out (`Features/TakingRecipesOut.feature`): a member downloads one recipe from the Download item of its menu and everything from the account page, using Playwright's download handling, and the steps read the JSON-LD file and the zip (`Screens/ExportScreen.cs`).

Bringing an archive back in (the same feature file): the zip just downloaded is uploaded on the account page and the summary says what was added and what was already here; a second scenario renames the recipe inside the zip first so it is added (`Screens/ExportScreen.cs`).
Warning of foods on the plan (`Features/WarningOfFoodsOnThePlan.feature`, `Steps/WarningOfFoodsOnThePlanSteps.cs`, `Screens/PlanScreen.cs`): a member marks an eater allergic to a food, plans a recipe with it for today, sees the warning on the meal, edits the meal so that eater no longer eats it, and the warning goes. The edit dialog closes before the journey ends.

Suggesting meals for a night (`Features/SuggestingMeals.feature`, second scenario): a member takes a child off today's night and sets a 30 minute limit in the Suggest sheet, and the added meal lists only the member as eating.

Keeping suggestions (`Features/SuggestingMeals.feature`, third scenario): a member asks for three days of next week with one leftovers night, keeps the first suggestion, asks for others, sees it stay while the other meal changes, and the plan gets the meals and one leftovers meal.

People who eat here (`Features/PeopleWhoEatHere.feature`, `Screens/PeopleScreen.cs`): a member adds a child on the account page, sees them under the foods someone does not eat, finds a verdict row for them in the cook form, and removes them after the question. The cook form is closed before the next page is opened.

Control sizes (`Features/ControlSizes.feature`, `Screens/ControlSizeChecks.cs`): with a mouse the recipe list's buttons and search field are 42 px high; in the `@phone` context every button, link and field on the same screen has a tap area of at least 44 by 44 px, measured by where a tap lands at the middle of each edge of that area (a field's label counts as part of it). The same feature checks that with a mouse a pantry row is at most 44 px high and a shopping row at most 60, that both are at least 44 px on a phone, and that the shopping list's controls have that tap area.

Shopping and pantry rows (`Features/ShoppingRowsOnAPhone.feature`, `Features/StockingThePantryByHand.feature`): on a `@phone` a tap on a shopping row's amount, or on the right end of the row, ticks the item and a second tap on the amount, in the cart, unticks it; what is in the cart is put away into the pantry; three pantry locations sit side by side on a wide screen and one under the other on a phone; peas set to Low from their state button and moved to the Fridge from their menu are there as Low after a reload (`Screens/PantryScreen.cs`, `Screens/ShoppingScreen.cs`).

The week at a glance (`Features/WeekAtAGlance.feature`, `Screens/PlanScreen.cs`): at 1280 by 720 all seven days of the plan are inside the window and neither the page nor the plan scrolls sideways; on a `@phone` the days are under each other and the page does not scroll sideways. A meal's actions and the calendar feed sit in menus, found by their `data-` hooks in the portal, and the keyboard journey opens a meal's menu with Enter and moves to Move with ArrowDown.

## References

`AppHost`, to start the system through `Aspire.Hosting.Testing` (hard rule 7), and `KungFood.StandIns`, which holds the stand-in Google and references no project of ours. It references nothing else of ours and never reads the database; `AcceptanceRules` enforces both, and that the stand-ins reference nothing of ours, so sharing them with the integration tests does not open a way into the system.

## Rules

1. A step holds no logic and no selectors. It calls a screen (`Screens/`), and a screen finds things by role and label, never by CSS.
2. Wait on conditions with Playwright's auto-waiting and `Expect`. No sleeps.
3. Each scenario gets its own browser context with its own virtual passkey (`Support/Device.cs`, `VirtualAuthenticator.cs`) and its own account address, so scenarios share the one running system and never meet.
4. Keep journeys few. A behaviour that needs no browser belongs in Specs, Web.Tests or Vitest.

## Where things go

`Features/` the `.feature` files. `Steps/` step bindings, one class per feature. `Screens/` one driver per screen, plus `AppScreens`. `Support/` the system start, browser, hooks, virtual authenticator and failure evidence. Reqnroll writes `*.feature.cs` beside each feature at build; it is git-ignored.

## Browser

The first run on a machine needs Chromium (Playwright's own build, Chromium only, about 600 MB on disk with its headless shell, cached in `~/Library/Caches/ms-playwright` on macOS and `~/.cache/ms-playwright` on Linux; nothing is committed):

```
./build.ps1 Install-Browser              # add --with-deps on a bare Linux machine
```

Run it again after a Playwright package bump.

## Run

Docker must be running; the target installs the web packages. The AppHost starts once per run, and `Support/AppWarmer.cs` then opens the sign-in screen once in a browser, because the Vite dev server counts as running before it has served the app; no scenario starts before that visit succeeds.

```
./build.ps1 Test-Acceptance
ACCEPTANCE_HEADED=1 ./build.ps1 Test-Acceptance   # watch the browser
```

A failed scenario leaves `failure.png` and `trace.zip` under `TestResults/acceptance-artifacts/<scenario>/` at the repository root. Open the trace with `pwsh tests/KungFood.Acceptance/bin/Debug/net11.0/playwright.ps1 show-trace <trace.zip>`.

A public page for a cookbook (`Features/PublishingACookbook.feature`, `Screens/PublicPageScreen.cs`, `Support/SignedOutReader.cs`): a member turns on the public page in the share dialog, and a second browser context with no sign-in and JavaScript off opens the link, sees the cookbook and its two recipes in order and opens one.

Inviting someone (`Features/InvitingSomeoneIntoTheHousehold.feature`, `Screens/InvitationsScreen.cs`): an owner makes an invitation link on the account page and sees it listed with their name; a new person on the second device opens it, creates an account with a password from the page's own link, chooses Join and is in the owner's household.
