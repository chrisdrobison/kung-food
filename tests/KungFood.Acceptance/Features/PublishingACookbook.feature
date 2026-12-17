Feature: A public page for a cookbook
  A member turns on a public page for a cookbook, and someone with no account and no JavaScript reads it from the link.

  Scenario: Someone signed out opens the public page and a recipe
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    And my household has a recipe "Chickpea stew" with the ingredient "chickpeas" and the step "Stir."
    When I open my recipes
    And I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I add the recipe "Chickpea stew" to this cookbook
    And I turn on the public page of this cookbook
    And someone who is signed out and has JavaScript off opens the link
    Then they see the cookbook "Weeknights" with the recipes "Lentil soup" then "Chickpea stew"
    When they open the recipe "Chickpea stew" from the page
    Then they see the ingredient "chickpeas" and the step "Stir."
