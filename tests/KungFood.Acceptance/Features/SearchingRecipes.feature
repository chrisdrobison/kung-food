Feature: Searching recipes
  A member finds a recipe in the household's list by typing a few words, misspelled or not.

  Scenario: A member finds a recipe by a misspelled ingredient and clears the search
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    And my household has a recipe "Pancakes" with the ingredient "flour" and the step "Whisk."
    When I open my recipes
    And I search my recipes for "lentl"
    Then the search lists "Lentil soup" alone
    When I search my recipes for "red lentl"
    Then the result "Lentil soup" says "Ingredient: red lentils"
    When I clear the search
    Then my recipes list shows "Lentil soup" and "Pancakes"

  Scenario: A search nothing matches says so and offers to clear it
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Pancakes" with the ingredient "flour" and the step "Whisk."
    When I open my recipes
    And I search my recipes for "zzzz"
    Then I am told no recipes match "zzzz"
    When I choose Clear search
    Then my recipes list shows "Pancakes"

  Scenario: A member finds a recipe by another name of a food on one of its lines
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Potato salad" with the ingredient "green onions" and the step "Toss."
    And my household has a recipe "Pancakes" with the ingredient "flour" and the step "Whisk."
    When I open my recipes
    And I search my recipes for "scallions"
    Then the search lists "Potato salad" alone
    And the result "Potato salad" says "Ingredient: green onions"
