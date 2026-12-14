Feature: Weight view
  A member who weighs ingredients reads a recipe in grams wherever Kung Food can weigh a line, with estimates marked as estimates.

  Scenario: A member chooses Weight, reads the three kinds of line and scales the recipe
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Shortbread" for 4 servings with "2 cups all-purpose flour", "200 g butter" and "1 cup dragon fruit nectar"
    When I open my recipes
    And I open the recipe "Shortbread"
    And I choose the units "Weight"
    Then the ingredient "all-purpose flour" shows "~250 g" and says it is an estimate
    And the ingredient "butter" shows "200 g" with no estimate mark
    And the ingredient "dragon fruit nectar" shows "240 mL" with no estimate mark
    And I am told that "~" marks an estimate from USDA average weights
    When I set the servings to 6
    Then the ingredient "all-purpose flour" shows "~380 g" and says it is an estimate
    And the ingredient "butter" shows "300 g" with no estimate mark
    When I choose the weight unit "Ounces"
    Then the ingredient "all-purpose flour" shows "~13 oz" and says it is an estimate
    And the ingredient "butter" shows "10½ oz" with no estimate mark
