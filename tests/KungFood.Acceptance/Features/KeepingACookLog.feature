Feature: Keeping a cook log
  A member records that they cooked a recipe and what each eater thought, and sees it on the recipe and in the list.

  Scenario: A member records a cook with a verdict for two eaters
    Given "Casey Cook" has created an account and is signed in
    And my household has a child "Robin"
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I record that I cooked it, with "Casey Cook" loving it and "Robin" refusing it
    Then the recipe says it was cooked once, today
    And the recipe shows that "Casey Cook" gave the verdict "Loved"
    And the recipe shows that "Robin" gave the verdict "Refused"
    When I open my recipes
    Then the recipe list says "Lentil soup" was cooked today
