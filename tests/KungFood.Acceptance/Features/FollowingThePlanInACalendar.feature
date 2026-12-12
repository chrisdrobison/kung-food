Feature: Following the plan in a calendar
  A member turns on the household's calendar feed and gets a secret address; a calendar app that fetches it sees the planned meals.

  Scenario: A feed turned on gives an address once, lists a planned meal and stops working when it is turned off
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my plan
    And I plan "Lentil soup" for today
    And I turn on the calendar feed
    Then the calendar feed shows its address and says it is shown once
    And fetching the calendar address gives a calendar with the meal "Lentil soup"
    When I turn the calendar feed off
    Then the calendar feed is off
    And fetching the calendar address finds nothing
