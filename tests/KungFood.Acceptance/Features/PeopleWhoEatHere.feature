Feature: People who eat here
  A member adds someone with no login, such as a child, who then appears wherever eaters are chosen, and removes them again.

  Scenario: A member adds a child, sees them on a cook, then removes them
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my account
    And I add the person "Robin" to my household
    Then "Robin" is also listed under the foods someone does not eat
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I open the cook form
    Then the cook form has a verdict row for "Robin"
    When I close the cook form
    And I open my account
    And I remove the person "Robin" from my household
    Then "Robin" is gone from my account
