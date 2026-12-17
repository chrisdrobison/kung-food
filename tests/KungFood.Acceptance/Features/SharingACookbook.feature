Feature: Sharing a cookbook with another household
  A member makes a link to a cookbook, and a member of another household adds it and reads a recipe from it.

  Scenario: Another household adds a shared cookbook and reads a recipe
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I make a link to share this cookbook
    Given "Alex Rivera" is signed in on a second device
    When "Alex Rivera" opens the link on the second device
    And "Alex Rivera" adds the cookbook to "Alex Rivera's household" on the second device
    Then "Alex Rivera" on the second device sees the cookbook "Weeknights" from "Casey Cook's household"
    And "Alex Rivera" on the second device sees the recipe "Lentil soup" in it
    When "Alex Rivera" reads the recipe "Lentil soup" on the second device
    Then "Alex Rivera" on the second device sees the recipe is from "Casey Cook's household"

  Scenario: A household that may edit changes a recipe and the household that has it sees the change
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I make a link to share this cookbook to edit
    Given "Alex Rivera" is signed in on a second device
    When "Alex Rivera" opens the link on the second device
    And "Alex Rivera" adds the cookbook to "Alex Rivera's household" on the second device
    And "Alex Rivera" reads the recipe "Lentil soup" on the second device
    And "Alex Rivera" changes the first ingredient to "red lentils" on the second device
    And I open my recipes
    And I open the recipe "Lentil soup"
    Then I see the ingredient "red lentils" and the step "Simmer."

  Scenario: Another household saves a copy of a shared recipe and sees whose it was
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Lentil soup"
    And I put the recipe in the cookbook "Weeknights"
    And I follow the cookbook "Weeknights" from the recipe
    And I make a link to share this cookbook
    Given "Alex Rivera" is signed in on a second device
    When "Alex Rivera" opens the link on the second device
    And "Alex Rivera" adds the cookbook to "Alex Rivera's household" on the second device
    And "Alex Rivera" reads the recipe "Lentil soup" on the second device
    And "Alex Rivera" saves a copy of the recipe on the second device
    Then "Alex Rivera" on the second device sees the recipe "Lentil soup" is copied from "Casey Cook's household"
