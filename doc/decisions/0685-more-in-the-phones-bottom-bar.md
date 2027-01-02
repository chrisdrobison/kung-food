# 0685: The phone's bottom bar starts with Recipes and ends with More

Date: 2027-01-01. Area: web app. Status: accepted.

## Context

Issue 685. The bottom bar was Tonight, Recipes, Plan, Pantry, Shopping. Cookbooks and menus were reached from inside Recipes and Plan, and the account only through the picture on Tonight ([0174](0174-tonight-is-the-first-page.md)). Using the app on a phone, the owner needed all three from other pages, and going to Tonight to reach the account was awkward.

## Decision

1. **The bar is Recipes, Tonight, Plan, Shopping, More.**
2. **More opens a menu**: Cookbooks, Menus, Pantry, then Admin for a server admin and Account. It is the app's usual menu, not a page or a sheet.
3. **More is marked as current** on every page it leads to, and the menu marks which one. Cookbooks no longer mark Recipes, nor menus Plan.
4. **What is new in cookbooks** is counted on More and on Cookbooks in its menu, no longer on Recipes. The line above the recipe list stays.
5. **The account page has no arrow back to Tonight**, since it is opened from any page. The picture on Tonight stays as a shortcut.
6. **A suspended household** keeps its one You tab.

## Costs accepted

1. Pantry is two presses away on a phone, where it was one.
2. The bar and the side bar differ in order: the side bar still starts with Tonight.

## Not chosen

1. **Six or seven tabs.** At 390 px each would be under 65 px wide and the labels would be cut.
2. **A More page.** It is one more page to load and leave, for five links.

Added later: the side bar starts with Recipes too, so cost 2 no longer holds.
