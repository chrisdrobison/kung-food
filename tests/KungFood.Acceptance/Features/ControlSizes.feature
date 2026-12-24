Feature: Control sizes
  Controls are sized for the pointer: dense with a mouse, finger-sized on a touch screen.

  Scenario: With a mouse a button and a field are 42 pixels high
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    Then the button or link "Add a recipe" is 42 pixels high
    And the field "Search recipes" is 42 pixels high

  @phone
  Scenario: On a touch screen every control has a tap area of at least 44 by 44 pixels
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    Then every button, link and field on the screen has a tap area of at least 44 by 44 pixels

  Scenario: With a mouse a pantry row is at most 44 pixels high and a shopping row at most 60
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Freezer" to the pantry
    And I add "peas" to "Freezer" in the pantry
    Then the pantry row of "green-pea" is at most 44 pixels high
    When I open my shopping list
    And I add "rice" to the shopping list
    Then the shopping row of "rice" is at most 60 pixels high

  @phone
  Scenario: On a touch screen a pantry row and a shopping row are at least 44 pixels high
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Freezer" to the pantry
    And I add "peas" to "Freezer" in the pantry
    Then the pantry row of "green-pea" is at least 44 pixels high
    When I open my shopping list
    And I add "rice" to the shopping list
    Then the shopping row of "rice" is at least 44 pixels high

  @phone
  Scenario: On a touch screen every control of the shopping list has a tap area of at least 44 by 44 pixels
    Given "Casey Cook" has created an account and is signed in
    When I open my shopping list
    And I add "rice" to the shopping list
    Then every button, link and field on the screen has a tap area of at least 44 by 44 pixels
