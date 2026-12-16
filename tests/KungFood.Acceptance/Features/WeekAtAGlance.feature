Feature: The week at a glance
  The plan shows seven days side by side on a wide screen and one under the other on a phone, and never scrolls sideways.

  Scenario: On a wide screen all seven days are in view
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I plan "Lentil soup" on "Tuesday"
    Then all seven days of the plan are in view and nothing scrolls sideways

  @phone
  Scenario: On a phone the days are under each other
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I plan "Lentil soup" on "Tuesday"
    Then the days of the plan are under each other and nothing scrolls sideways
