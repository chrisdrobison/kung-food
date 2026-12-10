Feature: Collecting recipes in cookbooks
  A member collects recipes into a named cookbook, puts them in order and deletes the cookbook without losing the recipes.

  Scenario: A member builds, orders and deletes a cookbook
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    And my household has a recipe "Chickpea stew" with the ingredient "chickpeas" and the step "Simmer."
    When I open my recipes
    And I open my cookbooks
    And I create a cookbook named "Weeknights"
    Then the cookbook has no recipes yet
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I add the recipe "Chickpea stew" to this cookbook
    Then the cookbook lists "Lentil soup" then "Chickpea stew"
    When I move "Chickpea stew" up one place
    And I reload the page
    Then the cookbook lists "Chickpea stew" then "Lentil soup"
    When I remove "Lentil soup" from this cookbook
    Then the cookbook lists "Chickpea stew"
    When I delete this cookbook
    Then I have no cookbooks
    When I open my recipes
    Then the recipe list still has "Chickpea stew" and "Lentil soup"
