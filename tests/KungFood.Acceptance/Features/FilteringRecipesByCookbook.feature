Feature: Filtering recipes by cookbook
  A member narrows the recipe list to one cookbook, and the filter survives a reload.

  Scenario: A member lists only the recipes of one cookbook
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    And my household has a recipe "Pancakes" with the ingredient "flour" and the step "Whisk."
    When I open my recipes
    And I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I open my recipes
    And I filter my recipes by the cookbook "Weeknights"
    Then the search lists "Lentil soup" alone
    When I reload the page
    Then the search lists "Lentil soup" alone
    When I filter my recipes by any cookbook
    Then my recipes list shows "Lentil soup" and "Pancakes"
