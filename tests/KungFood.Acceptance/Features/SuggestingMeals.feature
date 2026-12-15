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
