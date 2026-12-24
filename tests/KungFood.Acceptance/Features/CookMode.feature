Feature: Cook mode
  A member cooks one step at a time, with the ingredients of that step at the scale they chose.

  Scenario: A member scales a recipe, cooks to step 3, leaves, comes back and finishes
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Onion soup" with four steps, the third using "olive oil"
    When I open my recipes
    And I open the recipe "Onion soup"
    And I scale the recipe to "2×"
    And I open cook mode
    And I start cooking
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
    And I leave saying how it was for later

  Scenario: A member starts a timer from a step, keeps it counting on the next step, pauses it and cancels it
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" whose third step says to simmer for 30 minutes
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I open cook mode
    And I start cooking
    And I go to the next step 2 times
    And I start the timer "Start 30 min"
    And I go to the next step 1 times
    Then the timer "Step 3" shows about 30 minutes left
    When I go to the step of the timer "Step 3"
    And I pause the timer "Step 3"
    Then the timer "Step 3" is paused
    When I cancel the timer "Step 3"

  Scenario: A member changes the scale in cook mode and stays on the step
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Onion soup" with four steps, the third using "olive oil"
    When I open my recipes
    And I open the recipe "Onion soup"
    And I open cook mode
    And I start cooking
    And I go to the next step 2 times
    Then the step lists "olive oil" as "2 tbsp"
    When I change the scale in cook mode to "2×"
    Then I am at step 3 of 4
    And the step lists "olive oil" as "¼ cup"
