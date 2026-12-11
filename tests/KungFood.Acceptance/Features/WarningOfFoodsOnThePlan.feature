Feature: Warning of foods on the plan
  A planned meal names the foods its own eaters do not eat, and changing who eats it changes the warning.

  Scenario: A meal warns for an eater who is allergic, and not once that eater is taken off the meal
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Peanut satay" with the ingredient "peanuts" and the step "Grill."
    When I open my account
    And I add the person "Robin" to my household
    And I mark "Casey Cook" as allergic to the food "peanut"
    And I open my plan
    And I plan "Peanut satay" for today
    Then the meal "Peanut satay" warns "Contains peanut: Casey Cook is allergic."
    And the plan says its food warnings are not a promise of safety
    When I edit the meal "Peanut satay" so that "Casey Cook" no longer eats it
    Then the meal "Peanut satay" has no food warnings
