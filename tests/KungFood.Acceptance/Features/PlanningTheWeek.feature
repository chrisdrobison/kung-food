Feature: Planning the week
  A member plans meals by hand on the days of a week, from the plan page and from a recipe, and moves a meal to another day.

  Scenario: A meal added to Tuesday stays after a reload and moves to Friday with the keyboard alone
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I plan "Lentil soup" on "Tuesday"
    Then "Tuesday" lists the meal "Lentil soup" for everyone
    When I reload the page
    Then "Tuesday" lists the meal "Lentil soup" for everyone
    When I move the meal "Lentil soup" to "Friday" with the keyboard
    Then "Friday" lists the meal "Lentil soup" for everyone
    And "Tuesday" lists no meals

  Scenario: A recipe planned at twice its scale from its page shows on the plan
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I scale the recipe to "2×"
    And I plan the recipe for "Sunday" of this week
    Then the recipe says it is planned for "Sunday"
    When I open my plan
    Then "Sunday" lists the meal "Lentil soup" at "2×"

  Scenario: A dinner dragged from the shelf onto a day is planned there
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I go to next week on my plan
    And I drag "Lentil soup" from the shelf onto "Friday"
    Then "Friday" lists the meal "Lentil soup" for everyone

  @phone
  Scenario: On a phone a held dinner is planned on the day that is tapped
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I go to next week on my plan
    And I hold "Lentil soup" and tap "Friday"
    Then "Friday" lists the meal "Lentil soup" for everyone

  Scenario: A dinner that is not a recipe is planned under the name typed and stays after a reload
    Given "Casey Cook" has created an account and is signed in
    When I open my plan
    And I go to next week on my plan
    And I plan something else, "Frozen pizza", on "Friday"
    Then "Friday" lists the meal "Frozen pizza" for everyone
    When I reload the page
    Then "Friday" lists the meal "Frozen pizza" for everyone
