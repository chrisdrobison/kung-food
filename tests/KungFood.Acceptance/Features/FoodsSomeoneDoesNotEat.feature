Feature: Foods someone does not eat
  A member says which foods an eater does not eat. A recipe with one names it, and suggested meals leave that recipe out.

  Scenario: A food someone is allergic to is named on its recipe and left out of suggested meals
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Apple pie" with the ingredient "apples" and the step "Bake."
    And my household has a recipe "Peanut satay" with the ingredient "peanuts" and the step "Grill."
    When I open my account
    And I mark "Casey Cook" as allergic to the food "peanut"
    And I open my recipes
    And I open the recipe "Peanut satay"
    Then the recipe warns "Contains peanut: Casey Cook is allergic."
    When I open my plan
    And I ask for suggested meals for the empty days
    Then the suggestion for today is "Apple pie", because it says "Never cooked"
    And "Peanut satay" is not suggested for today
    And the suggestions say that 1 recipe was left out
