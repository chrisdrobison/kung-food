Feature: Planning leftovers
  A member plans leftovers of an earlier meal of the week, raising the meal's scale in the same step, and the plan keeps them after their meal.

  Scenario: Leftovers on Thursday of Tuesday's meal raise it to twice its scale and stay after a reload
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Dal" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I go to next week on my plan
    And I plan "Dal" on "Tuesday"
    And I plan leftovers of "Dal" on "Thursday" at the offered scale
    Then "Thursday" lists the leftovers of "Dal" cooked on "Tuesday"
    And "Tuesday" lists the meal "Dal" at "2×"
    When I reload the page
    Then "Thursday" lists the leftovers of "Dal" cooked on "Tuesday"
    And "Tuesday" lists the meal "Dal" at "2×"

  Scenario: Leftovers are not offered a day before their meal and move to a day after it
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Dal" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I go to next week on my plan
    And I plan "Dal" on "Tuesday"
    And I plan leftovers of "Dal" on "Thursday" leaving the scale as it is
    Then moving the leftovers of "Dal" does not offer "Monday"
    When I move the leftovers of "Dal" to "Wednesday"
    Then "Wednesday" lists the leftovers of "Dal" cooked on "Tuesday"

  Scenario: Leftovers planned from Add a meal need no meal before them and stay after a reload
    Given "Casey Cook" has created an account and is signed in
    When I open my plan
    And I go to next week on my plan
    And I plan leftovers for "Monday"
    Then "Monday" lists the meal "Leftovers" for everyone
    When I reload the page
    Then "Monday" lists the meal "Leftovers" for everyone
