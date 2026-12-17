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

  Scenario: A member sorts a cookbook into sections
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I add the recipe "Lentil soup" to this cookbook
    And I make a section named "Soups"
    And I move "Lentil soup" to the section "Soups"
    And I reload the page
    Then the section "Soups" lists "Lentil soup"

  Scenario: A member finds duplicates in a cookbook and removes one
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Banana bread" with the ingredient "bananas" and the step "Bake."
    And my household has a recipe "Banana bread" with the ingredient "walnuts" and the step "Bake."
    When I open my cookbooks
    And I create a cookbook named "Baking"
    And I add the recipe "Banana bread" to this cookbook
    And I add the recipe "Banana bread" to this cookbook
    And I find duplicates in this cookbook
    Then the duplicates say "1 group of recipes looks alike."
    When I remove the first duplicate
    Then the duplicates say "No duplicates left."
    When I am done with the duplicates
    Then the cookbook lists "Banana bread"
