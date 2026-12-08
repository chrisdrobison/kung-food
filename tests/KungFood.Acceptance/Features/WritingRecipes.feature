Feature: Writing recipes
  A member writes a recipe as structure, not as one block of text, and edits it later.

  Scenario: A member writes a recipe with two ingredient groups, then edits it
    Given "Casey Cook" has created an account and is signed in
    When I start a new recipe titled "Flatbread"
    And I type the ingredient "1 1/2 cups flour, sifted" into line 1 of ingredient group 1
    Then the line shows the quantity "1 1/2", the unit "cup", the food "flour" and the note "sifted"
    When I add an ingredient group named "Topping"
    And I type the ingredient "2 tbsp olive oil" into line 1 of ingredient group 2
    And I type the step "Knead, then rest." into step 1
    And I save the recipe
    Then I see the recipe "Flatbread" with the ingredients "flour, sifted" and "olive oil" and the step "Knead, then rest."
    When I edit the recipe
    Then the editor shows an ingredient group named "Topping"
    When I change the title to "Garlic flatbread"
    And I save the recipe
    Then I see the recipe "Garlic flatbread" with the ingredients "flour, sifted" and "olive oil" and the step "Knead, then rest."

  Scenario: A recipe with no title is not saved
    Given "Casey Cook" has created an account and is signed in
    When I start a new recipe titled ""
    And I save the recipe
    Then the editor says the title is missing
