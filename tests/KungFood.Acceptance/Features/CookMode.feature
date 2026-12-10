Feature: Cook mode
  A member cooks one step at a time, with the ingredients of that step at the scale they chose.

  Scenario: A member scales a recipe, cooks to step 3, leaves, comes back and finishes
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Onion soup" with four steps, the third using "olive oil"
    When I open my recipes
    And I open the recipe "Onion soup"
    And I scale the recipe to "2×"
    And I open cook mode
    And I go to the next step 2 times
    Then I am at step 3 of 4
    And the step lists "olive oil" as "¼ cup"
    When I tick "olive oil" in the ingredient list
    And I leave cook mode
    And I open cook mode
    Then I am at step 3 of 4
    And "olive oil" is still ticked in the ingredient list
    When I go to the next step 1 times
    And I finish cooking
