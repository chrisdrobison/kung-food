Feature: Control sizes
  Controls are sized for the pointer: dense with a mouse, finger-sized on a touch screen.

  Scenario: With a mouse a button and a field are 34 pixels high
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    Then the button or link "Add a recipe" is 34 pixels high
    And the field "Search recipes" is 34 pixels high

  @phone
  Scenario: On a touch screen every control has a tap area of at least 44 by 44 pixels
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    Then every button, link and field on the screen has a tap area of at least 44 by 44 pixels
