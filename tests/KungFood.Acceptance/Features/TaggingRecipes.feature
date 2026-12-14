Feature: Tagging recipes
  A member labels recipes with tags, follows a tag from a recipe and narrows the list by tags.

  Scenario: A member adds two tags, follows one and narrows the list with a second
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" tagged "weeknight"
    And my household has a recipe "Chickpea stew" tagged "weeknight" and "vegetarian"
    When I open my recipes
    And I start a new recipe titled "Flatbread"
    And I add the tag "quick"
    And I add the tag "weeknight" by typing "week" and choosing it from the suggestions
    And I save the recipe
    Then the recipe shows the tags "quick" and "weeknight"
    When I follow the tag "weeknight"
    Then the list shows the recipes "Chickpea stew", "Flatbread" and "Lentil soup" and says "3 recipes tagged weeknight."
    When I filter the list by the tag "vegetarian"
    Then the list shows the recipes "Chickpea stew" and says "1 recipe tagged weeknight and vegetarian."
    When I remove the filter "weeknight"
    And I remove the filter "vegetarian"
    Then the list shows the recipes "Chickpea stew", "Flatbread" and "Lentil soup"

  Scenario: A member renames a tag and then merges it into another
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" tagged "weeknight"
    And my household has a recipe "Chickpea stew" tagged "weeknight" and "vegetarian"
    When I open my recipes
    And I rename the tag "weeknight" to "dinner"
    Then the tag filter offers "dinner (2)" and "vegetarian (1)"
    When I rename the tag "vegetarian" to "Dinner"
    Then the tag filter offers only "dinner (2)"
    When I filter the list by the tag "dinner"
    Then the list shows the recipes "Chickpea stew" and "Lentil soup" and says "2 recipes tagged dinner."
