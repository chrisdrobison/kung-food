Feature: Suggesting meals for the week
  A member asks for suggested meals for the empty days of the week, sees a pick with its reasons, and adds it to the plan.

  Scenario: A recipe never cooked and one cooked today are both suggested with their reasons, and go on the plan when accepted
    Given "Casey Cook" has created an account and is signed in
    And my household has a child "Robin"
    And my household has a recipe "Apple pie" with the ingredient "apples" and the step "Bake."
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I record that I cooked it, with "Casey Cook" loving it and "Robin" refusing it
    And I open my plan
    And I ask for suggested meals for the empty days
    Then the suggestions include "Apple pie", because it says "Never cooked"
    And the suggestions include "Lentil soup", because it says "Casey Cook loved it"
    When I add the suggested meals to my plan
    Then the plan lists the meal "Apple pie"

  Scenario: A night's own eaters and time limit decide who the suggested meal is added for
    Given "Casey Cook" has created an account and is signed in
    And my household has a child "Robin"
    And my household has a recipe "Apple pie" with the ingredient "apples" and the step "Bake."
    When I open my plan
    And I ask for suggested meals for the empty days, without "Robin" today and within 30 minutes
    Then the suggestion for today says it is for "Casey Cook · 30 minutes or less"
    When I add the suggested meals to my plan
    Then today lists the meal "Apple pie" for "Casey Cook" only

  Scenario: A kept suggestion stays when others are asked for, and a leftovers night is planned after its meal
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Apple pie" with the ingredient "apples" and the step "Bake."
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    And my household has a recipe "Rice bowl" with the ingredient "rice" and the step "Steam."
    And my household has a recipe "Bean chili" with the ingredient "beans" and the step "Stew."
    And my household has a recipe "Fish pie" with the ingredient "haddock" and the step "Bake."
    And my household has a recipe "Mushroom risotto" with the ingredient "mushrooms" and the step "Stir."
    And my household has a recipe "Pea soup" with the ingredient "peas" and the step "Simmer."
    And my household has a recipe "Veggie curry" with the ingredient "squash" and the step "Simmer."
    And my household has a recipe "Cheese toastie" with the ingredient "cheddar" and the step "Grill."
    When I open my plan
    And I go to next week on my plan
    And I ask for suggested meals for the first 3 days with 1 leftovers night
    Then the suggestions have 2 meals and 1 leftovers night
    When I keep the first suggested meal
    And I ask for other suggestions
    Then the kept meal is still suggested
    And the other suggested meal is a different one
    And the suggestions have 2 meals and 1 leftovers night
    When I add the suggested meals to my plan
    Then the plan lists the kept meal
    And the plan lists 1 leftovers meal
