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

  Scenario: A member moves an ingredient into another group with the keyboard
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Pancakes" with the ingredients
      | group   | ingredient |
      | Batter  | flour      |
      | Batter  | milk       |
      | Topping | syrup      |
    When I open my recipes
    And I open the recipe "Pancakes"
    And I edit the recipe
    And I focus the move handle of line 2 of ingredient group 1
    And I press Alt and the down arrow
    Then line 1 of ingredient group 2 reads "milk"
    And the move handle of line 1 of ingredient group 2 has focus
    And a screen reader is told "Milk moved to position 1 of 2 in Topping"
    When I save the recipe
    Then I see the ingredient "milk" in the group "Topping"

  @phone
  Scenario: A member drags an ingredient into another group on a phone
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Pancakes" with the ingredients
      | group   | ingredient |
      | Batter  | flour      |
      | Batter  | milk       |
      | Topping | syrup      |
    When I open my recipes
    And I open the recipe "Pancakes"
    And I edit the recipe
    And I drag line 2 of ingredient group 1 to the top of ingredient group 2
    Then line 1 of ingredient group 2 reads "milk"
    When I save the recipe
    Then I see the ingredient "milk" in the group "Topping"

  Scenario: Removing an ingredient group keeps its lines in the adjacent group
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Pancakes" with the ingredients
      | group   | ingredient |
      | Batter  | flour      |
      | Batter  | milk       |
      | Topping | syrup      |
    When I open my recipes
    And I open the recipe "Pancakes"
    And I edit the recipe
    And I remove ingredient group 2
    Then line 3 of ingredient group 1 reads "syrup"
    And a screen reader is told "Topping removed. 1 line moved to Batter."
    When I save the recipe
    Then I see the ingredient "syrup" in the group "Batter"
    And I see the ingredient "milk" in the group "Batter"

  Scenario: A member pastes a block of ingredients, undoes it and pastes it again
    Given "Casey Cook" has created an account and is signed in
    When I start a new recipe titled "Pancakes"
    And I paste the following into line 1 of ingredient group 1
      """
      1 cup flour
      For the sauce:
      2 tbsp syrup
      TOPPING
      1 pat butter
      """
    Then the editor says "Added 3 lines in 2 groups"
    And line 1 of ingredient group 1 reads "1 cup flour"
    And ingredient group 2 is named "For the sauce"
    And line 1 of ingredient group 2 reads "2 tbsp syrup"
    And ingredient group 3 is named "TOPPING"
    And line 1 of ingredient group 3 reads "1 pat butter"
    When I undo the paste
    Then the editor has 1 ingredient group
    And line 1 of ingredient group 1 reads ""
    When I paste the following into line 1 of ingredient group 1
      """
      1 cup flour
      For the sauce:
      2 tbsp syrup
      TOPPING
      1 pat butter
      """
    And I save the recipe
    Then I see the ingredient "syrup" in the group "For the sauce"
    And I see the ingredient "butter" in the group "TOPPING"
