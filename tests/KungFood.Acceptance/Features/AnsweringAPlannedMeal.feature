Feature: Saying how a planned meal went
  After a planned meal's day the plan asks how it went, and recording the answer makes a cook log entry the meal remembers.

  Scenario: A meal planned for today is recorded from the plan and shows cooked with each verdict
    Given "Casey Cook" has created an account and is signed in
    And my household has a child "Robin"
    And my household has a recipe "Dal" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I plan "Dal" for today
    Then the meal "Dal" asks how it went
    When I choose to record the meal "Dal"
    Then the cook form shows today's date and a row for "Casey Cook" and for "Robin"
    When I save the cook form with "Casey Cook" loving it and "Robin" refusing it
    Then the meal "Dal" is shown as cooked
    And the meal "Dal" shows "Loved" for "Casey Cook"
    And the meal "Dal" shows "Refused" for "Robin"
    And the meal "Dal" does not ask how it went
    When I reload my plan
    Then the meal "Dal" is shown as cooked
    And the meal "Dal" does not ask how it went
    When I open my recipes
    And I open the recipe "Dal"
    Then the recipe says it was cooked once, today
