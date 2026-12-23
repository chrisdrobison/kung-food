Feature: Tonight
  The first page says what is for dinner and leads to cooking it.

  Scenario: A dinner planned for today is cooked from Tonight
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Dal" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I plan "Dal" for today
    And I open Tonight
    Then tonight's dinner is "Dal"
    When I open cook mode
    And I save that I cooked it in cook mode
    And I leave cook mode
    And I open Tonight
    Then Tonight says "Cooked."

  @phone
  Scenario: On a phone the account is reached from Tonight
    Given "Casey Cook" has created an account and is signed in
    When I open my account from Tonight
    Then my account page shows "Casey Cook"
