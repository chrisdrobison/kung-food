Feature: Reading recipes
  A member reads their household's recipes from the list.

  Scenario: A member opens a recipe from the list
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    Then I see the ingredient "red lentils" and the step "Simmer until soft."

  Scenario: A household with no recipes is told so
    Given "Casey Cook" has created an account and is signed in
    When I open my recipes
    Then I am told there are no recipes yet and offered to add one
