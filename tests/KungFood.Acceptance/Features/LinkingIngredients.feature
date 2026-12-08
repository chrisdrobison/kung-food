Feature: Linking ingredients in steps
  A member types @ in a step to link an ingredient line of the same recipe.

  Scenario: A member links an ingredient in a step, sees it marked, then deletes the line
    Given "Casey Cook" has created an account and is signed in
    When I start a new recipe titled "Omelette"
    And I type the ingredient "2 eggs" into line 1 of ingredient group 1
    And I type "Whisk @eg" into step 1 key by key
    And I pick the ingredient "eggs" from the list
    Then step 1 reads "Whisk eggs" and shows the linked ingredient "eggs"
    When I save the recipe
    Then I see the step "Whisk eggs" with "eggs" marked as the ingredient "2 eggs"
    When I edit the recipe
    And I remove line 1 of ingredient group 1
    And I save the recipe
    Then I see the step "Whisk eggs" with no ingredient marked

  Scenario: A member picks the ingredient with the keyboard
    Given "Casey Cook" has created an account and is signed in
    When I start a new recipe titled "Dressing"
    And I type the ingredient "1 tbsp olive oil" into line 1 of ingredient group 1
    And I type "Whisk @oli" into step 1 key by key
    And I choose the first ingredient in the list with the keyboard
    Then step 1 reads "Whisk olive oil" and shows the linked ingredient "olive oil"
    When I save the recipe
    Then I see the step "Whisk olive oil" with "olive oil" marked as the ingredient "1 tbsp olive oil"
