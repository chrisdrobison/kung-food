# Menus

A household's menus: a name, a day, a serving time and recipes at a scale, with a timeline counted back from serving. Decision: [ADR 0156](../../../doc/decisions/0156-menus-with-a-timeline.md).

## Rules

1. `Menu` (Domain) is a name, a day, a serving time to the minute with no time zone, and its `MenuDish`es in the order added. Every change is a pure function in `MenuRules`, applied inside one `IMenuRepository.UpdateAsync` (an advisory lock per menu; the menu's dishes rewritten). `MenusHandlers` answers every change with the whole menu, built by its one `BuildMenuViewAsync` helper over `MenuRules.BuildView`.
2. A dish has no foreign key to a recipe. The title is copied when added and shown only once the recipe is gone; `View` takes the household's recipe listings by id (with their photos, which the handler adds): a recipe not among them is gone, has no times and can only be removed. A dish's scale is read by `CookLogRules.ParseScale`, the rule a planned meal uses; write no second one.
3. The timeline is `MenuTimeline.BuildTimeline`, pure, worked out on every read and never stored. A dish's time is `RecipeListing.ShownMinutes` and its cook time, so a recipe's changed times show on the next read; scale never changes them. A new kind of entry is a new case there.
4. Limits are in `MenuRules`: 80 characters in a name, 100 menus per household (checked inside `AddAsync` under a lock), 30 dishes, a recipe once.
5. Online only, no live notice, not in the archive. Deleting a household deletes its menus (cascade).

## Where things are

`MenusController` (`/menus`, `/menus/{id}/dishes`). Web app: `features/menus/`, `pages/MenusPage.vue` and `pages/MenuPage.vue`; `menus.ts` splits coming up from past with the device's date and groups the timeline's rows under day headings.
